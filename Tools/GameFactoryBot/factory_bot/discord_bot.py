"""Discord 슬래시 명령: /기획검토, /기획업데이트, /상태, /작업변경, /연동확인."""
from __future__ import annotations

import asyncio
import logging
import re
from pathlib import Path
from typing import Any

import discord
from discord import app_commands

from .ai.router import AIRouter
from .discord_utils import as_file, clip, send_long
from .docparse import attachment_to_text
from .drive import DriveDoc, DriveService
from .drive.base import DATA_EXT, GAME_SUBFOLDERS
from .errors import BusyError, FactoryError, InputError, NotConfiguredError, PermissionError_
from . import usage
from .pipeline import (
    build_baseline_report, build_review_report, format_task, run_edit, run_review, run_task_planning, unified_diff,
)
from .settings import DOC_KINDS, TEMPLATE_DIR, TEMPLATE_FILES, Settings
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
        super().__init__(intents=discord.Intents.default())
        self.settings = settings
        self.store = store
        self.ai = ai
        self.drive = drive
        self.tree = app_commands.CommandTree(self)
        self._doc_locks: dict[str, asyncio.Lock] = {}
        self._register_commands()
        self.tree.on_error = self._on_tree_error

    # ───────────── 공통 ─────────────
    async def setup_hook(self) -> None:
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
            games = [g for g in self.store.games() if current.lower() in g.lower()]
            return [app_commands.Choice(name=g, value=g) for g in games[:25]]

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
            await self.cmd_submit(interaction, 게임.strip(), 종류.value, 파일, 리서치, (제목 or "").strip(), 검토)

        @tree.command(name="자료올리기", description="CSV·스프레드시트·이미지 등 자료 파일을 게임 폴더에 올립니다 (AI 검토 없음)")
        @app_commands.describe(게임="게임 제목", 파일="올릴 파일 (CSV/XLSX/JSON → 04_데이터, 그 외 → 05_자료)")
        @app_commands.autocomplete(게임=game_autocomplete)
        async def upload_cmd(interaction: discord.Interaction, 게임: str, 파일: discord.Attachment) -> None:
            await self.cmd_upload(interaction, 게임.strip(), 파일)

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
                interaction, 종류.value, 문서, 리서치, 게임.strip() if 게임 else None, (범위.value if 범위 else "변경분")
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
            요청="고칠 내용 (예: 골드는 하우징 장식 구매에 쓴다, 어려운 마을은 증강 3개로 확정)",
            문서="문서 이름 (예: CatMergeTown_컨셉). 그 문서의 검토 스레드 안에서 실행하면 비워도 됩니다",
            재검토="반영한 뒤 바뀐 부분만 GPT·Claude 로 검토 (비용 추가)",
        )
        async def edit_cmd(
            interaction: discord.Interaction, 요청: str, 문서: str | None = None, 재검토: bool = False
        ) -> None:
            await self.cmd_edit(interaction, 요청.strip(), (문서 or "").strip(), 재검토)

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
