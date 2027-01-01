"""Discord 슬래시 명령: /기획검토, /기획업데이트, /상태, /작업변경, /연동확인."""
from __future__ import annotations

import asyncio
import io
import json
import os
import logging
import re
from datetime import datetime
from pathlib import Path
from typing import Any

import discord
from discord import app_commands

from .ai.router import AIRouter
from .discord_utils import as_file, clip, send_long, split_text
from .docparse import attachment_to_text
from .drive import DriveDoc, DriveService
from .drive.base import DATA_EXT, GAME_SUBFOLDERS
from .errors import BusyError, FactoryError, InputError, NotConfiguredError, PermissionError_
from . import usage
from .pipeline import (
    build_baseline_report, build_review_report, format_task, run_edit, run_review, run_task_planning, unified_diff,
)
from . import art, art_feedback, build, devpipe, games, gitcare, qa, schedule
from .settings import BOT_ROOT, CONFIG_DIR, DOC_KINDS, TEMPLATE_DIR, TEMPLATE_FILES, Settings
from .store import TASK_STATUSES, Store, now_iso
from .usage import set_job

log = logging.getLogger(__name__)

KIND_CHOICES = [app_commands.Choice(name=k, value=k) for k in DOC_KINDS]
STATUS_CHOICES = [app_commands.Choice(name=s, value=s) for s in TASK_STATUSES]
SCOPE_CHOICES = [
    app_commands.Choice(name="변경분 (지난 검토 이후 바뀐 부분만)", value="변경분"),
    app_commands.Choice(name="전체", value="전체"),
]
TEMPLATE_CHOICES = [app_commands.Choice(name=k, value=k) for k in TEMPLATE_FILES]
MAX_SOURCES_INLINE = 15
MAX_UPLOAD_BYTES = 25_000_000


def _sender(channel: discord.abc.Messageable):
    async def send(m: str) -> None:
        await channel.send(m)

    return send


def _filename(prefix: str, name: str, suffix: str) -> str:
    base = re.sub(r"[\\/:*?\"<>|\s]+", "_", name).strip("_")[:60]
    return f"{prefix}_{base}_{suffix}.md"


class ConfirmView(discord.ui.View):
    def __init__(self, owner_id: int, *, ok_label: str = "제작 기준으로 확정", ok_note: str = "작업을 생성합니다.", timeout: int = 300) -> None:
        super().__init__(timeout=timeout)
        self.owner_id = owner_id
        self.value: bool | None = None
        self.ok_note = ok_note
        self.confirm.label = ok_label

    async def interaction_check(self, interaction: discord.Interaction) -> bool:
        if interaction.user.id != self.owner_id:
            await interaction.response.send_message("명령을 실행한 사람만 승인할 수 있습니다.", ephemeral=True)
            return False
        return True

    @discord.ui.button(label="제작 기준으로 확정", style=discord.ButtonStyle.success)
    async def confirm(self, interaction: discord.Interaction, _: discord.ui.Button) -> None:
        self.value = True
        await interaction.response.edit_message(content=interaction.message.content + f"\n\n✅ **승인됨** — {self.ok_note}", view=None)
        self.stop()

    @discord.ui.button(label="취소", style=discord.ButtonStyle.secondary)
    async def cancel(self, interaction: discord.Interaction, _: discord.ui.Button) -> None:
        self.value = False
        await interaction.response.edit_message(content=interaction.message.content + "\n\n취소했습니다.", view=None)
        self.stop()


class FactoryBot(discord.Client):
    def __init__(self, settings: Settings, store: Store, ai: AIRouter, drive: DriveService) -> None:
        intents = discord.Intents.default()
        # /아트피드백 이 채널 메시지 내용·첨부를 읽으려면 필요 (Discord 개발자 포털 → Bot → Message Content Intent 도 켜야 함)
        intents.message_content = os.getenv("DISCORD_MESSAGE_CONTENT", "").strip().lower() in ("1", "true", "yes")
        super().__init__(intents=intents)
        self.settings = settings
        self.store = store
        self.ai = ai
        self.drive = drive
        self.tree = app_commands.CommandTree(self)
        self._doc_locks: dict[str, asyncio.Lock] = {}
        self._dev_lock = asyncio.Lock()  # 개발 작업은 한 번에 하나 (요금제 사용량·Unity 검증 충돌 방지)
        self._bg: set[asyncio.Task] = set()
        self._restart_pending = False
        self._resumed = False
        self._register_commands()
        self.tree.on_error = self._on_tree_error

    # ───────────── 공통 ─────────────
    async def setup_hook(self) -> None:
        self._bg.add(asyncio.create_task(self._inbox_loop(), name="inbox"))
        self._bg.add(asyncio.create_task(self._daily_loop(), name="daily"))
        self._bg.add(asyncio.create_task(self._restart_watch(), name="restart"))
        self._bg.add(asyncio.create_task(self._gitcare_loop(), name="gitcare"))
        if self.settings.guild_id:
            guild = discord.Object(id=self.settings.guild_id)
            self.tree.copy_global_to(guild=guild)
            synced = await self.tree.sync(guild=guild)
            log.info("길드 %s 에 명령 %d개 등록", self.settings.guild_id, len(synced))
        else:
            synced = await self.tree.sync()
            log.warning("DISCORD_GUILD_ID 가 없어 전역 등록했습니다 (반영까지 최대 1시간). 명령 %d개", len(synced))

    async def on_ready(self) -> None:
        log.info("로그인: %s (테스트 모드=%s, Drive=%s)", self.user, self.settings.test_mode, self.drive.mode)

    async def _on_tree_error(self, interaction: discord.Interaction, error: app_commands.AppCommandError) -> None:
        original = getattr(error, "original", error)
        if isinstance(original, FactoryError):
            msg = original.to_discord()
        elif isinstance(original, discord.Forbidden):
            msg = PermissionError_(
                "봇에게 이 채널에서 필요한 Discord 권한이 없습니다.",
                "봇 역할에 '메시지 보내기 / 공개 스레드 만들기 / 스레드에서 메시지 보내기 / 파일 첨부 / 메시지 기록 보기'를 주세요.",
            ).to_discord()
        else:
            log.exception("명령 처리 중 예외", exc_info=original)
            msg = f"**[알 수 없는 오류]** `{type(original).__name__}` — 봇 로그(data/bot.log)를 확인하세요."
        await self._reply(interaction, msg, ephemeral=True)

    @staticmethod
    async def _reply(interaction: discord.Interaction, content: str, *, ephemeral: bool = False) -> None:
        try:
            if interaction.response.is_done():
                await interaction.followup.send(clip(content, 1990), ephemeral=ephemeral)
            else:
                await interaction.response.send_message(clip(content, 1990), ephemeral=ephemeral)
        except discord.HTTPException:
            log.exception("오류 메시지 전송 실패")

    def _guard(self, interaction: discord.Interaction, *, needs_permission: bool) -> None:
        s = self.settings
        if interaction.guild_id is None:
            raise PermissionError_("이 봇은 서버 채널에서만 동작합니다.")
        if s.guild_id and interaction.guild_id != s.guild_id:
            raise PermissionError_("이 서버에서는 사용할 수 없는 봇입니다.")
        if not s.allowed_channel_ids:
            raise NotConfiguredError("봇이 동작할 채널이 지정되지 않았습니다.", ".env 의 DISCORD_ALLOWED_CHANNEL_IDS 에 채널 ID 를 넣으세요.")
        ch = interaction.channel
        ok = ch is not None and (
            ch.id in s.allowed_channel_ids
            or (isinstance(ch, discord.Thread) and ch.parent_id in s.allowed_channel_ids)
        )
        if not ok:
            mentions = " ".join(f"<#{c}>" for c in s.allowed_channel_ids)
            raise PermissionError_(f"이 채널에서는 동작하지 않습니다. 사용 가능한 채널: {mentions}")
        if needs_permission and not self._user_allowed(interaction.user):
            raise PermissionError_(
                "이 명령을 실행할 권한이 없습니다.",
                "관리자에게 DISCORD_ALLOWED_USER_IDS 또는 DISCORD_ALLOWED_ROLE_IDS 에 추가해 달라고 요청하세요.",
            )

    def _user_allowed(self, user: discord.abc.User) -> bool:
        s = self.settings
        if user.id in s.allowed_user_ids:
            return True
        if isinstance(user, discord.Member):
            if s.allow_admins and user.guild_permissions.administrator:
                return True
            if any(r.id in s.allowed_role_ids for r in user.roles):
                return True
        return False

    def _lock(self, doc_id: str) -> asyncio.Lock:
        lock = self._doc_locks.setdefault(doc_id, asyncio.Lock())
        if lock.locked():
            raise BusyError("이 문서에 대한 검토/확정 작업이 이미 진행 중입니다.", "끝난 뒤 다시 실행하세요. `/상태` 로 진행 상황을 볼 수 있습니다.")
        return lock

    def _base_channel(self, interaction: discord.Interaction) -> discord.TextChannel:
        ch = interaction.channel
        if isinstance(ch, discord.Thread):
            ch = ch.parent
        if not isinstance(ch, discord.TextChannel):
            raise InputError("일반 텍스트 채널(또는 그 아래 스레드)에서 실행하세요. 포럼/음성 채널은 지원하지 않습니다.")
        return ch

    async def _text_channel(self, interaction: discord.Interaction, channel_id: int | None) -> discord.TextChannel:
        """역할 채널(.env 의 DISCORD_*_CHANNEL_ID)이 있으면 그 채널, 없으면 명령을 실행한 채널."""
        if channel_id:
            try:
                ch = self.get_channel(channel_id) or await self.fetch_channel(channel_id)
            except (discord.NotFound, discord.Forbidden) as e:
                raise NotConfiguredError(
                    f"설정된 채널 <#{channel_id}> 에 접근할 수 없습니다.", "채널이 지워졌거나 봇에게 보기 권한이 없는지 확인하세요."
                ) from e
            if isinstance(ch, discord.TextChannel):
                return ch
        return self._base_channel(interaction)

    async def _create_thread(
        self, interaction: discord.Interaction, name: str, channel_id: int | None = None
    ) -> discord.Thread:
        base = await self._text_channel(interaction, channel_id)
        try:
            return await base.create_thread(
                name=clip(name, 95), type=discord.ChannelType.public_thread, auto_archive_duration=10080
            )
        except discord.Forbidden as e:
            raise PermissionError_("봇이 스레드를 만들 권한이 없습니다.", "봇 역할에 '공개 스레드 만들기' 권한을 주세요.") from e

    async def _doc_thread(self, interaction: discord.Interaction, doc_rec: dict[str, Any]) -> discord.Thread:
        """문서별 검토 스레드 (#기획-검토 채널). 기존 스레드가 있으면 재사용."""
        th = await self._existing_thread(doc_rec.get("thread_id"))
        if th is None:
            th = await self._create_thread(
                interaction, f"[{doc_rec['kind']}] {doc_rec['name']}", self.settings.review_channel_id
            )
        await self.store.set_thread(doc_rec["doc_id"], th.id)
        return th

    async def _existing_thread(self, thread_id: int | None) -> discord.Thread | None:
        if not thread_id:
            return None
        try:
            th = self.get_channel(thread_id) or await self.fetch_channel(thread_id)
            if isinstance(th, discord.Thread):
                if th.archived:
                    await th.edit(archived=False)
                return th
        except (discord.NotFound, discord.Forbidden):
            log.warning("스레드 %s 를 찾지 못해 새로 만듭니다", thread_id)
        return None

    # ───────────── 명령 등록 ─────────────
    def _register_commands(self) -> None:
        tree = self.tree

        @tree.command(name="템플릿", description="기획서 템플릿 파일을 받습니다 (종류를 비우면 전체)")
        @app_commands.describe(종류="받을 템플릿 종류")
        @app_commands.choices(종류=TEMPLATE_CHOICES)
        async def template_cmd(interaction: discord.Interaction, 종류: app_commands.Choice[str] | None = None) -> None:
            await self.cmd_template(interaction, 종류.value if 종류 else None)

        async def game_autocomplete(_: discord.Interaction, current: str) -> list[app_commands.Choice[str]]:
            known = [g for g in dict.fromkeys([*games.names(self.settings.ai), *self.store.games()]) if current.lower() in g.lower()]
            return [app_commands.Choice(name=g, value=g) for g in known[:25]]

        @tree.command(name="기획업데이트", description="작성한 기획서 파일을 제출 → 두 AI 가 검토 → Google Drive 게임 폴더에 업로드")
        @app_commands.describe(
            게임="게임 제목 (Drive 에 이 이름의 폴더로 분류됩니다)", 종류="기획서 종류",
            파일="작성한 기획서 (.md / .txt / .docx)", 리서치="웹/YouTube/GitHub 레퍼런스 조사 여부",
            제목="같은 종류의 문서를 여러 개 둘 때만 (예: 첫마을). 비우면 '게임_종류' 문서 하나로 계속 갱신",
            검토="False 면 AI 검토 없이 Drive 에 올리기만 합니다 (비용 0원)",
        )
        @app_commands.choices(종류=KIND_CHOICES)
        @app_commands.autocomplete(게임=game_autocomplete)
        async def submit_cmd(
            interaction: discord.Interaction, 게임: str, 종류: app_commands.Choice[str], 파일: discord.Attachment,
            리서치: bool = True, 제목: str | None = None, 검토: bool = True,
        ) -> None:
            await self.cmd_submit(interaction, games.canonical(self.settings.ai, 게임.strip()) if 게임.strip() else "", 종류.value, 파일, 리서치, (제목 or "").strip(), 검토)

        @tree.command(name="자료올리기", description="CSV·스프레드시트·이미지 등 자료 파일을 게임 폴더에 올립니다 (AI 검토 없음)")
        @app_commands.describe(게임="게임 제목", 파일="올릴 파일 (CSV/XLSX/JSON → 04_데이터, 그 외 → 05_자료)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def upload_cmd(interaction: discord.Interaction, 게임: str, 파일: discord.Attachment) -> None:
            await self.cmd_upload(interaction, games.canonical(self.settings.ai, 게임.strip()), 파일)

        @tree.command(name="기획검토", description="이미 Drive 에 있는 기획서를 다시 검토합니다 (Drive 에서 직접 수정했을 때)")
        @app_commands.describe(
            종류="기획서 종류", 문서="제출한 파일 이름, Drive 문서 링크 또는 파일 ID",
            게임="게임 제목 (처음 검토하는 Drive 문서일 때)", 리서치="웹/YouTube/GitHub 레퍼런스 조사 여부 (전체 검토일 때만)",
            범위="변경분: 지난 검토 이후 바뀐 부분만 (싸고 빠름) / 전체: 문서 전체 + 레퍼런스 조사",
        )
        @app_commands.choices(종류=KIND_CHOICES, 범위=SCOPE_CHOICES)
        @app_commands.autocomplete(게임=game_autocomplete)
        async def review_cmd(
            interaction: discord.Interaction, 종류: app_commands.Choice[str], 문서: str, 게임: str | None = None,
            리서치: bool = True, 범위: app_commands.Choice[str] | None = None,
        ) -> None:
            await self.cmd_review(
                interaction, 종류.value, 문서, 리서치, games.canonical(self.settings.ai, 게임.strip()) if 게임 else None, (범위.value if 범위 else "변경분")
            )

        @tree.command(name="기획확정", description="검토를 마친 기획서를 제작 기준으로 확정하고 개발·아트 작업을 생성합니다")
        @app_commands.describe(문서="문서 이름(제출한 파일 이름), Drive 링크 또는 파일 ID", 종류="처음 등록하는 문서일 때만 필요")
        @app_commands.choices(종류=KIND_CHOICES)
        async def confirm_cmd(
            interaction: discord.Interaction, 문서: str, 종류: app_commands.Choice[str] | None = None
        ) -> None:
            await self.cmd_update(interaction, 문서, 종류.value if 종류 else None)

        @tree.command(name="기획수정", description="요청을 적으면 AI 가 Drive 기획서를 고친 수정안을 보여주고, [반영]을 누르면 새 버전으로 저장합니다")
        @app_commands.describe(
            요청="고칠 내용 (예: 골드는 하우징 장식 구매에 쓴다, 어려운 마을은 주문 12개로 확정)",
            문서="문서 이름 (예: CatMergeTown_컨셉). 그 문서의 검토 스레드 안에서 실행하면 비워도 됩니다",
            재검토="반영한 뒤 바뀐 부분만 GPT·Claude 로 검토 (비용 추가)",
        )
        async def edit_cmd(
            interaction: discord.Interaction, 요청: str, 문서: str | None = None, 재검토: bool = False
        ) -> None:
            await self.cmd_edit(interaction, 요청.strip(), (문서 or "").strip(), 재검토)

        @tree.command(name="개발시작", description="DEV 에이전트가 작업(T-xxx)을 기획서대로 구현하고 작업 브랜치에 올립니다")
        @app_commands.describe(작업="작업 ID (예: T-001)", 메모="에이전트에게 추가로 전할 말 (선택)", 강제="선행 작업이 안 끝났어도 시작")
        async def dev_start_cmd(interaction: discord.Interaction, 작업: str, 메모: str = "", 강제: bool = False) -> None:
            await self.cmd_dev(interaction, 작업.strip().upper(), "start", 메모.strip(), 강제)

        @tree.command(name="개발수정", description="작업 브랜치의 결과물을 요청대로 DEV 에이전트가 고칩니다")
        @app_commands.describe(작업="작업 ID (예: T-001)", 요청="고칠 내용")
        async def dev_fix_cmd(interaction: discord.Interaction, 작업: str, 요청: str) -> None:
            await self.cmd_dev(interaction, 작업.strip().upper(), "fix", 요청.strip(), False)

        @tree.command(name="개발컨펌", description="작업 결과를 승인 → 검증(Unity 컴파일·테스트·완료 기준) 통과 시 main 에 반영")
        @app_commands.describe(작업="작업 ID (예: T-001)", 강제="완료 기준 점검이 '보완 필요'여도 반영 (컴파일·테스트 실패는 반영 안 됨)")
        async def dev_confirm_cmd(interaction: discord.Interaction, 작업: str, 강제: bool = False) -> None:
            await self.cmd_dev(interaction, 작업.strip().upper(), "confirm", "", 강제)

        async def art_set_autocomplete(it: discord.Interaction, current: str) -> list[app_commands.Choice[str]]:
            try:
                folders = await self.drive.game_folders(self._game(getattr(it.namespace, "게임", None)))
                names = sorted(f["name"] for f in await self.drive.list_children(folders["assets"], folders_only=True))
            except Exception:  # noqa: BLE001
                names = []
            return [app_commands.Choice(name=n, value=n) for n in names if current in n][:25]

        @tree.command(name="아트반영", description="🎨 아트 총괄: 아트 리소스를 Unity 프로젝트의 Art 폴더에 넣고 main 에 커밋")
        @app_commands.describe(
            세트="Drive 05_자료 의 아트 세트 폴더 (예: 아이콘_v1)", 파일="세트 대신 이 파일 하나를 반영",
            분류="파일을 넣을 폴더 (Items·Characters·UI·Effects·Audio …, 파일 반영 시)",
            게임="어느 게임인지 (비우면 기본 게임)",
        )
        @app_commands.autocomplete(세트=art_set_autocomplete, 게임=game_autocomplete)
        async def art_cmd(
            interaction: discord.Interaction, 세트: str | None = None, 파일: discord.Attachment | None = None, 분류: str = "",
            게임: str | None = None,
        ) -> None:
            self._guard(interaction, needs_permission=True)
            self._check_art(게임)
            if not 세트 and not 파일:
                raise InputError("`세트` 또는 `파일` 중 하나를 지정하세요.")
            await interaction.response.defer(thinking=True)
            files = [art.ArtFile(파일.filename, await 파일.read())] if 파일 else None
            name = 세트 or f"{(분류 or 'Misc')}_첨부"
            self._spawn(self._art_job(name, files, interaction.user.mention, 분류 if 파일 else "", 게임), "dev:ART")
            await interaction.followup.send(f"🎨 아트 총괄에게 맡겼습니다: `{name}` → 진행 상황은 `#아트-리소스` 에서")

        @tree.command(name="깃정리", description="🧹 지금 바로 Git 정리 (반영된 작업 브랜치 삭제·로컬 main 동기화) — 평소엔 1시간마다 자동")
        async def gitcare_cmd(interaction: discord.Interaction) -> None:
            self._guard(interaction, needs_permission=True)
            await interaction.response.send_message("🧹 Git 정리를 시작했습니다 (진행 중인 개발 단계가 끝나면 실행) → `#개발-작업`")
            self._spawn(self._gitcare_once(interaction.user.mention, always_report=True), "gitcare-now")

        @tree.command(name="빌드", description="🏗️ Jenkins 로 빌드를 뽑습니다 (AOS = Android APK/AAB, 내 PC 에도 복사)")
        @app_commands.describe(플랫폼="빌드할 플랫폼", 브랜치="빌드할 브랜치 (비우면 /빌드설정 의 기본 브랜치)",
                               종류="개발·QA(시간 10배·디버그 메뉴) 또는 출시", 형식="APK(폰 설치) 또는 AAB(구글 플레이)", 게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        @app_commands.choices(
            플랫폼=[app_commands.Choice(name="AOS (Android)", value="aos")],
            종류=[app_commands.Choice(name="개발·QA", value="dev"), app_commands.Choice(name="출시", value="release")],
            형식=[app_commands.Choice(name="APK", value="apk"), app_commands.Choice(name="AAB", value="aab")],
        )
        async def build_cmd(interaction: discord.Interaction, 플랫폼: str, 브랜치: str | None = None,
                            종류: str | None = None, 형식: str | None = None, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            game = self._ai_for(게임, "build")["game"]
            if any(j.get_name() == "build" for j in self._bg):
                raise BusyError("이미 빌드가 진행 중입니다.", "끝나면 다시 요청하세요 (Jenkins 는 한 번에 하나씩 빌드).")
            await interaction.response.send_message(f"🏗️ `{game}` AOS 빌드를 Jenkins 에 요청합니다 → 진행 상황은 빌드 채널(`#빌드`, 없으면 `#개발-작업`)에서")
            self._spawn(self._build_job(브랜치 or "", 종류 or "dev", 형식 or "apk", interaction.user.mention, game), "build")

        @tree.command(name="점검", description="🔍 자동 점검: 테스트 전체 + 전체 플레이(TC 항목·캡처)를 돌려 결과를 올립니다 (AI 사용 없음, 비용 0)")
        @app_commands.describe(브랜치="점검할 브랜치 (비우면 main)", 게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def qa_cmd(interaction: discord.Interaction, 브랜치: str | None = None, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            game = self._ai_for(게임, "qa")["game"]
            if any(j.get_name() == "qa" for j in self._bg):
                raise BusyError("이미 자동 점검이 진행 중입니다.", "끝나면 결과가 올라옵니다.")
            await interaction.response.send_message(f"🔍 `{game}` 자동 점검을 시작합니다 → 결과는 `#qa` 채널(없으면 `#빌드`)에 올라옵니다 (20~40분).")
            self._spawn(self._qa_job(브랜치 or "main", interaction.user.mention, game), "qa")

        @tree.command(name="빌드설정", description="🏗️ 빌드에 쓸 깃 저장소·브랜치·Jenkins 자격 증명 ID·복사 폴더 (비우면 현재 설정 보기)")
        @app_commands.describe(깃주소="깃 저장소 주소 (예: https://github.com/계정/저장소.git)", 브랜치="기본 브랜치",
                               인증id="Jenkins 자격 증명 ID (비공개 저장소, '-' 를 넣으면 지움)", 복사폴더="빌드 결과를 복사할 내 PC 폴더 ('-' 를 넣으면 복사 안 함)",
                               제외폴더="빌드에서 뺄 폴더, 쉼표 구분 (예: Assets/TEST) — '-' 를 넣으면 다 넣음",
                               게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def build_settings_cmd(interaction: discord.Interaction, 깃주소: str | None = None, 브랜치: str | None = None,
                                     인증id: str | None = None, 복사폴더: str | None = None,
                                     제외폴더: str | None = None, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            ai = self._ai_for(게임)
            changes = {k: ("" if v.strip() == "-" else v) for k, v in
                       {"git_url": 깃주소, "git_branch": 브랜치, "git_credentials": 인증id, "copy_to": 복사폴더,
                        "exclude_paths": 제외폴더}.items() if v}
            note = ""
            if changes:
                build.save_overrides(ai, self.settings.data_dir, changes)
                cfg = build.load_config(ai, BOT_ROOT, self.settings.data_dir)
                try:
                    if await build.is_up(cfg):
                        await build.setup_job(cfg)
                        note = "\n✅ Jenkins 작업 기본값에도 반영했습니다."
                    else:
                        note = "\n(Jenkins 가 꺼져 있어 다음 `/빌드` 때 반영됩니다 — 빌드할 때마다 이 설정을 넘깁니다.)"
                except FactoryError as e:
                    note = f"\n⚠️ Jenkins 반영 실패: {e.message} (빌드 요청 때는 이 설정이 그대로 쓰입니다)"
            cfg = build.load_config(ai, BOT_ROOT, self.settings.data_dir)
            await interaction.response.send_message(("✏️ 바꿨습니다.\n" if changes else "") + build.settings_text(cfg) + note, ephemeral=True)

        @tree.command(name="아트피드백", description="🎨 #아트-피드백 에 올린 글·이미지를 모아 레퍼런스 조사 → 개선 방향 + 개선 이미지 (OpenAI 크레딧)")
        @app_commands.describe(최근개수="처음 정리할 때 가져올 최근 메시지 수 (이후엔 지난 정리 이후 것만)",
                               이미지수="뽑을 개선 이미지 수 (0 = 이미지 없이 정리만, 기본 3)", 게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def art_feedback_cmd(interaction: discord.Interaction, 최근개수: int | None = None, 이미지수: int | None = None, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            self._check_art(게임)
            if any(j.get_name() == "art-feedback" for j in self._bg):
                raise BusyError("이미 아트 피드백 정리가 진행 중입니다.")
            await interaction.response.send_message("🎨 아트 피드백을 모아 정리합니다 (레퍼런스 조사 → 개선 이미지) — 결과는 `#아트-피드백` 스레드에")
            self._spawn(self._art_feedback_job(interaction.user, 최근개수, 이미지수, 게임), "art-feedback")

        @tree.command(name="반영", description="✅ 승인 대기 중인 아트 브랜치(art/...)를 main 에 반영 (비우면 대기 목록)")
        @app_commands.describe(브랜치="반영할 브랜치 (예: art/T-078-080). 비우면 승인 대기 목록을 보여 줍니다", 게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def approve_merge_cmd(interaction: discord.Interaction, 브랜치: str | None = None, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            self._check_art(게임)
            if not 브랜치:
                await interaction.response.defer(thinking=True)
                waiting = await self._pending_art_branches(게임)
                await interaction.followup.send(
                    "✅ 승인 대기 브랜치:\n" + "\n".join(f"- `{b}`" for b in waiting) + "\n`/반영 브랜치:<이름>` 으로 반영하세요."
                    if waiting else "승인 대기 중인 아트 브랜치가 없습니다.")
                return
            b = 브랜치.strip()
            if not re.fullmatch(r"art/[A-Za-z0-9._-]+", b):
                raise InputError(f"`{b}` 는 반영할 수 있는 브랜치가 아닙니다.", "`art/` 로 시작하는 아트 브랜치만 반영합니다. `/반영` 으로 목록을 보세요.")
            if any(j.get_name() == "approve-merge" for j in self._bg):
                raise BusyError("이미 반영 작업이 진행 중입니다.")
            await interaction.response.send_message(f"✅ `{b}` → main 반영을 시작합니다 ({interaction.user.mention})")
            self._spawn(self._approve_merge_job(b, interaction.user, interaction.channel, 게임), "approve-merge")

        @tree.command(name="일정", description="📅 마일스톤별 진행률·예상 완료·지연 여부")
        @app_commands.describe(게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def schedule_cmd(interaction: discord.Interaction, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=False)
            await interaction.response.defer(thinking=True)
            for part in split_text(schedule.report(self._view(게임))):
                await interaction.followup.send(part)

        @tree.command(name="일정생성", description="📅 일정 관리 AI가 작업을 마일스톤으로 묶고 목표 일정을 짭니다 (요금제 사용)")
        @app_commands.describe(게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def schedule_gen_cmd(interaction: discord.Interaction, 게임: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            self._ai_for(게임, "dev")
            await interaction.response.send_message("📅 일정 생성을 시작했습니다 → `#개발-작업`")
            self._spawn(self._schedule_job(interaction.user.mention, 게임), "sched")

        @tree.command(name="일정추가", description="📅 일정과 함께 새 일감을 넣으면 작업으로 나눠 마일스톤에 넣고 자동 진행합니다")
        @app_commands.describe(내용="해야 할 일 / 추가 기획 내용", 마감="마감 (예: 12/5, 12/5 18:00)", 파일="기획 내용 파일 (.md/.txt/.docx, 선택)", 게임="어느 게임인지 (비우면 기본 게임)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def work_add_cmd(
            interaction: discord.Interaction, 내용: str = "", 마감: str = "", 파일: discord.Attachment | None = None,
            게임: str | None = None,
        ) -> None:
            self._guard(interaction, needs_permission=True)
            self._ai_for(게임, "dev")
            text = 내용
            if 파일:
                text += "\n\n[첨부 기획 내용]\n" + attachment_to_text(파일.filename, await 파일.read())
            if not text.strip():
                raise InputError("`내용` 이나 `파일` 을 넣어 주세요.")
            await interaction.response.send_message("📥 일감을 일정 관리 AI에게 넘겼습니다 → `#개발-작업`")
            self._spawn(self._work_job(text, 마감, interaction.user.mention, 게임), "sched")

        @tree.command(name="자동진행", description="개발 작업을 자동으로 계속 진행 (개발 → 검증 → main 반영 → 다음 작업)")
        @app_commands.describe(설정="켜기 / 끄기")
        @app_commands.choices(설정=[app_commands.Choice(name="켜기", value="on"), app_commands.Choice(name="끄기", value="off")])
        async def autopilot_cmd(interaction: discord.Interaction, 설정: app_commands.Choice[str]) -> None:
            self._guard(interaction, needs_permission=True)
            await interaction.response.defer(thinking=True)
            msg = await self._autopilot_toggle(설정.value == "on", interaction.user.mention)
            await interaction.followup.send(clip(msg, 1900))

        @tree.command(name="상태", description="검토·제작 중인 문서와 작업 진행 상태를 보여줍니다")
        @app_commands.describe(문서="특정 문서만 자세히 보기 (이름 일부 또는 링크)")
        async def status_cmd(interaction: discord.Interaction, 문서: str | None = None) -> None:
            await self.cmd_status(interaction, 문서)

        @tree.command(name="작업변경", description="작업의 진행 상태를 바꿉니다")
        @app_commands.describe(작업="작업 ID (예: T-003)", 상태="새 상태", 메모="변경 사유 (선택)")
        @app_commands.choices(상태=STATUS_CHOICES)
        async def task_cmd(
            interaction: discord.Interaction, 작업: str, 상태: app_commands.Choice[str], 메모: str = ""
        ) -> None:
            await self.cmd_task(interaction, 작업, 상태.value, 메모)

        @tree.command(name="사용량", description="OpenAI·Claude 예상 사용 금액 (오늘 / 이번 달 / 전체, 작업·문서별)")
        @app_commands.describe(문서="특정 문서만 보기 (이름 일부)")
        async def usage_cmd(interaction: discord.Interaction, 문서: str | None = None) -> None:
            self._guard(interaction, needs_permission=True)
            text = usage.report(usage.load(self.settings.data_dir), float(self.settings.ai.get("usd_krw", 1400)), doc=문서)
            await interaction.response.send_message(clip(text, 1990), ephemeral=True)

        @tree.command(name="연동확인", description="Discord / OpenAI / Claude / Drive 연동 상태를 확인합니다")
        async def check_cmd(interaction: discord.Interaction) -> None:
            self._guard(interaction, needs_permission=True)
            await interaction.response.send_message(integration_report(self.settings, self.ai, self.drive), ephemeral=True)

    # ───────────── /기획검토 ─────────────
    # ── 어느 게임인지 (config/games.yaml) ──
    def _game(self, name: str | None) -> str:
        return games.canonical(self.settings.ai, name)

    def _ai_for(self, name: str | None, need: str = "") -> dict[str, Any]:
        return games.config(self.settings.ai, name, need)

    def _task_game(self, t: dict[str, Any]) -> str:
        return games.of_task(self.settings.ai, self.store, t)

    def _dev_cfg(self, game: str | None) -> devpipe.DevConfig:
        return devpipe.load_dev_config(self._ai_for(game, "dev"), BOT_ROOT)

    def _view(self, game: str | None) -> games.GameView:
        return games.GameView(self.settings.ai, self.store, game)

    def _milestone_of(self, t: dict[str, Any]) -> int:
        return schedule.milestone_of(self._view(self._task_game(t)), t["id"])

    def _check_art(self, game: str | None) -> None:
        ai = self._ai_for(game)
        if ai["hold"].get("art"):
            raise InputError(f"`{ai['game']}` 은(는) 아트 반영을 보류 중입니다.", ai["hold"]["art"])

    async def _folders(self, game: str | None) -> dict[str, str]:
        """게임 폴더(루트 설정 시) 또는 .env 의 개별 폴더 ID."""
        if game and (self.settings.drive_root_folder_id or self.drive.mode == "local-mock"):
            return await self.drive.game_folders(game)
        s = self.settings
        return {"planning": s.drive_planning_folder_id, "review": s.drive_review_folder_id, "baseline": s.drive_baseline_folder_id}

    def _resolve_ref(self, ref: str) -> str:
        """봇이 기록한 문서(제출 파일 이름 등)면 Drive 문서 ID 로 바꾼다."""
        rec = self.store.find_by_title(ref.strip()) or self.store.find_doc(ref.strip())
        return rec["doc_id"] if rec and not rec["doc_id"].startswith("draft:") else ref

    async def cmd_review(
        self, interaction: discord.Interaction, kind: str, ref: str, research: bool, game: str | None = None, scope: str = "변경분"
    ) -> None:
        self._guard(interaction, needs_permission=True)
        await interaction.response.defer(thinking=True)
        doc = await self.drive.get_doc(self._resolve_ref(ref))
        set_job("기획검토", doc.name)
        lock = self._lock(doc.id)
        async with lock:
            game = game or (self.store.doc(doc.id) or {}).get("game")
            rec = await self.store.upsert_doc(doc_id=doc.id, name=doc.name, kind=kind, link=doc.link, game=game)
            thread = await self._doc_thread(interaction, rec)
            await self.store.set_status(doc.id, "검토 중")
            delta, note = self._delta_for(doc) if scope == "변경분" else (None, "전체 검토")
            if delta is not None and not delta.strip():
                await self.store.set_status(doc.id, "검토 완료")
                await interaction.followup.send(f"`{doc.name}` 은(는) 지난 검토 이후 바뀐 내용이 없어 검토하지 않았습니다. (비용 0원)")
                return
            await interaction.followup.send(f"`{doc.name}` 검토를 시작했습니다 ({note}) → {thread.mention}")
            await self._review_header(
                thread, interaction, kind, doc.name, f"Drive 버전 `{doc.version}` · 해시 `{doc.short_hash}` · **{note}**"
            )
            try:
                outcome = await run_review(
                    self.settings, self.ai, doc, kind, research=research, progress=_sender(thread), delta=delta
                )
            except FactoryError as e:
                await self.store.set_status(doc.id, "검토 실패")
                await thread.send(e.to_discord())
                raise
            folders = await self._folders(game)
            await self._finish_review(interaction, thread, doc, outcome, folders.get("review", ""))

    async def _review_header(
        self, thread: discord.Thread, interaction: discord.Interaction, kind: str, name: str, detail: str
    ) -> None:
        await thread.send(
            f"## 🧐 기획 검토 시작 — [{kind}] {name}\n"
            f"요청: {interaction.user.mention} · {detail}\n"
            f"1차 검토 `{self.settings.role('reviewer').get('provider')}` → 재검토 `{self.settings.role('critic').get('provider')}`"
            + (" · 🧪 테스트 모드" if self.settings.test_mode else ""),
            suppress_embeds=True,
        )

    def _delta_for(self, doc: DriveDoc) -> tuple[str | None, str]:
        """변경분 검토용 diff. 비교할 지난 검토본이 없으면 (None, 안내) → 전체 검토."""
        last = self.store.last_reviewed_text(doc.id)
        if last is None:
            return None, "지난 검토본이 없어 전체 검토"
        rec, old = last
        return unified_diff(old, doc.content), f"변경분 검토 — {rec['review_id']} 이후"

    async def _upload_only(
        self, interaction: discord.Interaction, game: str, kind: str, title: str, text: str, filename: str
    ) -> None:
        """/기획업데이트 검토:False — AI 없이 Drive 에 올리기만."""
        rec = self.store.find_by_title(title, game)
        async with self._lock(rec["doc_id"] if rec else f"title:{game}/{title}"):
            folders = await self._folders(game)
            doc = await self.drive.upsert_doc(folders.get("planning", ""), title, text)
            rec = await self.store.upsert_doc(doc_id=doc.id, name=doc.name, kind=kind, link=doc.link, game=game)
            await self.store.set_status(doc.id, "업로드 (검토 안 함)")
            thread = await self._existing_thread(rec.get("thread_id"))
            msg = (
                f"☁️ `{doc.name}` 을(를) Drive `{game}/01_기획서` 에 올렸습니다 (Drive 버전 `{doc.version}`, AI 검토 없음 · 0원)."
                + (f"\n<{doc.link}>" if doc.link.startswith("http") else "")
                + f"\n검토가 필요하면 `/기획검토 종류:{kind} 문서:{doc.name}` (기본: 바뀐 부분만)"
            )
            if thread:
                await thread.send(f"📥 {interaction.user.mention} 제출 파일 `{filename}`\n" + msg)
            await interaction.followup.send(msg + (f"\n→ {thread.mention}" if thread else ""))

    # ───────────── /템플릿 ─────────────
    async def cmd_template(self, interaction: discord.Interaction, kind: str | None) -> None:
        self._guard(interaction, needs_permission=False)
        names = [kind] if kind else list(TEMPLATE_FILES)
        files = [discord.File(TEMPLATE_DIR / TEMPLATE_FILES[k], filename=TEMPLATE_FILES[k]) for k in names]
        await interaction.response.send_message(
            "📄 기획서 템플릿입니다. 내려받아 메모장/VS Code/Word 로 작성한 뒤 "
            + (f"<#{self.settings.submit_channel_id}> 에서 " if self.settings.submit_channel_id else "")
            + "`/기획업데이트` 로 제출하세요.",
            files=files,
        )

    # ───────────── /기획업데이트 (파일 제출 → 검토 → Drive 업로드) ─────────────
    async def cmd_submit(
        self, interaction: discord.Interaction, game: str, kind: str, attachment: discord.Attachment, research: bool,
        subtitle: str = "", review: bool = True,
    ) -> None:
        self._guard(interaction, needs_permission=True)
        if not game:
            raise InputError("게임 제목을 입력하세요.")
        text = attachment_to_text(attachment.filename, await attachment.read())
        # Discord 는 첨부 파일 이름의 한글을 지워 버리므로 파일 이름을 제목으로 쓰지 않는다.
        # 문서 제목 = "<게임>_<종류>" (+ "_<제목>"). 같은 조합으로 다시 내면 같은 문서의 새 버전이 된다.
        title = clip("_".join(x for x in (game, kind, subtitle) if x), 80)
        set_job("기획업데이트", title)
        await interaction.response.defer(thinking=True)
        if not review:
            await self._upload_only(interaction, game, kind, title, text, attachment.filename)
            return

        rec = self.store.find_by_title(title, game)
        lock = self._lock(rec["doc_id"] if rec else f"title:{game}/{title}")
        async with lock:
            thread = await self._existing_thread(rec.get("thread_id") if rec else None)
            if thread is None:
                thread = await self._create_thread(interaction, f"[{game}][{kind}] {title}", self.settings.review_channel_id)
            if rec:
                await self.store.set_status(rec["doc_id"], "검토 중")
            await interaction.followup.send(
                f"📥 `{attachment.filename}` 제출 접수 ({len(text):,}자). 검토 → Drive 업로드를 진행합니다 → {thread.mention}"
            )
            await self._review_header(thread, interaction, kind, title, f"게임 `{game}` · 제출 파일 `{attachment.filename}`")

            # 1) 검토 (업로드 전 내용 기준)
            draft = DriveDoc(
                id="", name=title, mime_type="text/markdown", link=attachment.url,
                version="제출본", modified_time=now_iso(), content=text,
            )
            try:
                outcome = await run_review(self.settings, self.ai, draft, kind, research=research, progress=_sender(thread))
            except FactoryError as e:
                if rec:
                    await self.store.set_status(rec["doc_id"], "검토 실패")
                await thread.send(e.to_discord() + "\n> 파일을 고쳐 다시 `/기획업데이트` 하세요. Drive 에는 올리지 않았습니다.")
                raise

            # 2) 검토가 끝난 기획서를 Drive <게임>/01_기획서 에 업로드 (같은 이름이면 새 버전으로 갱신)
            await thread.send(f"☁️ 기획서를 Google Drive `{game}/01_기획서` 에 올리는 중…")
            folders: dict[str, str] = {}
            try:
                folders = await self._folders(game)
                doc = await self.drive.upsert_doc(folders.get("planning", ""), title, text)
            except FactoryError as e:
                await thread.send("검토는 끝났지만 기획서를 Drive 에 올리지 못했습니다.\n" + e.to_discord())
                doc = draft
                doc.id = f"draft:{game}/{title}"
            outcome.doc = doc
            outcome.report_markdown = build_review_report(outcome)

            await self.store.upsert_doc(doc_id=doc.id, name=doc.name, kind=kind, link=doc.link, game=game)
            await self.store.set_thread(doc.id, thread.id)
            await self._finish_review(interaction, thread, doc, outcome, folders.get("review", ""))

    # ───────────── /자료올리기 ─────────────
    async def cmd_upload(self, interaction: discord.Interaction, game: str, attachment: discord.Attachment) -> None:
        self._guard(interaction, needs_permission=True)
        if not game:
            raise InputError("게임 제목을 입력하세요.")
        if attachment.size > MAX_UPLOAD_BYTES:
            raise InputError(f"`{attachment.filename}` 이(가) 너무 큽니다 ({attachment.size // 1_000_000}MB).", "25MB 이하만 올릴 수 있습니다.")
        await interaction.response.defer(thinking=True)
        folders = await self._folders(game)
        is_data = attachment.filename.lower().endswith(DATA_EXT)
        key = "data" if is_data else "assets"
        if not folders.get(key):
            raise NotConfiguredError("자료를 올릴 게임 폴더가 없습니다.", ".env 에 DRIVE_ROOT_FOLDER_ID 를 설정하세요.")
        saved = await self.drive.upload_file(
            folders[key], attachment.filename, await attachment.read(), attachment.content_type or "application/octet-stream"
        )
        await interaction.followup.send(
            f"☁️ `{attachment.filename}` → `{game}/{GAME_SUBFOLDERS[key]}` 업로드 완료"
            + (f"\n<{saved.link}>" if saved.link.startswith("http") else "")
        )

    async def _finish_review(
        self, interaction: discord.Interaction, thread: discord.Thread, doc: DriveDoc, outcome: Any, review_folder: str
    ) -> None:
        """검토 보고서를 Drive 검토 폴더에 저장하고, 기록을 남기고, 스레드에 게시한다."""
        filename = _filename("검토", doc.name, outcome.at[:16].replace(":", ""))
        saved_link = ""
        try:
            saved = await self.drive.save_text(review_folder, filename, outcome.report_markdown)
            saved_link = saved.link
        except FactoryError as e:
            await thread.send("검토는 끝났지만 Drive 저장에 실패했습니다.\n" + e.to_discord())

        review = await self.store.add_review(
            doc.id,
            {
                "by": str(interaction.user),
                "by_id": interaction.user.id,
                "drive_version": doc.version,
                "modified_time": doc.modified_time,
                "sha256": doc.sha256,
                "reviewer_model": outcome.reviewer.label,
                "critic_model": outcome.critic.label,
                "has_disagreement": outcome.has_disagreement,
                "source_count": len(outcome.sources),
                "result_link": saved_link,
                "scope": "변경분" if getattr(outcome, "delta", False) else "전체",
            },
            content=doc.content,
        )
        await self._post_review(thread, doc, outcome, review, filename)

    async def _post_review(self, thread: discord.Thread, doc: DriveDoc, o: Any, review: dict[str, Any], filename: str) -> None:
        head = (
            f"## 📋 검토 결과 {review['review_id']} — {doc.name}\n"
            f"1차 `{o.reviewer.label}` / 재검토 `{o.critic.label}`"
            + (f"\n📁 Drive 저장: {review['result_link']}" if review.get("result_link") else "")
            + f"\n\n### 요약\n{o.summary}"
        )
        if o.critic_summary:
            head += f"\n\n### 재검토 요약\n{o.critic_summary}"
        await send_long(thread, head)

        if o.has_disagreement:
            await send_long(thread, f"## ⚠️ 두 모델의 이견\n{o.disagreements}")
        else:
            await thread.send("## ✅ 두 모델의 이견\n없음 (재검토 모델이 1차 검토에 이견을 표시하지 않았습니다)")

        if o.sources:
            lines = [f"- [{clip(s.title, 80)}](<{s.url}>) · `{s.via}`" for s in o.sources[:MAX_SOURCES_INLINE]]
            more = f"\n…외 {len(o.sources) - MAX_SOURCES_INLINE}건 (첨부 파일 참고)" if len(o.sources) > MAX_SOURCES_INLINE else ""
            await send_long(thread, "## 📚 출처\n" + "\n".join(lines) + more)
        if o.research.warnings:
            await send_long(thread, "조사 경고:\n" + "\n".join(f"- {w}" for w in o.research.warnings))

        await thread.send(
            (
                "📎 전체 검토본 (누락·모순·모호·보완 제안·확인 질문 포함)\n"
                "- 수정이 필요하면 파일을 고쳐 다시 `/기획업데이트` (같은 게임·종류(·제목)로 내면 Drive 에 새 버전으로 올라갑니다)\n"
                f"- 이대로 제작에 들어가려면 `/기획확정 문서:{doc.name}`"
            ),
            file=_md_file(o.report_markdown, filename),
        )

    # ───────────── /기획업데이트 ─────────────
    async def cmd_update(self, interaction: discord.Interaction, ref: str, kind: str | None) -> None:
        self._guard(interaction, needs_permission=True)
        await interaction.response.defer(thinking=True)
        doc = await self.drive.get_doc(self._resolve_ref(ref))
        set_job("기획확정", doc.name)
        rec = self.store.doc(doc.id)
        kind = kind or (rec or {}).get("kind")
        if not kind:
            raise InputError("처음 등록하는 문서입니다. `종류` 옵션을 함께 지정하세요.")
        self._lock(doc.id)  # 진행 중이면 여기서 BusyError

        last_review = (rec or {}).get("reviews", [])[-1:] or [None]
        last_review = last_review[0]
        last_base = ((rec or {}).get("baselines") or [None])[-1]
        notes = []
        if not last_review:
            notes.append("⚠️ 이 문서는 검토 기록이 없습니다 (`/기획업데이트` 로 제출하면 검토됩니다).")
        elif last_review["sha256"] == doc.sha256:
            notes.append(f"ℹ️ 최근 검토({last_review['review_id']}) 이후 문서 내용이 바뀌지 않았습니다.")
        else:
            notes.append(f"최근 검토 {last_review['review_id']} (Drive 버전 {last_review['drive_version']}) 이후 수정됨")
        if last_base and last_base["sha256"] == doc.sha256:
            notes.append(f"⚠️ 이미 v{last_base['baseline_no']} 로 확정된 내용과 같습니다. 확정하면 같은 내용으로 새 버전과 작업이 생깁니다.")
        next_no = len((rec or {}).get("baselines", [])) + 1
        skip_kinds = self.settings.ai.get("pipeline", {}).get("planning", {}).get("skip_task_kinds", ["컨셉"])
        make_tasks = kind not in skip_kinds

        view = ConfirmView(interaction.user.id, ok_note="작업을 생성합니다." if make_tasks else "기준 버전을 고정합니다.")
        await interaction.followup.send(
            f"## 제작 기준 확정 확인 — [{kind}] {doc.name}\n"
            f"- 문서: <{doc.link}>\n- Drive 버전 `{doc.version}` · 수정 {doc.modified_time} · 해시 `{doc.short_hash}`\n"
            f"- 확정 시 버전: **v{next_no}**\n" + "\n".join(f"- {n}" for n in notes)
            + (
                "\n\n확정하면 이 내용을 기준으로 개발·아트 작업을 생성합니다 (AI 비용 발생). Git 커밋/푸시/병합/배포는 하지 않습니다."
                if make_tasks
                else f"\n\n{kind} 문서는 **기준 버전만 고정**하고 작업 목록은 만들지 않습니다 (AI 호출 없음 · 0원). "
                "개발·아트 작업은 메커닉/레벨/콘텐츠 기획서를 확정할 때 만들어집니다."
            )
            + " (5분 안에 선택)",
            view=view,
        )
        if await view.wait() or not view.value:
            if view.value is None:
                await interaction.followup.send("시간이 지나 확정을 취소했습니다.")
            return

        lock = self._lock(doc.id)
        async with lock:
            # 승인 대기 중 문서가 바뀌었을 수 있으므로 다시 읽는다
            fresh = await self.drive.get_doc(doc.id)
            if fresh.sha256 != doc.sha256:
                raise InputError("승인을 기다리는 동안 Drive 문서가 수정되었습니다.", "`/기획확정` 을 다시 실행해 최신 내용을 확인하세요.")
            rec = await self.store.upsert_doc(doc_id=doc.id, name=doc.name, kind=kind, link=doc.link, game=(rec or {}).get("game"))
            doc_thread = await self._doc_thread(interaction, rec)
            baseline = await self.store.add_baseline(
                doc.id,
                content=doc.content,
                record={
                    "approved_by": str(interaction.user),
                    "approved_by_id": interaction.user.id,
                    "drive_version": doc.version,
                    "modified_time": doc.modified_time,
                    "sha256": doc.sha256,
                    "link": doc.link,
                    "based_on_review": last_review["review_id"] if last_review else None,
                },
            )
            no = baseline["baseline_no"]
            if not make_tasks:
                await self._baseline_only(interaction, doc, kind, rec, doc_thread, no)
                return
            prod = await self._create_thread(interaction, f"[제작] {doc.name} v{no}", self.settings.task_channel_id)
            await self.store.update_baseline(doc.id, no, thread_id=prod.id)
            await doc_thread.send(
                f"## 🔒 제작 기준 v{no} 확정\n승인 {interaction.user.mention} · Drive 버전 `{doc.version}` · 해시 `{doc.short_hash}`\n"
                f"작업 스레드 → {prod.mention}"
            )
            await interaction.followup.send(f"v{no} 확정 완료. 작업 목록을 {prod.mention} 에 게시합니다.")
            await prod.send(
                f"## 🏭 제작 작업 — [{kind}] {doc.name} v{no}\n기준 문서: <{doc.link}>\n"
                f"Drive 버전 `{doc.version}` · 해시 `{doc.short_hash}` · 승인 {interaction.user.mention}\n"
                "> 봇은 Git 커밋·푸시·병합·배포를 하지 않습니다. 담당자가 승인을 받아 직접 진행합니다."
            )

            async def progress(m: str) -> None:
                await prod.send(m)

            try:
                plan = await run_task_planning(self.settings, self.ai, doc, kind, no, progress=progress)
            except FactoryError as e:
                await self.store.update_baseline(doc.id, no, status=f"기준 v{no} 확정 (작업 생성 실패)")
                await prod.send("기준 문서는 확정됐지만 작업 생성에 실패했습니다.\n" + e.to_discord())
                raise
            created = await self.store.add_tasks(doc.id, no, plan.tasks)
            report = build_baseline_report(doc, kind, baseline, created, plan)

            filename = _filename("확정", doc.name, f"v{no}")
            baseline_folder = (await self._folders(rec.get("game"))).get("baseline", "")
            links = {}
            for label, fname, text in (
                ("report_link", filename, report),
                ("snapshot_link", _filename("확정본", doc.name, f"v{no}"), doc.content),
            ):
                try:
                    links[label] = (await self.drive.save_text(baseline_folder, fname, text)).link
                except FactoryError as e:
                    await prod.send(f"Drive 저장 실패 ({fname})\n" + e.to_discord())
            if links:
                await self.store.update_baseline(doc.id, no, **links)

            dev = sum(1 for t in created if t["track"] == "개발")
            await prod.send(
                f"### 작업 {len(created)}건 (개발 {dev} / 아트 {len(created) - dev}) · 분해 `{plan.planner.label}`"
                + (f"\n📁 Drive 기록: {links['report_link']}" if links.get("report_link") else "")
            )
            for t in created:
                await send_long(prod, format_task(t))
            if plan.checker_disagreements and plan.checker_disagreements.strip() not in ("없음", "- 없음"):
                await send_long(prod, f"## ⚠️ 교차 검토 이견 (`{plan.checker.label}`)\n{plan.checker_disagreements}")
            if plan.open_questions:
                await send_long(prod, "## ❓ 결정이 필요한 질문\n" + "\n".join(f"- {q}" for q in plan.open_questions))
            if plan.warnings:
                await send_long(prod, "## 자동 검사 경고\n" + "\n".join(f"- {w}" for w in plan.warnings))
            await prod.send("📎 확정 기록 전체 / 상태 변경은 `/작업변경 작업:T-001 상태:진행`", file=_md_file(report, filename))

    # ───────────── /기획수정 (채팅 요청 → 수정안 → 승인 → Drive 새 버전) ─────────────
    async def cmd_edit(self, interaction: discord.Interaction, request: str, ref: str, rereview: bool) -> None:
        self._guard(interaction, needs_permission=True)
        if not request:
            raise InputError("고칠 내용을 `요청` 에 적어 주세요.")
        rec = None
        if ref:
            rec = self.store.find_by_title(ref) or self.store.find_doc(ref)
        elif isinstance(interaction.channel, discord.Thread):
            rec = self.store.find_by_thread(interaction.channel.id)
        if rec is None and not ref:
            raise InputError(
                "어느 문서를 고칠지 모르겠습니다.",
                "`문서:` 에 이름(예: CatMergeTown_컨셉)을 적거나, 그 문서의 검토 스레드 안에서 실행하세요.",
            )
        await interaction.response.defer(thinking=True)
        doc = await self.drive.get_doc(rec["doc_id"] if rec else ref)
        rec = rec or self.store.doc(doc.id)
        if rec is None:
            raise InputError(f"`{doc.name}` 은(는) 봇에 등록되지 않은 문서입니다.", "먼저 `/기획업데이트` 또는 `/기획검토` 로 등록하세요.")
        kind = rec.get("kind", "기획")
        set_job("기획수정", doc.name)
        lock = self._lock(doc.id)
        async with lock:
            thread = await self._doc_thread(interaction, rec)
            here = isinstance(interaction.channel, discord.Thread) and interaction.channel.id == thread.id
            await interaction.followup.send(
                f"✏️ `{doc.name}` 수정안을 만드는 중입니다 (1~3분)." + ("" if here else f" 결과 → {thread.mention}")
            )
            if not here:
                await thread.send(f"## ✏️ 수정 요청 — {interaction.user.mention}\n> " + clip(request, 1800).replace("\n", "\n> "))
            try:
                edit = await run_edit(self.settings, self.ai, doc, kind, request)
            except FactoryError as e:
                await thread.send(e.to_discord() + "\n> 문서는 바뀌지 않았습니다.")
                raise
            if not edit.diff.strip():
                await thread.send("수정할 부분을 찾지 못해 문서를 그대로 두었습니다.\n" + clip(edit.summary, 1500))
                return

            stamp = now_iso()[:16].replace(":", "")
            await send_long(
                thread,
                f"## 📝 수정안 — {doc.name} (`{edit.result.label}`)\n추가 {edit.added}줄 · 삭제 {edit.removed}줄\n\n"
                f"### 바뀐 내용\n{edit.summary}"
                + (f"\n\n### ❓ 확인 질문\n{edit.questions}" if edit.questions and edit.questions.strip("- ") != "없음" else ""),
            )
            await thread.send(
                "📎 비교(diff)와 수정본 전체",
                files=[
                    as_file(edit.diff, _filename("비교", doc.name, stamp).replace(".md", ".diff")),
                    _md_file(edit.new_text, _filename("수정본", doc.name, stamp)),
                ],
            )
            view = ConfirmView(interaction.user.id, ok_label="반영", ok_note="Drive 에 새 버전으로 저장합니다.", timeout=900)
            msg = await thread.send(
                f"{interaction.user.mention} 이대로 Drive 기획서에 반영할까요? (15분 안에 선택)", view=view
            )
            if await view.wait() or not view.value:
                if view.value is None:
                    await msg.edit(content=msg.content + "\n\n시간이 지나 취소했습니다. 문서는 바뀌지 않았습니다.", view=None)
                return

            fresh = await self.drive.get_doc(doc.id)
            if fresh.sha256 != doc.sha256:
                raise InputError("수정안을 만드는 동안 Drive 문서가 바뀌었습니다.", "`/기획수정` 을 다시 실행하세요.")
            saved = await self.drive.update_doc(doc.id, edit.new_text)
            record = await self.store.add_edit(
                doc.id,
                {
                    "by": str(interaction.user), "by_id": interaction.user.id, "request": request,
                    "model": edit.result.label, "from_version": doc.version, "drive_version": saved.version,
                    "sha256": saved.sha256, "added": edit.added, "removed": edit.removed,
                },
            )
            await thread.send(
                f"☁️ 반영 완료 — 수정 #{record['edit_no']} · Drive 버전 `{saved.version}`"
                + (f"\n<{saved.link}>" if saved.link.startswith("http") else "")
                + ("" if rereview else "\n다시 검토하려면 `/기획검토` 또는 `/기획수정 ... 재검토:True`")
            )
            if rereview:
                await self._review_header(
                    thread, interaction, kind, saved.name,
                    f"수정 #{record['edit_no']} 반영본 · Drive 버전 `{saved.version}` · **변경분 검토**",
                )
                try:
                    outcome = await run_review(
                        self.settings, self.ai, saved, kind, research=False, progress=_sender(thread),
                        delta=unified_diff(doc.content, saved.content),
                    )
                except FactoryError as e:
                    await thread.send("수정은 반영됐지만 재검토에 실패했습니다.\n" + e.to_discord())
                    return
                folders = await self._folders(rec.get("game"))
                await self._finish_review(interaction, thread, saved, outcome, folders.get("review", ""))

    async def _baseline_only(
        self, interaction: discord.Interaction, doc: DriveDoc, kind: str, rec: dict[str, Any], doc_thread: discord.Thread, no: int
    ) -> None:
        """작업 분해 없이 기준 버전만 고정 (컨셉 등). 확정본 사본을 Drive 03_제작기준 에 남긴다."""
        link = ""
        try:
            folder = (await self._folders(rec.get("game"))).get("baseline", "")
            link = (await self.drive.save_text(folder, _filename("확정본", doc.name, f"v{no}"), doc.content)).link
            await self.store.update_baseline(doc.id, no, snapshot_link=link, status=f"{kind} 기준 v{no} 확정")
        except FactoryError as e:
            await doc_thread.send("확정은 기록했지만 Drive 에 확정본 사본을 저장하지 못했습니다.\n" + e.to_discord())
        msg = (
            f"## 🔒 {kind} 기준 v{no} 확정 — {doc.name}\n승인 {interaction.user.mention} · Drive 버전 `{doc.version}` · 해시 `{doc.short_hash}`"
            + (f"\n📁 확정본: {link}" if link.startswith("http") else "")
            + "\n작업 목록은 만들지 않았습니다 (0원). 다음 단계: 메커닉 / 레벨 / 콘텐츠 기획서 작성 → `/기획확정` 하면 개발·아트 작업이 생성됩니다."
        )
        await doc_thread.send(msg)
        await interaction.followup.send(msg if interaction.channel and interaction.channel.id == doc_thread.id else f"v{no} 확정 완료 → {doc_thread.mention}")

    # ───────────── 개발 파이프라인 (/개발시작 · /개발수정 · /개발컨펌) ─────────────
    async def cmd_dev(self, interaction: discord.Interaction, task_id: str, mode: str, text: str, force: bool) -> None:
        self._guard(interaction, needs_permission=True)
        t, cfg = self._dev_validate(task_id, mode, text, force)
        await interaction.response.defer(thinking=True)
        thread = await self._task_thread(interaction, t)
        label, queued = await self._dev_enqueue(t, thread, mode, text, force, cfg, interaction.user.mention)
        await interaction.followup.send(
            f"🏭 {t['id']} {label} → {thread.mention}" + (f"\n⏳ 앞에 {queued}개 작업이 있어 대기열에 넣었습니다. 순서대로 자동 진행합니다." if queued else "")
        )

    async def _dev_enqueue(
        self, t: dict[str, Any], thread: discord.Thread, mode: str, text: str, force: bool, cfg: devpipe.DevConfig, who: str
    ) -> tuple[str, int]:
        label = {"start": "개발 시작", "fix": "수정 요청", "confirm": "컨펌 → 검증"}[mode]
        queued = sum(1 for j in self._bg if j.get_name().startswith("dev:"))
        if queued:
            await thread.send(f"⏳ 대기열 {queued + 1}번째 — 앞 작업이 끝나면 자동으로 시작합니다.")
        await thread.send(f"**{label}** — {who}" + (f"\n> {clip(text, 1500)}" if text else ""))
        job = asyncio.create_task(
            self._dev_job(thread, t["id"], mode, text, force, cfg, auto=who.startswith("🤖")), name=f"dev:{t['id']}"
        )
        self._bg.add(job)
        job.add_done_callback(self._bg.discard)
        return label, queued

    async def _inbox_loop(self) -> None:
        """data/inbox/*.json 요청을 처리한다 (Claude Code 등 콘솔에서 `python -m factory_bot dev <작업> <모드>` 로 넣음)."""
        await self.wait_until_ready()
        inbox = self.settings.data_dir / "inbox"
        inbox.mkdir(parents=True, exist_ok=True)
        while not self.is_closed():
            for f in sorted(inbox.glob("*.json")):
                try:
                    req = json.loads(f.read_text(encoding="utf-8"))
                    f.unlink()
                    if req.get("cmd") == "status":
                        await self._inbox_status(req)
                        continue
                    if req.get("cmd") == "autopilot":
                        await self._autopilot_toggle(bool(req.get("on")), req.get("by", "콘솔"))
                        continue
                    if req.get("cmd") == "restart":
                        self._restart_pending = True
                        log.info("재시작 예약: 진행 중인 작업이 끝나면 종료")
                        continue
                    if req.get("cmd") == "gitcare":
                        self._spawn(self._gitcare_once(req.get("by", "콘솔"), always_report=True), "gitcare-now")
                        continue
                    if req.get("cmd") == "schedule":
                        self._spawn(self._schedule_job(req.get("by", "콘솔"), req.get("game")), "sched")
                        continue
                    if req.get("cmd") == "work":
                        self._spawn(self._work_job(req["text"], req.get("due", ""), req.get("by", "콘솔"), req.get("game")), "sched")
                        continue
                    if req.get("cmd") == "build_report":
                        self._spawn(self._build_report_job(int(req["number"]), req.get("game")), "build-report")
                        continue
                    if req.get("cmd") == "qa":
                        if not any(j.get_name() == "qa" for j in self._bg):
                            self._spawn(self._qa_job(req.get("branch") or "main", req.get("by", "콘솔"), req.get("game")), "qa")
                        continue
                    if req.get("cmd") == "build":
                        self._spawn(self._build_job(req.get("branch", ""), req.get("flavor", "dev"), req.get("format", "apk"),
                                                    req.get("by", "콘솔"), req.get("game")), "build")
                        continue
                    if req.get("cmd") == "art":
                        self._check_art(req.get("game"))
                        self._spawn(self._art_job(req["set"], None, req.get("by", "콘솔"), "", req.get("game")), "dev:ART")
                        continue
                    t, cfg = self._dev_validate(str(req["task"]).upper(), req.get("mode", "start"), req.get("text", ""), bool(req.get("force")))
                    thread = await self._task_thread(None, t)  # type: ignore[arg-type]
                    await self._dev_enqueue(t, thread, req.get("mode", "start"), req.get("text", ""), bool(req.get("force")), cfg,
                                            f"{req.get('by', '콘솔')} (콘솔 요청)")
                    log.info("inbox 처리: %s", req)
                except FactoryError as e:
                    log.warning("inbox 요청 거절 %s: %s", f.name, e.message)
                    (self.settings.data_dir / "inbox_rejected.log").open("a", encoding="utf-8").write(f"{now_iso()} {f.name}: {e.message}\n")
                except Exception:  # noqa: BLE001
                    log.exception("inbox 처리 오류 %s", f.name)
            await asyncio.sleep(5)

    async def _autopilot_toggle(self, on: bool, by: str) -> str:
        self._set_autopilot(on)
        ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
        if not on:
            msg = f"⏸️ **자동 진행 꺼짐** ({by}) — 지금 진행 중인 단계까지만 하고 멈춥니다. 다시 켜려면 `/자동진행 켜기`"
            await ch.send(msg)
            return msg
        started = await self._auto_start_ready()
        msg = (f"▶️ **자동 진행 켜짐** ({by}) — 개발 → 검증 → main 반영 → 다음 작업을 멈출 때까지 계속합니다.\n"
               f"대기열에 넣은 작업: {', '.join(started) or '없음 (진행 중인 작업이 끝나면 이어서)'}\n"
               "같은 작업에서 4번 넘게 막히면 그 작업만 멈추고 보고합니다. 멈추려면 `/자동진행 끄기`")
        await ch.send(msg)
        return msg

    async def _inbox_status(self, req: dict[str, Any]) -> None:
        """콘솔 요청으로 작업 상태를 여러 개 바꾸고, 제작 스레드에 한 번에 알린다."""
        status, note = req["status"], req.get("note", "")
        if status not in TASK_STATUSES:
            raise InputError(f"알 수 없는 상태: {status}")
        done, threads = [], {}
        for tid in req["tasks"]:
            t = self.store.task(tid)
            if not t:
                continue
            await self.store.update_task_status(t["id"], status, by=req.get("by", "콘솔"), note=note)
            done.append(f"{t['id']} {t['title']}")
            base = ((self.store.doc(t["doc_id"]) or {}).get("baselines") or [{}])[t["baseline_no"] - 1]
            if base.get("thread_id"):
                threads.setdefault(base["thread_id"], []).append(done[-1])
        for th_id, items in threads.items():
            th = await self._existing_thread(th_id)
            if th:
                await send_long(th, f"🔄 작업 상태 → **{status}** ({req.get('by', '콘솔')})" + (f" — {note}" if note else "")
                                + "\n" + "\n".join(f"- {x}" for x in items))
        log.info("inbox 상태 변경: %s → %s", done, status)

    def _dev_validate(self, task_id: str, mode: str, text: str, force: bool) -> tuple[dict[str, Any], devpipe.DevConfig]:
        t = self.store.task(task_id)
        if not t:
            raise InputError(f"`{task_id}` 작업을 찾지 못했습니다.", "작업 ID 를 확인하세요 (예: T-001). `/상태` 로 목록을 볼 수 있습니다.")
        if t["track"] != "개발":
            raise InputError(f"{t['id']} 는 아트 작업입니다.", "아트 작업은 직접(Unity MCP) 진행하고 `/작업변경` 으로 상태를 바꾸세요.")
        cfg = self._dev_cfg(self._task_game(t))
        dev = t.get("dev") or {}
        if mode == "start":
            if dev.get("state") in ("검토 대기", "개발 중", "검증 중"):
                raise InputError(f"{t['id']} 는 이미 진행 중입니다 (상태: {dev['state']}).", "고칠 점은 `/개발수정`, 반영은 `/개발컨펌` 을 쓰세요.")
            if t["status"] == "완료":
                raise InputError(f"{t['id']} 는 이미 완료된 작업입니다.")
            waiting = [d for d in t.get("depends_on", []) if (self.store.task(d) or {}).get("status") != "완료"]
            if waiting and not force:
                raise InputError(
                    f"선행 작업이 아직 끝나지 않았습니다: {', '.join(waiting)}",
                    "선행 작업을 먼저 하거나, 알고 진행하려면 `강제:True` 를 붙이세요.",
                )
        elif mode == "fix":
            if not dev.get("worktree"):
                raise InputError(f"{t['id']} 는 아직 개발을 시작하지 않았습니다.", f"`/개발시작 작업:{t['id']}` 를 먼저 실행하세요.")
            if not text:
                raise InputError("고칠 내용을 `요청` 에 적어 주세요.")
        elif mode == "confirm":
            if dev.get("state") != "검토 대기":
                raise InputError(f"{t['id']} 는 컨펌할 결과가 없습니다 (상태: {dev.get('state', '시작 전')}).")
        if any(j.get_name() == f"dev:{t['id']}" for j in self._bg):
            raise BusyError(f"{t['id']} 는 이미 처리 중이거나 대기열에 있습니다.")
        return t, cfg

    async def _task_thread(self, interaction: discord.Interaction, t: dict[str, Any]) -> discord.Thread:
        th = await self._existing_thread((t.get("dev") or {}).get("thread_id"))
        if th is None:
            th = await self._create_thread(interaction, f"[{t['id']}] {t['title']}", self.settings.task_channel_id)
            await self.store.update_task_dev(t["id"], thread_id=th.id)
            await send_long(th, format_task(t))
        return th

    def _spec_path(self, t: dict[str, Any]) -> Path:
        d = self.store.doc(t["doc_id"]) or {}
        return self.settings.data_dir / d["baselines"][t["baseline_no"] - 1]["snapshot"]

    def _dev_prompt(self, cfg: devpipe.DevConfig, t: dict[str, Any], extra: str) -> str:
        dev_ai = self._ai_for(cfg.game)["dev"]
        done = [x for x in self.store.tasks_for(t["doc_id"]) if x["status"] == "완료"]
        tpl = (CONFIG_DIR / "prompts" / "dev_agent.md").read_text(encoding="utf-8")
        values = {
            "unity_version": str(dev_ai.get("unity_version", "")),
            "branch": cfg.branch(t["id"]), "spec_path": str(self._spec_path(t)), "code_root": cfg.code_root,
            "game_intro": dev_ai["intro"], "tests_dir": dev_ai["tests_dir"] or cfg.code_root + "/Tests/Editor",
            "done_tasks": "\n".join(f"- {x['id']} {x['title']}" for x in done) or "- 없음 (첫 작업)",
            "task": format_task(t), "extra": extra,
            "knowhow_path": str(CONFIG_DIR / "knowledge" / "merge_game_knowhow.md"),
        }
        rules = (CONFIG_DIR / dev_ai["rules"]).read_text(encoding="utf-8").strip()
        tpl = tpl.replace("{game_rules}", rules)   # 규칙 안의 {code_root} 등도 아래에서 채운다
        for k, v in values.items():
            tpl = tpl.replace("{" + k + "}", v)
        return tpl

    async def _dev_job(
        self, thread: discord.Thread, task_id: str, mode: str, text: str, force: bool, cfg: devpipe.DevConfig, auto: bool = False
    ) -> None:
        async with self._dev_lock:
            if self._restart_pending:
                return  # 재시작 대기 중: 대기열 작업은 재시작 후 자동 진행이 다시 넣는다
            if auto and not self._autopilot():
                await thread.send(f"⏸️ 자동 진행이 꺼져 있어 {task_id} {mode} 를 건너뜁니다.")
                return
            if not auto:  # 사람이 직접 다시 넣은 작업: 자동 진행 시도 횟수를 처음부터 다시 센다
                await self.store.update_task_dev(task_id, auto_attempts=0, auto_stopped=False)
            try:
                if mode == "confirm":
                    await self._dev_verify(thread, task_id, force, cfg)
                else:
                    extra = f"\n## 추가 메모\n{text}" if (mode == "start" and text) else ""
                    if mode == "fix":
                        extra = f"\n## 수정 요청 (이미 이 브랜치에 구현된 결과를 고친다)\n{text}"
                    await self._dev_build(thread, task_id, extra, cfg, mode)
            except Exception as e:  # noqa: BLE001
                await self.store.update_task_dev(task_id, state="오류")
                if isinstance(e, FactoryError):
                    await thread.send(e.to_discord())
                else:
                    log.exception("개발 작업 오류")
                    await thread.send(f"**[알 수 없는 오류]** `{type(e).__name__}: {clip(str(e), 300)}` — data/bot.log 를 확인하세요.")
                if self._autopilot():
                    await self.store.update_task_dev(task_id, auto_stopped=True)
                    await thread.send("🛑 자동 진행: 이 작업은 오류로 멈추고 다른 작업을 계속합니다.")
                    await self._auto_start_ready()

    async def _dev_build(self, thread: discord.Thread, task_id: str, extra: str, cfg: devpipe.DevConfig, mode: str) -> None:
        t = self.store.task(task_id)
        wt = await devpipe.ensure_worktree(cfg, task_id)
        await self.store.update_task_dev(task_id, branch=cfg.branch(task_id), worktree=str(wt), state="개발 중")
        if t["status"] != "진행":
            await self.store.update_task_status(task_id, "진행", by="bot", note=f"/개발{'시작' if mode == 'start' else '수정'}")
        await thread.send(f"🛠️ DEV 에이전트 작업 중… (보통 5~30분, Claude 요금제 사용 · API 크레딧 0원)\n브랜치 `{cfg.branch(task_id)}`")
        res = await devpipe.run_agent_waiting(
            cfg, wt, self._dev_prompt(cfg, t, extra), _sender(thread), add_dirs=[self._spec_path(t).parent, CONFIG_DIR / "knowledge"]
        )
        await self.store.update_task_dev(task_id, add_run={"mode": mode, "ok": res.ok, "turns": res.turns, "session": res.session_id})
        if not res.ok:
            await self.store.update_task_dev(task_id, state="개발 실패")
            await send_long(thread, "❌ DEV 에이전트가 작업을 끝내지 못했습니다.\n" + clip(res.text, 3500))
            if self._autopilot():
                await self._auto(task_id, "fix", "이전 시도가 끝까지 완료되지 않았다. git diff 로 지금 상태를 보고 작업을 완성하라.\n" + clip(res.text, 1500))
                return
            await thread.send(f"다시 하려면 `/개발수정 작업:{task_id} 요청:<무엇을 하라>`")
            return
        msg = f"[{task_id}] {t['title']}" if mode == "start" else f"[{task_id}] 수정: {clip(extra.split(chr(10))[-1], 60)}"
        sha = await devpipe.commit_and_push(cfg, wt, task_id, msg)
        if sha is None:
            await self.store.update_task_dev(task_id, state="개발 실패")
            await send_long(thread, "⚠️ 에이전트가 파일을 바꾸지 않았습니다.\n" + clip(res.text, 3000))
            if self._autopilot():
                if (t.get("dev") or {}).get("last_commit"):  # 이미 커밋이 있는 수정 요청이면 그대로 다시 검증
                    await self.store.update_task_dev(task_id, state="검토 대기")
                    await self._auto(task_id, "confirm")
                else:
                    await self._auto(task_id, "fix", "이전 시도에서 파일이 하나도 바뀌지 않았다. 작업 내용을 실제로 구현하라.")
            return
        stat = await devpipe.changed_stat(wt)
        await self.store.update_task_dev(task_id, state="검토 대기", last_commit=sha)
        await self.store.update_task_status(task_id, "검토", by="bot", note=f"커밋 {sha}")
        await send_long(thread, f"## ✅ Git DEV: 브랜치에 올림 — 커밋 `{sha}`\n🔗 {cfg.branch_url(task_id)}\n```\n{clip(stat, 1500)}\n```")
        await send_long(thread, res.text)
        if self._autopilot():
            await thread.send("🤖 자동 진행: 바로 검증(컨펌)으로 넘어갑니다. 멈추려면 `/자동진행 끄기`")
            await self._auto(task_id, "confirm")
            return
        await thread.send(
            f"👉 확인 후 **`/개발컨펌 작업:{task_id}`** → 검증(Unity 컴파일·테스트·완료 기준) 통과 시 main 반영\n"
            f"고칠 점은 **`/개발수정 작업:{task_id} 요청:...`**"
        )

    # ───────────── 자동 진행 ─────────────
    AUTO_MAX_ATTEMPTS = 4

    def _autopilot(self) -> bool:
        p = self.settings.data_dir / "autopilot.json"
        try:
            return bool(json.loads(p.read_text(encoding="utf-8")).get("on"))
        except (OSError, ValueError):
            return False

    def _set_autopilot(self, on: bool) -> None:
        (self.settings.data_dir / "autopilot.json").write_text(json.dumps({"on": on, "at": now_iso()}), encoding="utf-8")

    def _ready_tasks(self) -> list[dict[str, Any]]:
        queued = {j.get_name()[4:] for j in self._bg if j.get_name().startswith("dev:")}
        out = []
        for t in sorted(self.state_tasks(), key=lambda x: (self._milestone_of(x), int(x["id"][2:]))):
            if t["track"] != "개발" or t["status"] != "대기" or t["id"] in queued:
                continue
            if (t.get("dev") or {}).get("auto_stopped") or not games.ready(self.settings.ai, self._task_game(t), "dev"):
                continue
            if all((self.store.task(d) or {}).get("status") == "완료" for d in t.get("depends_on", [])):
                out.append(t)
        return out

    def state_tasks(self) -> list[dict[str, Any]]:
        return list(self.store.state["tasks"].values())

    async def _auto(self, task_id: str, mode: str, text: str = "") -> None:
        """자동 진행: 같은 작업의 다음 단계를 대기열에 넣는다 (시도 횟수 제한)."""
        if not self._autopilot():
            return
        t = self.store.task(task_id)
        dev = t.get("dev") or {}
        attempts = int(dev.get("auto_attempts", 0)) + (1 if mode in ("confirm", "fix") else 0)
        thread = await self._task_thread(None, t)  # type: ignore[arg-type]
        if attempts > self.AUTO_MAX_ATTEMPTS:
            await self.store.update_task_dev(task_id, auto_stopped=True)
            await thread.send(f"🛑 자동 진행 중단 — {task_id} 가 {self.AUTO_MAX_ATTEMPTS}번 넘게 막혔습니다. 사람이 확인해 주세요. (다른 작업은 계속 진행)")
            await self._auto_start_ready()
            return
        await self.store.update_task_dev(task_id, auto_attempts=attempts)
        cfg = self._dev_cfg(self._task_game(t))
        await self._dev_enqueue(t, thread, mode, text, False, cfg, "🤖 자동 진행")

    async def _auto_start_ready(self) -> list[str]:
        if not self._autopilot():
            return []
        # 한 작업씩 끝까지(개발 → 검증 → main 반영) — 다음 작업은 최신 main 에서 출발해 충돌을 줄인다.
        me = asyncio.current_task()
        pending = [j for j in self._bg if j.get_name().startswith("dev:") and j is not me and not j.done()]
        in_flight = [t for t in self.state_tasks() if t["track"] == "개발" and (t.get("dev") or {}).get("state") in ("검토 대기", "개발 중", "검증 중")
                     and not (t.get("dev") or {}).get("auto_stopped")]
        if pending or in_flight:
            return []
        ready = self._ready_tasks()[:1]
        for t in ready:
            cfg = self._dev_cfg(self._task_game(t))
            thread = await self._task_thread(None, t)  # type: ignore[arg-type]
            await self._dev_enqueue(t, thread, "start", "", False, cfg, "🤖 자동 진행")
        return [t["id"] for t in ready]

    async def _dev_verify(self, thread: discord.Thread, task_id: str, force: bool, cfg: devpipe.DevConfig) -> None:
        t = self.store.task(task_id)
        wt = Path(t["dev"]["worktree"])
        await self.store.update_task_dev(task_id, state="검증 중")
        await thread.send("🔍 검증 시작: ① 최신 main 합치기 ② Unity 컴파일·EditMode 테스트 ③ 완료 기준 점검 → 통과 시 main 반영\n(첫 검증은 Unity 에셋 불러오기로 10~20분 걸릴 수 있습니다)")
        ok, conflict = await devpipe.prepare_branch(cfg, wt)
        if not ok:
            await self.store.update_task_dev(task_id, state="검토 대기")
            files = await devpipe.start_conflicted_merge(wt)
            await thread.send(f"⚔️ ① 최신 main 과 충돌: {', '.join(f'`{f}`' for f in files)} → DEV 에이전트가 두 기능을 합칩니다…")
            res = await devpipe.run_agent_waiting(
                cfg, wt, devpipe.CONFLICT_PROMPT.replace("{game}", cfg.game).replace("{task}", format_task(t)).replace("{files}", ", ".join(files)),
                _sender(thread), add_dirs=[self._spec_path(t).parent, CONFIG_DIR / "knowledge"],
            )
            done, why = await devpipe.finish_conflicted_merge(wt, files) if res.ok else (False, clip(res.text, 800))
            if not done:
                await self.store.update_task_dev(task_id, state="검토 대기")
                await send_long(thread, f"❌ 충돌을 풀지 못했습니다 — main 에 반영하지 않았습니다.\n{why}")
                if self._autopilot():
                    await self._auto(task_id, "confirm")  # 시도 횟수 안에서 다시
                return
            await send_long(thread, "✅ ① 충돌 해결 후 최신 main 합침\n" + clip(res.text, 1200))
        else:
            await thread.send("✅ ① 최신 main 합치기")
        vr = await devpipe.unity_verify(cfg, wt)
        await thread.send("\n".join(vr.steps))
        if not vr.ok:
            await send_long(thread, f"```\n{clip(vr.detail, 3000)}\n```\n🔧 DEV 에이전트가 이 오류를 고칩니다 (자동 1회)…")
            await self._dev_build(thread, task_id, f"\n## 검증 실패 — 아래 오류를 고친다\n```\n{clip(vr.detail, 4000)}\n```", cfg, "fix")
            if not self._autopilot():
                await thread.send("고친 결과를 확인하고 다시 `/개발컨펌` 하세요.")
            return
        await devpipe.commit_and_push(cfg, wt, task_id, f"[{task_id}] Unity 생성 파일 추가 (.meta·씬·에셋)") if vr.meta_files else None
        await devpipe.git(wt, "push", "-u", "origin", f"HEAD:{cfg.branch(task_id)}", "--force-with-lease")

        if cfg.check_criteria:
            await thread.send("📋 ③ 완료 기준 점검 중… (Claude 요금제 사용)")
            tpl = (CONFIG_DIR / "prompts" / "criteria_check.md").read_text(encoding="utf-8")
            prompt = tpl.replace("{spec_path}", str(self._spec_path(t))).replace("{task}", format_task(t))
            chk = await devpipe.run_agent_waiting(cfg, wt, prompt, _sender(thread), add_dirs=[self._spec_path(t).parent, CONFIG_DIR / "knowledge"], readonly=True)
            await send_long(thread, chk.text)
            verdict = re.search(r"## 종합\s*\n-?\s*(통과|보완 필요)", chk.text)
            if (not chk.ok or (verdict and verdict.group(1) == "보완 필요")) and not force:
                await self.store.update_task_dev(task_id, state="검토 대기")
                if self._autopilot():
                    await thread.send("🤖 자동 진행: 완료 기준 점검 결과 **보완 필요** → DEV 에이전트에게 위 지적을 고치도록 맡깁니다.")
                    await self._auto(task_id, "fix", "완료 기준 점검에서 아래 지적을 받았다. ❌·⚠️ 항목을 모두 고친다.\n" + clip(chk.text, 3500))
                    return
                await thread.send(
                    f"⚠️ 완료 기준 점검 결과 **보완 필요** — main 에 반영하지 않았습니다.\n"
                    f"고치려면 `/개발수정 작업:{task_id} 요청:...` · 그래도 반영하려면 `/개발컨펌 작업:{task_id} 강제:True`"
                )
                return
        sha = await devpipe.merge_to_main(cfg, wt)
        await devpipe.remove_worktree(cfg, wt)  # 디스크 절약: 반영 끝난 작업 복사본 삭제
        await self.store.update_task_dev(task_id, state="완료", merged_commit=sha, worktree="")
        await self.store.update_task_status(task_id, "완료", by="bot", note=f"main 반영 {sha}")
        nxt = [x["id"] for x in self.store.tasks_for(t["doc_id"]) if task_id in x.get("depends_on", []) and x["status"] == "대기"]
        await thread.send(
            f"## 🎉 main 반영 완료 — `{sha}`\n{cfg.github_url}/commit/{sha}\n"
            "로컬 Unity 프로젝트에서 보려면 GitHub Desktop 에서 **Pull** 하세요."
            + (f"\n이제 시작할 수 있는 작업: {', '.join(nxt)}" if nxt else "")
        )
        await self._milestone_check(cfg.game)
        started = await self._auto_start_ready()
        if started:
            await thread.send(f"🤖 자동 진행: 다음 작업을 대기열에 넣었습니다 → {', '.join(started)}")
        elif self._autopilot() and not any(j.get_name().startswith("dev:") and j is not asyncio.current_task() for j in self._bg):
            left = [x["id"] for x in self.state_tasks() if x["track"] == "개발" and x["status"] != "완료"]
            await thread.send("🤖 자동 진행: 지금 시작할 수 있는 개발 작업이 없습니다." + (f" 남은 작업: {', '.join(left)}" if left else " 🎉 개발 작업을 모두 끝냈습니다."))

    # ───────────── 공통: 백그라운드 작업 / 재시작 / 복구 ─────────────
    def _spawn(self, coro, name: str) -> asyncio.Task:
        job = asyncio.create_task(coro, name=name)
        self._bg.add(job)
        job.add_done_callback(self._bg.discard)
        return job

    async def _restart_watch(self) -> None:
        while not self.is_closed():
            await asyncio.sleep(5)
            if self._restart_pending and not self._dev_lock.locked():
                ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
                await ch.send("🔁 봇을 업데이트하기 위해 재시작합니다 — 자동 진행은 재시작 뒤 이어서 합니다.")
                await self.close()

    async def _resume_autopilot(self) -> None:
        """재시작 뒤: 끊긴 개발 작업을 이어서 대기열에 다시 넣는다."""
        if self._resumed or not self._autopilot():
            return
        self._resumed = True
        resumed = []
        for t in sorted(self.state_tasks(), key=lambda x: (self._milestone_of(x), int(x["id"][2:]))):
            dev = t.get("dev") or {}
            if t["track"] != "개발" or t["status"] == "완료" or dev.get("auto_stopped") or not dev.get("worktree"):
                continue
            state = dev.get("state")
            if state in ("검토 대기", "검증 중"):
                await self._auto(t["id"], "confirm")
            elif state in ("개발 중", "개발 실패", "오류"):
                await self._auto(t["id"], "fix", "봇 재시작으로 이전 작업이 중간에 끊겼다. git status/diff 로 상태를 보고 작업을 완성하라.")
            else:
                continue
            resumed.append(t["id"])
        started = await self._auto_start_ready()
        if resumed or started:
            ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
            await ch.send(f"▶️ 재시작 후 자동 진행 재개 — 이어서: {', '.join(resumed) or '없음'} · 새로 시작: {', '.join(started) or '없음'}")

    async def _daily_loop(self) -> None:
        await self.wait_until_ready()
        await self._resume_autopilot()
        while not self.is_closed():
            try:
                now = datetime.now().astimezone()
                today = now.strftime("%Y-%m-%d")
                for view in map(self._view, games.names(self.settings.ai)):
                    s = view.schedule()
                    if s.get("milestones") and now.hour >= 9 and (s.get("reported") or {}).get("daily") != today:
                        s.setdefault("reported", {})["daily"] = today
                        await view.set_schedule(s)
                        ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
                        await send_long(ch, "☀️ **오늘의 일정 보고** (일정 관리 AI)\n" + schedule.report(view))
            except Exception:  # noqa: BLE001
                log.exception("일일 보고 오류")
            await asyncio.sleep(600)

    # ───────────── 🧹 Git 정리 (1시간마다) ─────────────
    async def _gitcare_once(self, who: str = "자동", always_report: bool = False) -> None:
        # 지울 수 있는 것은 '완료' 작업뿐 (대기·진행·검토·보류는 절대 건드리지 않음). 실행 중인 개발 작업도 제외.
        running = {j.get_name()[4:] for j in self._bg if j.get_name().startswith("dev:")}
        for game in games.names(self.settings.ai):
            if not games.ready(self.settings.ai, game, "dev"):
                continue  # 저장소가 아직 없는 게임
            done = {k for k, v in self._view(game).state["tasks"].items() if v.get("status") == "완료"} - running
            try:
                async with self._dev_lock:  # 작업 복사본·브랜치를 만지는 개발 작업과 겹치지 않게
                    r = await gitcare.run(self._dev_cfg(game), done)
            except FactoryError as e:
                log.warning("Git 정리 실패 %s: %s", game, e.message)   # 한 게임이 막혀도 나머지는 정리
                if always_report:
                    ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
                    await ch.send(f"`{game}` " + e.to_discord())
                continue
            log.info("Git 정리(%s, %s): 원격 %d 로컬 %d 복사본 %d main %s", game, who, len(r.deleted_remote), len(r.deleted_local),
                     len(r.removed_worktrees), r.main_synced or "-")
            if r.changed or always_report:
                ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
                await send_long(ch, f"`{game}`\n" + gitcare.report(r) + (f"\n(요청: {who})" if who != "자동" else ""))

    async def _gitcare_loop(self) -> None:
        await self.wait_until_ready()
        await asyncio.sleep(120)
        while not self.is_closed():
            try:
                await self._gitcare_once()
            except Exception:  # noqa: BLE001
                log.exception("Git 정리 오류")
            await asyncio.sleep(3600)

    async def _milestone_check(self, game: str) -> None:
        view = self._view(game)
        s = view.schedule()
        if not s.get("milestones"):
            return
        rep = s.setdefault("reported", {}).setdefault("ms", [])
        newly = [m for m in s["milestones"] if m["id"] not in rep and (lambda p: p[0] == p[1])(schedule.progress(view, m))]
        if not newly:
            return
        rep += [m["id"] for m in newly]
        await view.set_schedule(s)
        ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
        for m in newly:
            await ch.send(f"🏁 **마일스톤 {m['id']} {m['name']} 완료!** — {m['goal']}")
        await send_long(ch, schedule.report(view))

    def _confirmed(self, game: str | None) -> list[dict[str, Any]]:
        """이 게임의 확정 문서. 통합본(bundle:)이 있으면 그것 하나, 없으면 확정된 기획서 전부(최근 것부터)."""
        mine = [d for d in self.store.docs() if d.get("baselines") and self._game(d.get("game")) == self._game(game)]
        docs = [d for d in mine if d["doc_id"].startswith("bundle:")][:1] or mine
        if not docs:
            raise InputError(f"`{self._game(game)}` 의 확정된 제작 기준이 없습니다.", "기획서를 `/기획확정` 한 뒤에 쓰세요.")
        return docs

    def _bundle(self, game: str | None = None) -> tuple[dict[str, Any], int]:
        d = self._confirmed(game)[0]
        return d, len(d["baselines"])

    def _bundle_spec(self, game: str | None = None) -> Path:
        docs = self._confirmed(game)
        paths = [self.settings.data_dir / d["baselines"][-1]["snapshot"] for d in docs]
        if len(docs) == 1:
            return paths[0]
        out = self.settings.data_dir / "snapshots" / f"{self._game(game)}_통합" / "latest.md"
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text("\n\n".join(f"<!-- {d['name']} -->\n{p.read_text(encoding='utf-8')}" for d, p in zip(docs, paths)), encoding="utf-8")
        return out

    # ───────────── 📅 일정 관리 AI ─────────────
    async def _schedule_job(self, who: str, game: str | None = None) -> None:
        ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
        await ch.send(f"📅 일정 관리 AI가 마일스톤과 일정을 짜는 중… ({who} · Claude 요금제 사용, 1~3분)")
        try:
            cfg, view = self._dev_cfg(game), self._view(game)
            await schedule.generate(view, cfg, self._bundle_spec(game), _sender(ch))
            await send_long(ch, schedule.report(view))
            await ch.send("자동 진행은 이제 이 일정의 앞 마일스톤 작업부터 고릅니다. 새 일감은 `/일정추가 내용:... 마감:12/5`")
        except FactoryError as e:
            await ch.send(e.to_discord())
        except Exception as e:  # noqa: BLE001
            log.exception("일정 생성 오류")
            await ch.send(f"**[일정 생성 오류]** `{type(e).__name__}: {clip(str(e), 300)}`")

    async def _work_job(self, request: str, due_text: str, who: str, game: str | None = None) -> None:
        ch = await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]
        due = schedule.parse_due(due_text)
        await ch.send(f"📥 **새 일감** ({who}) — 마감 {due.replace('T', ' ') or '미지정'}\n> {clip(request, 1500)}\n📅 일정 관리 AI가 작업으로 나누는 중… (Claude 요금제)")
        try:
            cfg, view = self._dev_cfg(game), self._view(game)
            plan = await schedule.plan_work(view, cfg, self._bundle_spec(game), request, due, _sender(ch))
            tasks = [t for t in plan.get("tasks", []) if isinstance(t, dict) and t.get("title")]
            if not tasks:
                await ch.send("작업으로 나눌 내용이 없었습니다.\n" + "\n".join(f"- {q}" for q in plan.get("open_questions", [])))
                return
            for i, t in enumerate(tasks, 1):
                t.setdefault("key", f"N{i}")
                for f in ("inputs", "deliverables", "done_criteria", "depends_on"):
                    if not isinstance(t.get(f), list):
                        t[f] = [t[f]] if t.get(f) else []
            d, no = self._bundle(game)
            created = await self.store.add_extra_tasks(d["doc_id"], no, tasks, source=f"/일정추가 {now_iso()[:16]}")
            mid = await schedule.attach_to_schedule(view, created, plan, due)
            await send_long(ch, f"## ✅ 일감 {len(created)}개 추가 → 마일스톤 {mid}\n" + "\n\n".join(format_task(t) for t in created))
            if plan.get("open_questions"):
                await send_long(ch, "## ❓ 확인이 필요한 점\n" + "\n".join(f"- {q}" for q in plan["open_questions"]))
            started = await self._auto_start_ready()
            if started:
                await ch.send(f"🤖 자동 진행: 대기열에 넣음 → {', '.join(started)}")
            elif not self._autopilot():
                await ch.send("자동 진행이 꺼져 있습니다. `/자동진행 켜기` 또는 `/개발시작` 으로 진행하세요.")
        except FactoryError as e:
            await ch.send(e.to_discord())
        except Exception as e:  # noqa: BLE001
            log.exception("일감 추가 오류")
            await ch.send(f"**[일감 추가 오류]** `{type(e).__name__}: {clip(str(e), 300)}`")

    # ───────────── 🏗️ 빌드 (Jenkins) ─────────────
    async def _build_channel(self) -> discord.abc.Messageable:
        for g in self.guilds:
            ch = discord.utils.get(g.text_channels, name="빌드")
            if ch:
                return ch
        return await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]

    async def _build_publish(self, ch: discord.abc.Messageable, cfg: build.BuildConfig, r: build.BuildResult) -> None:
        """빌드 결과 보고 — 성공이면 APK 를 Google Drive <게임>/빌드/AOS 에 올리고 링크를 함께 보낸다."""
        link, note = "", ""
        if r.ok and cfg.drive_folder:
            try:
                path = await build.local_artifact(cfg, r)
                if path:
                    await ch.send(f"📤 `{path.name}` ({path.stat().st_size / 1048576:.0f}MB) → Google Drive `{cfg.drive_game}/{cfg.drive_folder}` 에 올리는 중...")
                    folders = await self.drive.game_folders(cfg.drive_game)
                    saved = await self.drive.upload_path(folders["root"], cfg.drive_folder,  # type: ignore[attr-defined]
                                                         str(path), "application/vnd.android.package-archive")
                    link = saved.link
            except Exception as e:  # noqa: BLE001
                log.exception("빌드 Drive 업로드 오류")
                note = f"⚠️ Drive 업로드 실패: `{type(e).__name__}: {clip(str(e), 200)}` (Jenkins·내 PC 에는 있음)"
        await send_long(ch, build.report(cfg, r, link, note))

    async def _build_report_job(self, number: int, game: str | None = None) -> None:
        """콘솔에서 시작한 Jenkins 빌드의 결과를 기다렸다가 Drive 업로드 + Discord 보고."""
        ch = await self._build_channel()
        try:
            cfg = build.load_config(self._ai_for(game, "build"), BOT_ROOT, self.settings.data_dir)
            await self._build_publish(ch, cfg, await build.fetch_result(cfg, number))
        except Exception as e:  # noqa: BLE001
            log.exception("빌드 보고 오류")
            await ch.send(f"❌ **빌드 보고 오류** (Jenkins #{number}) `{type(e).__name__}: {clip(str(e), 300)}`")

    async def _build_job(self, branch: str, flavor: str, fmt: str, who: str, game: str | None = None) -> None:
        ch = await self._build_channel()
        try:
            cfg = build.load_config(self._ai_for(game, "build"), BOT_ROOT, self.settings.data_dir)
            br = branch or cfg.git_branch
            if not await build.is_up(cfg):
                await ch.send("🏗️ Jenkins 가 꺼져 있어 켜는 중입니다 (1~2분)...")
            await build.ensure_running(cfg)
            await build.setup_job(cfg)  # Jenkinsfile·기본값 최신으로

            async def started(r: build.BuildResult) -> None:
                await ch.send(f"🏗️ **AOS 빌드 시작** ({who}) — `{cfg.git_url}` 브랜치 `{br}` · "
                              f"{'개발·QA' if flavor == 'dev' else '출시'} {fmt.upper()} · [Jenkins #{r.number}]({r.url}console)\n"
                              "처음 한 번은 Unity 가 에셋을 전부 가져오느라 오래 걸립니다 (30분 이상).")

            r = await build.run_build(cfg, branch=br, flavor=flavor, fmt=fmt, by=who, on_started=started)
            await self._build_publish(ch, cfg, r)
            # 빌드 성공 → 같은 브랜치 자동 점검 (AI 없음). config/ai.yaml qa.after_build 로 끈다.
            try:
                if r.ok and qa.load_config(self._ai_for(game, "qa"), BOT_ROOT).after_build and not any(j.get_name() == "qa" for j in self._bg):
                    self._spawn(self._qa_job(br, f"빌드 #{r.number} 뒤 자동", game), "qa")
            except NotConfiguredError:
                pass
        except FactoryError as e:
            await ch.send(f"❌ **빌드 요청 실패** ({who})\n{e.to_discord()}")
        except Exception as e:  # noqa: BLE001
            log.exception("빌드 오류")
            await ch.send(f"❌ **빌드 오류** `{type(e).__name__}: {clip(str(e), 300)}`")

    # ───────────── 🔍 자동 점검 (AI 없음) ─────────────
    async def _qa_channel(self, name: str) -> discord.abc.Messageable:
        for g in self.guilds:
            ch = discord.utils.get(g.text_channels, name=name)
            if ch:
                return ch
        return await self._build_channel()

    async def _qa_job(self, branch: str, who: str, game: str | None = None) -> None:
        try:
            cfg = qa.load_config(self._ai_for(game, "qa"), BOT_ROOT)
        except FactoryError as e:
            ch = await self._build_channel()
            await ch.send("❌ **자동 점검 설정 오류**" + chr(10) + e.to_discord())
            return
        ch = await self._qa_channel(cfg.channel_name)
        await ch.send(f"🔍 **{self._game(game)} 자동 점검 시작** ({who}) — `{branch}` 최신 커밋: 테스트 전체 → 전체 플레이 (처음 한 번은 Unity 가 에셋을 가져오느라 오래 걸림)")

        async def progress(msg: str) -> None:
            await ch.send(msg)

        try:
            r = await qa.run_all(cfg, branch, progress)
            await send_long(ch, qa.report(r))
            files = []
            if r.result_md and r.result_md.exists():
                files.append(discord.File(str(r.result_md), filename="fullplay_result.md"))
            sheets = await asyncio.to_thread(qa.contact_sheets, r.captures, cfg.logs_dir)
            files += [discord.File(str(p), filename=p.name) for p in sheets[:9]]
            if files:
                await ch.send(files=files)
        except Exception as e:  # noqa: BLE001
            log.exception("자동 점검 오류")
            await ch.send(f"❌ **자동 점검 오류** `{type(e).__name__}: {clip(str(e), 300)}`")

    # ───────────── 🎨 아트 피드백 정리 (OpenAI) ─────────────
    async def _art_feedback_job(self, user: discord.abc.User, recent: int | None, n_images: int | None, game: str | None = None) -> None:
        c = art_feedback.cfg_of(self._ai_for(game))
        ch = None
        for g in self.guilds:
            ch = discord.utils.get(g.text_channels, name=c["channel_name"])
            if ch:
                break
        if ch is None:
            fallback = await self._art_channel()
            await fallback.send(f"❌ `#{c['channel_name']}` 채널을 찾지 못했습니다 (봇에게 보기 권한이 있는지 확인).")
            return
        set_job("/아트피드백")
        try:
            since = art_feedback.last_seen(self.settings.data_dir, user.id)
            limit = int(c["max_messages"])
            hist = ch.history(limit=limit, after=discord.Object(id=since), oldest_first=True) if since and not recent                 else ch.history(limit=min(int(recent or c["first_run_messages"]), limit))
            msgs: list[art_feedback.FeedbackMessage] = []
            raw = [m async for m in hist]
            raw.sort(key=lambda m: m.id)
            for m in raw:
                if m.author.id != user.id:
                    continue
                imgs = []
                for a in m.attachments:
                    if a.filename.lower().endswith(art_feedback.IMAGE_EXT) and (a.size or 0) < 20_000_000:
                        imgs.append((a.filename, await a.read()))
                msgs.append(art_feedback.FeedbackMessage(m.id, m.author.display_name, m.content.strip(),
                                                         m.created_at.astimezone().strftime("%m-%d %H:%M"), imgs))
            if not msgs:
                await ch.send(f"{user.mention} 정리할 새 피드백이 없습니다 (지난 정리 이후 올린 글·이미지가 없음).")
                return
            if all(not m.text and not m.images for m in msgs):
                raise NotConfiguredError("메시지 내용·첨부를 읽을 수 없습니다.",
                                         "Discord 개발자 포털 → Bot → **Message Content Intent** 를 켜고 `.env` 에 `DISCORD_MESSAGE_CONTENT=true` 를 넣은 뒤 봇을 다시 켜세요.")
            n_img = sum(len(m.images) for m in msgs)
            thread = await ch.create_thread(name=f"아트 피드백 정리 {datetime.now().strftime('%m-%d %H:%M')}",
                                            type=discord.ChannelType.public_thread)
            await thread.send(f"🎨 {user.mention} 피드백 {len(msgs)}개 (이미지 {n_img}장) 수집 → 레퍼런스 조사 중… (OpenAI 웹검색)")
            rows_before = len(usage.load(self.settings.data_dir))
            openai_cfg = self.settings.ai.get("providers", {}).get("openai", {})
            plan, originals, sources = await art_feedback.analyze(self.settings.openai_api_key, openai_cfg, c, self.settings.data_dir, msgs)
            images: list[tuple[str, bytes]] = []
            want = int(c["max_images_out"] if n_images is None else max(0, min(n_images, 6)))
            if want:
                await thread.send(f"🖌️ 개선 방향 {len(plan.get('items', []))}개 정리 완료 → 개선 이미지 {min(want, len(plan.get('items', [])))}장 생성 중…")
                images = await art_feedback.make_images(self.settings.openai_api_key, {**c, "max_images_out": want},
                                                        self.settings.data_dir, plan, originals)
            usd = sum(r.get("usd", 0) for r in usage.load(self.settings.data_dir)[rows_before:])
            await send_long(thread, art_feedback.report(plan, sources, usd, float(self.settings.ai.get("usd_krw", 1400))))
            for name, data in images:
                await thread.send(file=discord.File(io.BytesIO(data), filename=name))
            # Drive 05_자료/아트피드백 에도 보관
            try:
                folders = await self.drive.game_folders(self._game(game))
                stamp = datetime.now().strftime("%Y%m%d_%H%M")
                for name, data in images:
                    await self.drive.upload_file(folders["assets"], f"아트피드백_{stamp}_{name}", data, "image/png")
            except Exception:  # noqa: BLE001
                log.exception("아트 피드백 Drive 업로드 오류")
            art_feedback.set_last_seen(self.settings.data_dir, user.id, msgs[-1].id)
        except FactoryError as e:
            await ch.send(f"❌ **아트 피드백 정리 실패**\n{e.to_discord()}")
        except Exception as e:  # noqa: BLE001
            log.exception("아트 피드백 오류")
            await ch.send(f"❌ **아트 피드백 오류** `{type(e).__name__}: {clip(str(e), 300)}`")

    # ───────────── 🎨 아트 총괄 ─────────────
    # ───────────── /반영: 승인 대기 아트 브랜치 → main ─────────────
    async def _pending_art_branches(self, game: str | None = None) -> list[str]:
        cfg = self._dev_cfg(game)
        out = await devpipe.git(cfg.repo, "ls-remote", "--heads", "origin", "refs/heads/art/*", timeout=120)
        return sorted(line.split("refs/heads/", 1)[1] for line in out.splitlines() if "refs/heads/" in line)

    @staticmethod
    def _task_ids_in_branch(branch: str) -> list[str]:
        """art/T-078-080 → T-078·T-079·T-080, art/T-069-071 → T-069~T-071, art/T-068 → T-068."""
        ids: list[str] = []
        for a, b in re.findall(r"T-(\d{3})(?:-(\d{3}))?", branch):
            lo, hi = int(a), int(b) if b else int(a)
            ids += [f"T-{n:03d}" for n in range(lo, min(hi, lo + 20) + 1)]
        return ids

    async def _approve_merge_job(self, branch: str, user: discord.abc.User, channel: Any, game: str | None = None) -> None:
        ch = channel or await self._art_channel()
        cfg = self._dev_cfg(game)
        wt = cfg.worktree("MERGE-" + re.sub(r"[^A-Za-z0-9-]+", "-", branch))
        try:
            if branch not in await self._pending_art_branches(game):
                raise InputError(f"원격에 `{branch}` 브랜치가 없습니다.", "`/반영` 으로 승인 대기 목록을 확인하세요.")
            await devpipe.git(cfg.repo, "fetch", "origin", "main", branch, timeout=600)
            await devpipe.remove_worktree(cfg, wt)
            await devpipe.git(cfg.repo, "worktree", "add", "--no-checkout", "--detach", str(wt), f"origin/{branch}", timeout=900)
            await devpipe.git(wt, "sparse-checkout", "set", cfg.code_root, *devpipe.SPARSE_DIRS)
            await devpipe.git(wt, "checkout", "--detach", f"origin/{branch}", timeout=900)
            ok, conflict = await devpipe.prepare_branch(cfg, wt)
            if not ok:
                await send_long(ch, f"❌ `{branch}` 가 최신 main 과 충돌해 반영하지 않았습니다.\n```\n{clip(conflict, 1500)}\n```")
                return
            sha = await devpipe.merge_to_main(cfg, wt)
            await devpipe.git(cfg.repo, "push", "origin", "--delete", branch, check=False, timeout=120)
            done = []
            for tid in self._task_ids_in_branch(branch):
                t = self.store.task(tid)
                if t and t["status"] in ("검토", "진행", "대기"):
                    await self.store.update_task_status(tid, "완료", str(user), f"/반영 {branch} → main {sha}")
                    done.append(tid)
            await ch.send(f"## ✅ `{branch}` main 반영 완료 — `{sha}` ({user.mention})\n{cfg.github_url}/commit/{sha}\n"
                          + (f"완료 처리: {', '.join(done)} → 이 작업에 걸린 개발 작업이 자동 진행으로 넘어갑니다." if done else "바꾼 작업 상태 없음"))
        except FactoryError as e:
            await ch.send(e.to_discord())
        except Exception as e:  # noqa: BLE001
            log.exception("반영 오류")
            await ch.send(f"**[반영 오류]** `{type(e).__name__}: {clip(str(e), 300)}`")
        finally:
            await devpipe.remove_worktree(cfg, wt)

    async def _art_channel(self) -> discord.abc.Messageable:
        for g in self.guilds:
            ch = discord.utils.get(g.text_channels, name="아트-리소스")
            if ch:
                return ch
        return await self._text_channel(None, self.settings.task_channel_id)  # type: ignore[arg-type]

    async def _art_job(self, set_name: str, files: list[art.ArtFile] | None, who: str, category: str = "", game: str | None = None) -> None:
        ch = await self._art_channel()
        cat = category or art.category_for(set_name)
        art_id = art.safe_id(set_name if not category else f"{category}")
        await ch.send(f"🎨 **아트 총괄**: `{set_name}` → `{self._ai_for(game)['dev'].get('code_root')}/Art/{cat}/` 프로젝트 반영 대기 ({who})\n"
                      "(개발 작업과 같은 줄에서 순서대로 처리합니다 — Unity 검증이 겹치지 않게)")
        async with self._dev_lock:
            try:
                cfg = self._dev_cfg(game)
                if files is None:
                    folders = await self.drive.game_folders(cfg.game)
                    sets = {f["name"]: f["id"] for f in await self.drive.list_children(folders["assets"], folders_only=True)}
                    if set_name not in sets:
                        raise InputError(f"Drive `05_자료/{set_name}` 폴더가 없습니다.", "있는 세트: " + ", ".join(sorted(sets)))
                    items = [f for f in await self.drive.list_children(sets[set_name]) if not f["mimeType"].startswith("application/vnd.google-apps")]
                    files = [art.ArtFile(f["name"], await self.drive.download_bytes(f["id"])) for f in items]
                wt = await art.ensure_art_worktree(cfg, art_id)
                put, skipped = art.place_files(cfg, wt, cat, files)
                if not put:
                    await ch.send("넣을 파일이 없습니다 (이미지·사운드·모델 파일만 반영, 모아보기 시트는 제외).")
                    return
                await ch.send(f"📦 {len(put)}개 복사 → Unity 검증 중… (컴파일·테스트·.meta 생성)")
                await devpipe.commit_and_push(cfg, wt, art_id, f"[아트] {set_name} → Art/{cat} ({len(put)}개)")
                vr = await devpipe.unity_verify(cfg, wt)
                await ch.send("\n".join(vr.steps))
                if not vr.ok:
                    await send_long(ch, f"❌ Unity 검증 실패 — main 에 반영하지 않았습니다.\n```\n{clip(vr.detail, 2500)}\n```")
                    return
                if vr.meta_files:
                    await devpipe.commit_and_push(cfg, wt, art_id, f"[아트] {set_name} Unity .meta")
                ok, conflict = await devpipe.prepare_branch(cfg, wt)
                if not ok:
                    await send_long(ch, f"❌ 최신 main 과 충돌 — 반영하지 않았습니다.\n```\n{clip(conflict, 1500)}\n```")
                    return
                sha = await devpipe.merge_to_main(cfg, wt)
                await devpipe.remove_worktree(cfg, wt)
                await ch.send(
                    f"## ✅ 아트 반영 완료 — `{set_name}` → `{cfg.code_root}/Art/{cat}/` · main `{sha}`\n"
                    f"{cfg.github_url}/commit/{sha}\n{len(put)}개" + (f" · 제외 {len(skipped)}개(모아보기 등)" if skipped else "")
                    + "\n개발 에이전트가 이후 화면 작업에서 이 리소스를 씁니다. 로컬은 GitHub Desktop 에서 Pull."
                )
            except FactoryError as e:
                await ch.send(e.to_discord())
            except Exception as e:  # noqa: BLE001
                log.exception("아트 반영 오류")
                await ch.send(f"**[아트 반영 오류]** `{type(e).__name__}: {clip(str(e), 300)}`")

    # ───────────── /상태 ─────────────
    async def cmd_status(self, interaction: discord.Interaction, query: str | None) -> None:
        self._guard(interaction, needs_permission=self.settings.status_requires_permission)
        await interaction.response.defer(thinking=True, ephemeral=True)
        if query:
            rec = self.store.find_doc(query)
            if rec is None:
                raise InputError(f"`{query}` 에 해당하는 문서를 하나로 특정하지 못했습니다.", "`/상태` 로 목록을 본 뒤 이름을 더 정확히 입력하세요.")
            await send_long(interaction.followup, doc_detail(self.store, rec), filename="상태.md", ephemeral=True)
            return
        docs = self.store.docs()
        if not docs:
            await interaction.followup.send("아직 등록된 문서가 없습니다. `/템플릿` 으로 양식을 받아 작성한 뒤 `/기획업데이트` 로 제출하세요.", ephemeral=True)
            return
        lines = ["## 📊 기획 / 제작 현황" + (" (🧪 테스트 모드)" if self.settings.test_mode else "")]
        for d in docs[:20]:
            lines.append(doc_line(self.store, d))
        await send_long(interaction.followup, "\n".join(lines), filename="상태.md", ephemeral=True)

    # ───────────── /작업변경 ─────────────
    async def cmd_task(self, interaction: discord.Interaction, task_id: str, status: str, note: str) -> None:
        self._guard(interaction, needs_permission=True)
        t = self.store.task(task_id.strip())
        if not t:
            raise InputError(f"작업 `{task_id}` 을(를) 찾지 못했습니다.", "작업 ID 는 `T-001` 형식입니다. `/상태 문서:<이름>` 으로 확인하세요.")
        before = t["status"]
        t = await self.store.update_task_status(t["id"], status, str(interaction.user), note)
        msg = f"🔄 **{t['id']}** {t['title']} — {before} → **{status}** ({interaction.user.mention})" + (f"\n> {note}" if note else "")
        await interaction.response.send_message(msg)
        rec = self.store.doc(t["doc_id"])
        thread_id = rec["baselines"][t["baseline_no"] - 1].get("thread_id") if rec else None
        if thread_id and thread_id != interaction.channel_id:
            try:
                th = self.get_channel(thread_id) or await self.fetch_channel(thread_id)
                await th.send(msg)
            except discord.HTTPException:
                log.warning("작업 스레드 %s 에 상태 변경을 게시하지 못했습니다", thread_id)


# ───────────── 표시용 함수 (CLI 에서도 사용) ─────────────
def _md_file(text: str, filename: str) -> discord.File:
    return as_file(text, filename)


def _task_counts(store: Store, doc_id: str, baseline_no: int) -> str:
    tasks = store.tasks_for(doc_id, baseline_no)
    if not tasks:
        return "작업 없음"
    counts = {s: sum(1 for t in tasks if t["status"] == s) for s in TASK_STATUSES}
    return f"작업 {counts['완료']}/{len(tasks)} 완료 · " + " ".join(f"{s}{n}" for s, n in counts.items() if n and s != "완료")


def doc_line(store: Store, d: dict[str, Any]) -> str:
    reviews, bases = d.get("reviews", []), d.get("baselines", [])
    game = f"`{d['game']}` " if d.get("game") else ""
    parts = [f"{game}**[{d['kind']}] {d['name']}** — {d.get('status', '')}"]
    if reviews:
        r = reviews[-1]
        parts.append(f"검토 {len(reviews)}회 (최근 {r['review_id']}, Drive v{r['drive_version']})")
    if bases:
        b = bases[-1]
        parts.append(f"기준 v{b['baseline_no']} · {_task_counts(store, d['doc_id'], b['baseline_no'])}")
    if d.get("thread_id"):
        parts.append(f"<#{d['thread_id']}>")
    return "- " + " · ".join(parts)


def doc_detail(store: Store, d: dict[str, Any]) -> str:
    out = [f"## [{d['kind']}] {d['name']}", f"상태: {d.get('status', '')} · 문서: <{d['link']}>"]
    if d.get("reviews"):
        out.append("\n### 검토 기록")
        for r in d["reviews"][-10:]:
            mark = " ⚠️이견" if r.get("has_disagreement") else ""
            link = f" · <{r['result_link']}>" if r.get("result_link") else ""
            out.append(f"- {r['review_id']} {r['at'][:16]} · Drive v{r['drive_version']} · `{r['sha256'][:10]}` · {r['by']}{mark}{link}")
    if d.get("baselines"):
        out.append("\n### 제작 기준 버전")
        for b in d["baselines"]:
            link = f" · <{b['report_link']}>" if b.get("report_link") else ""
            out.append(
                f"- v{b['baseline_no']} {b['at'][:16]} · Drive v{b['drive_version']} · `{b['sha256'][:10]}` · 승인 {b['approved_by']}{link}"
            )
        latest = d["baselines"][-1]
        tasks = store.tasks_for(d["doc_id"], latest["baseline_no"])
        if tasks:
            out.append(f"\n### v{latest['baseline_no']} 작업")
            for t in tasks:
                deps = f" ← {', '.join(t['depends_on'])}" if t["depends_on"] else ""
                out.append(f"- `{t['id']}` [{t['status']}] [{t['track']}/{t['role']}] {t['title']}{deps}")
    return "\n".join(out)


def integration_report(settings: Settings, ai: AIRouter, drive: DriveService) -> str:
    st = ai.provider_status()
    roles = settings.ai.get("roles", {})
    providers = settings.ai.get("providers", {})
    role_lines = "\n".join(
        f"- `{name}` → {cfg.get('provider')} ({providers.get(cfg.get('provider'), {}).get('model', '-')})"
        + (" · 웹검색" if cfg.get("web_search") else "")
        for name, cfg in roles.items()
    )
    drive_state = {"google": "Google Drive 연결", "local-mock": f"로컬 폴더 대체 ({settings.mock_drive_dir})"}[drive.mode]
    return (
        f"## 연동 상태{' (🧪 테스트 모드)' if settings.test_mode else ''}\n"
        f"- OpenAI: {st['openai']}\n- Claude: {st['claude']}\n- Drive: {drive_state}\n"
        f"  - 게임별 루트 폴더: {'설정됨 (게임 제목별 하위 폴더 자동 생성)' if settings.drive_root_folder_id else '미설정'}\n"
        f"  - 기획 폴더: {'설정됨' if settings.drive_planning_folder_id else '미설정'} · 검토 폴더: {'설정됨' if settings.drive_review_folder_id else '미설정'}\n"
        f"- GitHub 조사: {'토큰 사용' if settings.github_token else '토큰 없음 (낮은 한도로 동작)'}\n"
        f"- YouTube 조사: {'키 설정됨' if settings.youtube_api_key else '미설정 (건너뜀)'}\n"
        f"- 허용 채널 {len(settings.allowed_channel_ids)}개 · 허용 사용자 {len(settings.allowed_user_ids)}명 · 허용 역할 {len(settings.allowed_role_ids)}개 · 관리자 허용 {settings.allow_admins}\n"
        f"\n### 역할별 모델 (config/ai.yaml)\n{role_lines}"
    )
