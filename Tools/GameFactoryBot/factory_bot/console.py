"""Discord 없이 공장의 빌드 → Drive 업로드 → 자동 점검을 콘솔에서 돌린다 (AI 사용 없음)."""
from __future__ import annotations

from . import build, games, qa
from .drive import create_drive
from .settings import BOT_ROOT, Settings

APK = "application/vnd.android.package-archive"


async def _say(msg: str) -> None:
    print(msg, flush=True)


async def run(settings: Settings, cmd: str, game: str = "", branch: str = "", flavor: str = "dev", fmt: str = "apk") -> int:
    # 설정이 빠졌으면 빌드에 시간을 쓰기 전에 멈춘다
    qa_cfg = qa.load_config(games.config(settings.ai, game, "qa"), BOT_ROOT)
    if cmd == "ship":
        cfg = build.load_config(games.config(settings.ai, game, "build"), BOT_ROOT, settings.data_dir)
        branch = branch or cfg.git_branch
        drive = create_drive(settings)
        folders = await drive.game_folders(cfg.drive_game)
        await build.ensure_running(cfg)
        await build.setup_job(cfg)
        r = await build.run_build(cfg, branch=branch, flavor=flavor, fmt=fmt, by="콘솔",
                                  on_started=lambda b: _say(f"🏗️ 빌드 시작 — Jenkins #{b.number} {b.url}"))
        link = ""
        if r.ok:
            path = await build.local_artifact(cfg, r)
            if path is None:
                print("❌ 빌드는 끝났지만 결과 파일이 없습니다.")
                return 1
            link = (await drive.upload_path(folders["root"], cfg.drive_folder, str(path), APK)).link
        print(build.report(cfg, r, link), flush=True)
        if not r.ok:
            return 1
    result = await qa.run_all(qa_cfg, branch or "main", _say)
    print(qa.report(result))
    for p in qa.contact_sheets(result.captures, qa_cfg.logs_dir):
        print(f"📸 {p}")
    return 0 if result.ok else 1
