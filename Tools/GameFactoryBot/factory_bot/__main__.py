"""실행 진입점.

    python -m factory_bot              Discord 봇 실행 (= run)
    python -m factory_bot check        연동 설정 점검 (봇을 켜지 않음)
    python -m factory_bot drive-login  Google 계정 로그인 (oauth 모드, 최초 1회)
    python -m factory_bot jenkins-setup  Jenkins 빌드 작업 생성/갱신
    python -m factory_bot build [브랜치] [dev|release] [apk|aab]  실행 중인 봇에 AOS 빌드 요청
    python -m factory_bot selftest [문서]  Discord 없이 검토→확정→작업 분해 흐름을 실행해 data/selftest 에 결과 저장
"""
from __future__ import annotations

import asyncio
import logging
import sys
from logging.handlers import RotatingFileHandler

from .errors import FactoryError, NotConfiguredError
from .settings import Settings, load_settings


def _setup_logging(settings: Settings) -> None:
    settings.data_dir.mkdir(parents=True, exist_ok=True)
    fmt = logging.Formatter("%(asctime)s %(levelname)s %(name)s: %(message)s")
    root = logging.getLogger()
    root.setLevel(settings.log_level)
    console = logging.StreamHandler()
    console.setFormatter(fmt)
    file = RotatingFileHandler(settings.data_dir / "bot.log", maxBytes=2_000_000, backupCount=3, encoding="utf-8")
    file.setFormatter(fmt)
    root.addHandler(console)
    root.addHandler(file)
    logging.getLogger("discord.http").setLevel(logging.WARNING)


def cmd_check(settings: Settings) -> int:
    from .ai.router import AIRouter
    from .discord_bot import integration_report
    from .drive import create_drive

    problems: list[str] = []
    if not settings.discord_token:
        problems.append("DISCORD_BOT_TOKEN 미설정 — 봇을 실행할 수 없습니다.")
    if not settings.guild_id:
        problems.append("DISCORD_GUILD_ID 미설정 — 명령이 전역 등록되어 반영이 늦을 수 있습니다.")
    if not settings.allowed_channel_ids:
        problems.append("DISCORD_ALLOWED_CHANNEL_IDS 미설정 — 모든 채널에서 명령이 거부됩니다.")
    if not (settings.allowed_user_ids or settings.allowed_role_ids or settings.allow_admins):
        problems.append("허용 사용자/역할이 없고 관리자 허용도 꺼져 있어 아무도 주요 명령을 쓸 수 없습니다.")
    try:
        drive = create_drive(settings)
    except FactoryError as e:
        print(e.to_discord())
        return 1
    ai = AIRouter(settings)
    for role, cfg in settings.ai.get("roles", {}).items():
        try:
            ai.client_for(cfg.get("provider", ""))
            settings.prompt_text(role)
        except FactoryError as e:
            problems.append(f"역할 `{role}`: {e.message}")
    print(integration_report(settings, ai, drive).replace("**", ""))
    if drive.mode == "google":
        try:
            docs = asyncio.run(drive.list_planning_docs(5))
            print(f"\nDrive 기획 폴더 접근 OK — 최근 문서 {len(docs)}개: " + ", ".join(n for _, n in docs))
        except FactoryError as e:
            problems.append(e.message + (f" ({e.hint})" if e.hint else ""))
    print("\n점검 결과:")
    for p in problems:
        print(f"  - ⚠️ {p}")
    if not problems:
        print("  - 문제 없음")
    return 1 if any("실행할 수 없습니다" in p for p in problems) else 0


def cmd_drive_login(settings: Settings) -> int:
    from .drive.google_drive import load_credentials

    if settings.google_auth_mode != "oauth":
        print("GOOGLE_AUTH_MODE=service_account 에서는 로그인이 필요 없습니다.")
        return 0
    load_credentials(settings, interactive=True)
    print(f"로그인 완료. 토큰 저장: {settings.google_oauth_token_file}")
    return 0


async def _selftest(settings: Settings, ref: str) -> int:
    from .ai.router import AIRouter
    from .drive import create_drive
    from .pipeline import build_baseline_report, run_review, run_task_planning
    from .store import Store

    out_dir = settings.data_dir / "selftest"
    store = Store(out_dir)
    drive = create_drive(settings)
    ai = AIRouter(settings)

    async def progress(m: str) -> None:
        print("  ", m)

    print(f"[1/3] 문서 읽기 ({drive.mode}): {ref}")
    doc = await drive.get_doc(ref)
    print(f"      {doc.name} · 버전 {doc.version} · {len(doc.content)}자")
    await store.upsert_doc(doc_id=doc.id, name=doc.name, kind="컨셉", link=doc.link)

    print("[2/3] 기획 검토")
    review = await run_review(settings, ai, doc, "컨셉", research=True, progress=progress)
    (out_dir / "review.md").write_text(review.report_markdown, encoding="utf-8")
    await store.add_review(doc.id, {"by": "selftest", "drive_version": doc.version, "sha256": doc.sha256})
    print(f"      이견 있음={review.has_disagreement} · 출처 {len(review.sources)}건 → {out_dir / 'review.md'}")

    print("[3/3] 제작 기준 확정 + 작업 분해")
    baseline = await store.add_baseline(
        doc.id, content=doc.content, record={"approved_by": "selftest", "drive_version": doc.version, "sha256": doc.sha256, "link": doc.link}
    )
    plan = await run_task_planning(settings, ai, doc, "컨셉", baseline["baseline_no"], progress=progress)
    created = await store.add_tasks(doc.id, baseline["baseline_no"], plan.tasks)
    report = build_baseline_report(doc, "컨셉", baseline, created, plan)
    (out_dir / "baseline.md").write_text(report, encoding="utf-8")
    print(f"      작업 {len(created)}건 ({', '.join(t['id'] for t in created)}) → {out_dir / 'baseline.md'}")
    if plan.warnings:
        print("      경고: " + " / ".join(plan.warnings))
    print("완료. Discord 게시 형식은 실제 봇에서 확인하세요.")
    return 0


TEMPLATE_GUIDE = """## 📄 기획서 템플릿
게임 제작에 필요한 기획서 5종과 작업 요청 양식입니다. 필요한 파일을 내려받아 작성하세요.

| 종류 | 언제 쓰나 |
|---|---|
| **컨셉** | 게임 전체 방향 — 핵심 경험, 타깃, 게임 루프, 톤 |
| **볼륨** | 마일스톤별 콘텐츠 양 — 캐릭터·스테이지·아이템 수량, 컷 라인 |
| **메커닉** | 시스템 하나의 규칙 — 발동 조건, 공식, 수치, 예외 |
| **레벨** | 스테이지 구성 — 적 배치, 난이도 곡선, 보상 |
| **콘텐츠** | 캐릭터·이벤트·던전 등 콘텐츠 단위 — 상세, 보상, 아트 요구사항 |

**진행 순서**
1. 템플릿 다운로드 → 메모장 / VS Code / Word 로 작성 (파일 이름은 아무거나 괜찮습니다)
2. {submit} 에서 `/기획업데이트` → **게임 제목**·종류 선택 + 파일 첨부
3. GPT 1차 검토 → Claude 비판적 재검토 → {review} 스레드에 결과, 기획서와 검토본은 Google Drive `<게임 제목>` 폴더에 저장
4. 고칠 점이 있으면 같은 게임·종류로 다시 `/기획업데이트` (Drive 의 `게임_종류` 문서에 새 버전)
   또는 검토 스레드에서 `/기획수정 요청:<고칠 내용>` → 수정안 확인 후 [반영]
5. 확정: `/기획확정 문서:<게임_종류>` (예: CatMergeTown_컨셉) → {task} 에 개발·아트 작업 목록
CSV·스프레드시트·이미지 같은 자료는 `/자료올리기` 로 같은 게임 폴더(04_데이터 / 05_자료)에 올립니다.
언제든 `/템플릿` 으로 다시 받을 수 있습니다."""


def cmd_post_templates(settings: Settings) -> int:
    """#기획-템플릿 채널에 안내문과 템플릿 파일을 게시한다 (봇 토큰으로 REST 호출)."""
    import json

    import httpx

    from .settings import TEMPLATE_DIR, TEMPLATE_FILES

    if not settings.template_channel_id:
        raise NotConfiguredError("DISCORD_TEMPLATE_CHANNEL_ID 가 없습니다.", ".env 에 템플릿 채널 ID 를 넣으세요.")
    ch = lambda cid: f"<#{cid}>" if cid else "(채널 미설정)"  # noqa: E731
    guide = TEMPLATE_GUIDE.format(
        submit=ch(settings.submit_channel_id), review=ch(settings.review_channel_id), task=ch(settings.task_channel_id)
    )
    url = f"https://discord.com/api/v10/channels/{settings.template_channel_id}/messages"
    headers = {"Authorization": f"Bot {settings.discord_token}"}
    files = [
        (f"files[{i}]", (fname, (TEMPLATE_DIR / fname).read_bytes(), "text/markdown"))
        for i, fname in enumerate(TEMPLATE_FILES.values())
    ]
    r = httpx.post(url, headers=headers, data={"payload_json": json.dumps({"content": guide})}, files=files, timeout=30)
    if r.status_code >= 300:
        print(f"게시 실패: HTTP {r.status_code} {r.text[:200]}")
        return 1
    print(f"템플릿 {len(files)}개를 채널에 게시했습니다.")
    return 0


def cmd_run(settings: Settings) -> int:
    from .ai.router import AIRouter
    from .discord_bot import FactoryBot
    from .drive import create_drive
    from .store import Store

    if not settings.discord_token:
        raise NotConfiguredError("DISCORD_BOT_TOKEN 이 없습니다.", ".env 에 봇 토큰을 넣으세요. (README 'Discord 앱 설정' 참고)")
    import discord

    bot = FactoryBot(settings, Store(settings.data_dir), AIRouter(settings), create_drive(settings))
    try:
        bot.run(settings.discord_token, log_handler=None)
    except discord.LoginFailure as e:
        raise NotConfiguredError(
            "Discord 봇 토큰이 올바르지 않습니다.", "Developer Portal → Bot → Reset Token 으로 새 토큰을 받아 .env 에 넣으세요."
        ) from e
    return 0


def main(argv: list[str]) -> int:
    # Windows 콘솔(cp949)에서 한글/이모지 출력이 깨지거나 예외가 나지 않도록
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    try:
        settings = load_settings()
        _setup_logging(settings)
        game = ""   # 어느 명령이든 `--game 주식용병단` 을 붙이면 그 게임으로 (없으면 기본 게임)
        if "--game" in argv:
            i = argv.index("--game")
            game, argv = argv[i + 1], argv[:i] + argv[i + 2:]
        cmd = argv[0] if argv else "run"
        if cmd == "run":
            return cmd_run(settings)
        if cmd == "check":
            return cmd_check(settings)
        if cmd == "post-templates":
            return cmd_post_templates(settings)
        if cmd == "drive-login":
            return cmd_drive_login(settings)
        if cmd in ("ship", "inspect"):
            # python -m factory_bot ship|inspect [브랜치] [dev|release] [apk|aab] --game <게임>  — Discord 없이 여기서 바로 실행
            from . import console

            return asyncio.run(console.run(settings, cmd, game, *argv[1:4]))
        if cmd in ("confirm", "add", "task"):
            # confirm|add <기획서 폴더> <작업 JSON> --game <게임>  /  task [T-번호] [상태] [비고] --game <게임>
            from . import plans

            return asyncio.run(getattr(plans, cmd)(settings, game, *argv[1:4]))
        if cmd == "jenkins-setup":
            # python -m factory_bot jenkins-setup  — Jenkins 작업(CatMergeTown-AOS) 생성/갱신
            from . import build, games
            from .settings import BOT_ROOT

            print(asyncio.run(build.setup_job(build.load_config(games.config(settings.ai, game, "build"), BOT_ROOT, settings.data_dir))))
            return 0
        if cmd == "work":
            # python -m factory_bot work <내용 파일(.md/.txt)> [마감]  — /일정추가 와 같음
            import json
            import uuid
            from pathlib import Path

            req = {"cmd": "work", "text": Path(argv[1]).read_text(encoding="utf-8"),
                   "due": argv[2] if len(argv) > 2 else "", "by": "성엽 (Claude Code 대리 입력)"}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print("일감 요청을 넣었습니다:", req["text"][:80], "… 마감:", req["due"] or "미지정")
            return 0
        if cmd == "build-report":
            # python -m factory_bot build-report <Jenkins 빌드 번호>  — 끝나면 Drive 업로드 + Discord 보고
            import json
            import uuid

            req = {"cmd": "build_report", "number": int(argv[1])}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}), encoding="utf-8")
            print("빌드 보고 요청을 넣었습니다:", req)
            return 0
        if cmd == "build":
            # python -m factory_bot build [브랜치] [dev|release] [apk|aab]  — 실행 중인 봇에게 빌드 요청
            import json
            import uuid

            a = argv[1:]
            req = {"cmd": "build", "by": "콘솔", "branch": a[0] if a else "",
                   "flavor": a[1] if len(a) > 1 else "dev", "format": a[2] if len(a) > 2 else "apk"}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print("빌드 요청을 넣었습니다:", req)
            return 0
        if cmd == "qa":
            # python -m factory_bot qa [브랜치]  — 실행 중인 봇에게 자동 점검 요청 (AI 없음)
            import json
            import uuid

            req = {"cmd": "qa", "branch": argv[1] if len(argv) > 1 else "main", "by": "콘솔"}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print("자동 점검 요청을 넣었습니다:", req)
            return 0
        if cmd in ("restart", "schedule", "art", "gitcare"):
            # python -m factory_bot restart | schedule | art <세트이름>
            import json
            import uuid

            req = {"cmd": cmd, "by": "Claude Code"}
            if cmd == "art":
                req["set"] = argv[1]
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print("요청을 넣었습니다:", req)
            return 0
        if cmd == "autopilot":
            # python -m factory_bot autopilot on|off
            import json
            import uuid

            on = (argv[1:] or ["on"])[0].lower() in ("on", "켜기", "1", "true")
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({"cmd": "autopilot", "on": on, "by": "Claude Code"}), encoding="utf-8")
            print("자동 진행", "켜기" if on else "끄기", "요청을 넣었습니다.")
            return 0
        if cmd == "status":
            # python -m factory_bot status 완료 T-029 T-030 ... [--note 메모]
            import json
            import uuid

            args = argv[1:]
            note = ""
            if "--note" in args:
                i = args.index("--note")
                note, args = " ".join(args[i + 1:]), args[:i]
            req = {"cmd": "status", "status": args[0], "tasks": [a.upper() for a in args[1:]], "note": note, "by": "Claude Code"}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print(f"요청을 넣었습니다: {req}")
            return 0
        if cmd == "dev":
            # python -m factory_bot dev T-001 [start|fix|confirm] [요청 내용] [--force]
            import json
            import uuid

            args = argv[1:]
            force = "--force" in args
            args = [a for a in args if a != "--force"]
            if not args:
                print("사용법: python -m factory_bot dev T-001 [start|fix|confirm] [요청] [--force]")
                return 2
            req = {"task": args[0].upper(), "mode": args[1] if len(args) > 1 else "start",
                   "text": " ".join(args[2:]), "force": force, "by": "Claude Code"}
            inbox = settings.data_dir / "inbox"
            inbox.mkdir(parents=True, exist_ok=True)
            (inbox / f"{uuid.uuid4().hex[:8]}.json").write_text(json.dumps({**req, "game": game}, ensure_ascii=False), encoding="utf-8")
            print(f"요청을 넣었습니다: {req} — 실행 중인 봇이 5초 안에 처리합니다.")
            return 0
        if cmd == "selftest":
            args = argv[1:]
            if "--mock" in args:
                # 환경에 실제 키가 있어도 가짜 AI 로만 흐름을 확인
                args.remove("--mock")
                settings.test_mode = True
                settings.openai_api_key = ""
                settings.anthropic_api_key = ""
            ref = args[0] if args else "예시_컨셉_냥이원정대.md"
            return asyncio.run(_selftest(settings, ref))
        print(__doc__)
        return 2
    except FactoryError as e:
        print(e.to_discord().replace("**", ""), file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
