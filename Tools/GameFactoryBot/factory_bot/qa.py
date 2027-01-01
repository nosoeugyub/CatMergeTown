"""🔍 자동 점검 (AI 없음, 비용 0) — Discord `/점검`, 빌드 성공 뒤 자동.

main(또는 지정 브랜치)을 점검용 복사본(`_factory_worktrees/_qa`)에 받아
 1) Unity EditMode 테스트 전체
 2) 전체 플레이(FullPlay: 로딩 → 인트로 → 튜토리얼 → 섬 홈 복구 → 마을 1 완료 → 마을 2, TC 항목별 O/X + 화면 캡처)
를 돌리고 결과·캡처 모아보기를 Discord 에 올린다.

FullPlay 는 에디터 저장본(LocalLow·PlayerPrefs 레지스트리)을 쓰므로 돌리기 전에 백업하고 끝나면 그대로 되돌린다
(개발자가 에디터에서 하던 저장 상태가 바뀌지 않게).
"""
from __future__ import annotations

import asyncio
import logging
import os
import shutil
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from .errors import NotConfiguredError

log = logging.getLogger(__name__)

FULLPLAY_METHOD = "CatMergeTown.Editor.CatMergeTownFullPlay.RunBatch"
FULLPLAY_DIR = "Logs/FullPlay"


@dataclass
class QaConfig:
    repo: Path
    qa_dir: Path
    logs_dir: Path
    unity_exe: str
    run_tests: bool = True
    after_build: bool = True
    tests_timeout_sec: int = 3600
    fullplay_timeout_sec: int = 3600
    save_dir: Path = field(default_factory=lambda: Path(os.environ.get("USERPROFILE", "~")) / "AppData/LocalLow/nosoeugyub/CatMergeTown")
    prefs_key: str = r"HKEY_CURRENT_USER\Software\Unity\UnityEditor\nosoeugyub\CatMergeTown"
    channel_name: str = "qa"
    player: dict[str, Any] = field(default_factory=dict)   # 있으면 전체 플레이 대신 PC 판을 만들어 실행 점검


def load_config(ai_cfg: dict[str, Any], bot_root: Path) -> QaConfig:
    d = ai_cfg.get("dev") or {}
    q = ai_cfg.get("qa") or {}
    unity = q.get("unity_exe") or d.get("unity_exe", "")
    if not unity or not Path(unity).exists():
        raise NotConfiguredError(f"Unity 실행 파일을 찾지 못했습니다: {unity}", "config/ai.yaml 의 dev.unity_exe 를 확인하세요.")
    repo = (bot_root / d.get("repo", "../..")).resolve()
    root = (bot_root / d.get("worktree_root", "../../../_factory_worktrees")).resolve()
    cfg = QaConfig(repo=repo, qa_dir=root / "_qa", logs_dir=root / "_logs", unity_exe=unity,
                   run_tests=bool(q.get("run_tests", True)), after_build=bool(q.get("after_build", True)),
                   tests_timeout_sec=int(q.get("tests_timeout_sec", 3600)),
                   fullplay_timeout_sec=int(q.get("fullplay_timeout_sec", 3600)),
                   channel_name=str(q.get("channel_name", "qa")))
    if q.get("save_dir"):
        cfg.save_dir = Path(os.path.expandvars(os.path.expanduser(q["save_dir"])))
    if q.get("prefs_key"):
        cfg.prefs_key = q["prefs_key"]
    cfg.player = q.get("player") or {}
    return cfg


@dataclass
class QaResult:
    sha: str = ""
    branch: str = ""
    tests_total: int = 0
    tests_failed: list[str] = field(default_factory=list)
    tests_error: str = ""
    fullplay_done: bool = False
    checks: list[str] = field(default_factory=list)     # "O TC-01 ..." / "X TC-12 ..."
    fullplay_error: str = ""
    captures: list[Path] = field(default_factory=list)
    result_md: Path | None = None
    minutes: float = 0.0

    @property
    def failed_checks(self) -> list[str]:
        return [c for c in self.checks if c.startswith("X ")]

    @property
    def ok(self) -> bool:
        return (not self.tests_failed and not self.tests_error and self.fullplay_done
                and not self.failed_checks and not self.fullplay_error)


# ───────── 실행 도우미 ─────────
async def _run(cmd: list[str], cwd: Path, timeout: int) -> int:
    def go() -> int:
        try:
            return subprocess.run(cmd, cwd=str(cwd), stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                  timeout=timeout, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).returncode
        except subprocess.TimeoutExpired:
            return -999
    return await asyncio.to_thread(go)


async def _git(cwd: Path, *args: str, check: bool = True) -> str:
    def go() -> str:
        r = subprocess.run(["git", *args], cwd=str(cwd), capture_output=True, text=True, encoding="utf-8", errors="replace",
                           creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        if check and r.returncode != 0:
            raise RuntimeError(f"git {' '.join(args)} 실패: {r.stderr.strip()[:300]}")
        return r.stdout
    return await asyncio.to_thread(go)


async def prepare(cfg: QaConfig, branch: str) -> str:
    """점검용 복사본을 origin/<branch> 최신으로 (처음이면 만든다). 커밋 해시를 돌려준다."""
    await _git(cfg.repo, "fetch", "origin", branch)
    ref = f"origin/{branch}"
    if not (cfg.qa_dir / ".git").exists():
        await _git(cfg.repo, "worktree", "add", "--detach", str(cfg.qa_dir), ref)
    else:
        await _git(cfg.qa_dir, "checkout", "-f", "--detach", ref)
        await _git(cfg.qa_dir, "clean", "-fd", "--", "Assets", "Logs", check=False)
    return (await _git(cfg.qa_dir, "rev-parse", "--short", "HEAD")).strip()


def _reg(*args: str) -> int:
    return subprocess.run(["reg", *args], capture_output=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).returncode


class SaveGuard:
    """FullPlay 전후 에디터 저장본(폴더 + PlayerPrefs 레지스트리)을 백업·복원한다."""

    def __init__(self, cfg: QaConfig) -> None:
        self.cfg = cfg
        self.tmp = Path(tempfile.mkdtemp(prefix="cmt_qa_save_"))
        self.had_dir = cfg.save_dir.exists()
        self.had_reg = False

    def backup(self) -> None:
        if self.had_dir:
            shutil.copytree(self.cfg.save_dir, self.tmp / "save")
        self.had_reg = _reg("export", self.cfg.prefs_key, str(self.tmp / "prefs.reg"), "/y") == 0

    def restore(self) -> None:
        try:
            if self.cfg.save_dir.exists():
                shutil.rmtree(self.cfg.save_dir, ignore_errors=True)
            if self.had_dir:
                shutil.copytree(self.tmp / "save", self.cfg.save_dir)
            _reg("delete", self.cfg.prefs_key, "/f")
            if self.had_reg:
                _reg("import", str(self.tmp / "prefs.reg"))
        finally:
            shutil.rmtree(self.tmp, ignore_errors=True)


def _test_failures(xml_path: Path) -> tuple[int, list[str]]:
    if not xml_path.exists():
        return 0, []
    root = ET.parse(xml_path).getroot()
    total = int(root.get("total", "0") or 0)
    fails = []
    for c in root.iter("test-case"):
        if c.get("result") == "Failed":
            msg = (c.findtext("failure/message") or "").strip().splitlines()
            fails.append(f"{c.get('name')} — {msg[0][:160] if msg else ''}")
    return total, fails


def _compile_errors(log_text: str) -> list[str]:
    return sorted({ln.strip() for ln in log_text.splitlines() if "error CS" in ln})[:10]


async def run_all(cfg: QaConfig, branch: str = "main", progress=None) -> QaResult:
    """테스트 → 전체 플레이. progress(문구) 로 진행 상황을 알린다."""
    import time

    t0 = time.monotonic()
    res = QaResult(branch=branch)

    async def say(msg: str) -> None:
        if progress:
            await progress(msg)

    res.sha = await prepare(cfg, branch)
    cfg.logs_dir.mkdir(parents=True, exist_ok=True)
    unity = [cfg.unity_exe, "-batchmode", "-projectPath", str(cfg.qa_dir)]

    if cfg.run_tests:
        await say(f"🧪 `{branch}` `{res.sha}` EditMode 테스트 전체 실행 중...")
        xml, logf = cfg.logs_dir / "qa_tests.xml", cfg.logs_dir / "qa_tests.log"
        for f in (xml, logf):
            f.unlink(missing_ok=True)
        code = await _run(unity + ["-nographics", "-runTests", "-testPlatform", "EditMode", "-testResults", str(xml), "-logFile", str(logf)],
                          cfg.qa_dir, cfg.tests_timeout_sec)
        text = logf.read_text(encoding="utf-8", errors="replace") if logf.exists() else ""
        errs = _compile_errors(text)
        if errs:
            res.tests_error = "컴파일 오류\n" + "\n".join(errs)
        elif code == -999:
            res.tests_error = f"테스트 시간 초과 ({cfg.tests_timeout_sec // 60}분)"
        else:
            res.tests_total, res.tests_failed = _test_failures(xml)
            if not res.tests_total:
                res.tests_error = "테스트 결과 파일이 없습니다 (Unity 로그 확인)"
        await _git(cfg.qa_dir, "checkout", "-f", "--", ".", check=False)
        await _git(cfg.qa_dir, "clean", "-fd", "--", "Assets", check=False)

    if res.tests_error and "컴파일" in res.tests_error:
        res.minutes = (time.monotonic() - t0) / 60
        return res

    if cfg.player:
        await say("🎮 PC 판을 만들어 실행 점검 중... (게임 창이 잠깐 뜹니다)")
        await _player_check(cfg, res, unity)
        res.minutes = (time.monotonic() - t0) / 60
        return res

    await say("🎮 전체 플레이(로딩 → 인트로 → 튜토리얼 → 섬 홈 → 마을 1 완료 → 마을 2) 실행 중... (저장본은 백업 후 되돌림)")
    out = cfg.qa_dir / FULLPLAY_DIR
    shutil.rmtree(out, ignore_errors=True)
    logf = cfg.logs_dir / "qa_fullplay.log"
    logf.unlink(missing_ok=True)
    guard = SaveGuard(cfg)
    guard.backup()
    try:
        code = await _run(unity + ["-executeMethod", FULLPLAY_METHOD, "-logFile", str(logf)], cfg.qa_dir, cfg.fullplay_timeout_sec)
    finally:
        guard.restore()
    text = logf.read_text(encoding="utf-8", errors="replace") if logf.exists() else ""
    errs = _compile_errors(text)
    res.checks = [ln.split("[FullPlay] ", 1)[1].strip() for ln in text.splitlines()
                  if "[FullPlay] O " in ln or "[FullPlay] X " in ln]
    res.fullplay_done = "완료=True" in text
    if errs:
        res.fullplay_error = "컴파일 오류\n" + "\n".join(errs)
    elif code == -999:
        res.fullplay_error = f"전체 플레이 시간 초과 ({cfg.fullplay_timeout_sec // 60}분)"
    elif "진행 불가" in text and not res.fullplay_done:
        stop = [ln for ln in text.splitlines() if "진행 불가" in ln]
        res.fullplay_error = stop[-1].strip()[:300] if stop else "중간에 멈춤"
    if (out / "result.md").exists():
        res.result_md = out / "result.md"
    res.captures = sorted(out.glob("*.png")) if out.exists() else []
    await _git(cfg.qa_dir, "checkout", "-f", "--", ".", check=False)  # Unity 가 고친 설정 파일 되돌림 (캡처는 Logs 라 남는다)
    res.minutes = (time.monotonic() - t0) / 60
    return res


async def _player_check(cfg: QaConfig, res: QaResult, unity: list[str]) -> None:
    """PC 판 빌드 → 실행 → 로그의 통과·실패 줄을 읽는다 (games.yaml 의 qa.player)."""
    p = cfg.player
    shutil.rmtree(cfg.qa_dir / Path(p["exe"]).parts[0], ignore_errors=True)   # 지난 빌드를 새 빌드로 착각하지 않게
    logf, playf, shots = cfg.logs_dir / "qa_player_build.log", cfg.logs_dir / "qa_player.log", cfg.logs_dir / "qa_shots"
    for f in (logf, playf):
        f.unlink(missing_ok=True)
    shutil.rmtree(shots, ignore_errors=True)
    shots.mkdir(parents=True)
    code = await _run(unity + ["-nographics", "-quit", "-buildTarget", "Win64", "-executeMethod", p["build_method"], "-logFile", str(logf)],
                      cfg.qa_dir, cfg.fullplay_timeout_sec)
    await _git(cfg.qa_dir, "checkout", "-f", "--", ".", check=False)
    exe = next(iter(sorted(cfg.qa_dir.glob(p["exe"]))), None)
    if code or exe is None:
        text = logf.read_text(encoding="utf-8", errors="replace") if logf.exists() else ""
        res.fullplay_error = f"PC 판 빌드 실패 (코드 {code})\n" + "\n".join(_compile_errors(text))
        return
    args = [str(a).replace("{shots}", str(shots)) for a in p.get("args") or []]
    code = await _run([str(exe), *args, "-logFile", str(playf)], exe.parent, int(p.get("timeout_sec", 180)))
    text = playf.read_text(encoding="utf-8", errors="replace") if playf.exists() else ""
    for ln in text.splitlines():
        for mark, key in (("O", "pass"), ("X", "fail")):
            if ln.startswith(p[key]):
                res.checks.append(f"{mark} {ln[len(p[key]):].strip()}")
    res.fullplay_done = p["done"] in text and bool(res.checks)
    if code == -999:
        res.fullplay_error = "실행 점검 시간 초과"
    elif "Exception" in text:
        res.fullplay_error = next(ln for ln in text.splitlines() if "Exception" in ln)[:300]
    elif not res.fullplay_done:
        res.fullplay_error = "점검이 끝까지 진행되지 않음"
    res.captures = sorted(shots.glob("*.png"))


def contact_sheets(captures: list[Path], out_dir: Path, per_sheet: int = 12, cols: int = 6) -> list[Path]:
    """캡처를 번호·이름 붙여 모아보기 JPG 로 (Discord 첨부 수·용량 제한)."""
    from PIL import Image, ImageDraw, ImageFont

    out_dir.mkdir(parents=True, exist_ok=True)
    for old in out_dir.glob("qa_sheet_*.jpg"):
        old.unlink(missing_ok=True)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/malgun.ttf", 22)
    except OSError:
        font = ImageFont.load_default()
    w, h, label = 270, 600, 34
    sheets: list[Path] = []
    for s in range(0, len(captures), per_sheet):
        group = captures[s:s + per_sheet]
        rows = (len(group) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * (w + 8) + 8, rows * (h + label + 8) + 8), (40, 36, 32))
        draw = ImageDraw.Draw(sheet)
        for i, p in enumerate(group):
            try:
                im = Image.open(p).convert("RGB")
            except OSError:
                continue
            im.thumbnail((w, h))
            x = 8 + (i % cols) * (w + 8)
            y = 8 + (i // cols) * (h + label + 8)
            sheet.paste(im, (x + (w - im.width) // 2, y + label))
            draw.text((x + 4, y + 4), p.stem[:18], fill=(255, 240, 200), font=font)
        path = out_dir / f"qa_sheet_{s // per_sheet + 1}.jpg"
        sheet.save(path, "JPEG", quality=80)
        sheets.append(path)
    return sheets


def report(r: QaResult) -> str:
    head = "✅ **자동 점검 통과**" if r.ok else "❌ **자동 점검 실패**"
    lines = [f"{head} — `{r.branch}` `{r.sha}` · {r.minutes:.0f}분 · AI 사용 없음"]
    if r.tests_error:
        lines.append(f"🧪 테스트: ⚠️ {r.tests_error}")
    elif r.tests_total:
        lines.append(f"🧪 테스트: {r.tests_total - len(r.tests_failed)}/{r.tests_total} 통과")
        lines += [f"  · ❌ {f}" for f in r.tests_failed[:15]]
    n_ok = sum(1 for c in r.checks if c.startswith("O "))
    lines.append(f"🎮 전체 플레이: {'끝까지 진행' if r.fullplay_done else '중간에 멈춤'} · 항목 {n_ok}/{len(r.checks)} 통과")
    if r.fullplay_error:
        lines.append(f"  · ⚠️ {r.fullplay_error}")
    lines += [f"  · ❌ {c[2:]}" for c in r.failed_checks[:20]]
    if r.captures:
        lines.append(f"📸 캡처 {len(r.captures)}장 (모아보기 첨부)")
    return "\n".join(lines)
