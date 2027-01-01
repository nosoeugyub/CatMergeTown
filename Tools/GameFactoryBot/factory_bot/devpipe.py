"""개발 파이프라인: DEV 에이전트(Claude Code CLI, 요금제 로그인) → Git DEV(봇의 git 명령) → 검증(Unity) → main 반영.

- 작업마다 git worktree(`<worktree_root>/T-xxx`, 브랜치 `task/T-xxx`)에서 일한다. 사용자의 작업 폴더는 건드리지 않는다.
- 에이전트는 커밋·푸시를 못 하게 막는다. 커밋·푸시는 이 모듈이 한다.
- 에이전트 실행 환경에서 ANTHROPIC_API_KEY 등을 지워 API 크레딧이 아니라 Claude 요금제로만 돌게 한다.
- main 반영은 사람이 Discord 에서 컨펌하고 검증을 통과했을 때만 한다.
"""
from __future__ import annotations

import asyncio
import json
import logging
import os
import re
import shutil
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from pathlib import Path
from typing import Any

from .errors import FactoryError, NotConfiguredError

log = logging.getLogger(__name__)

_SECRET_ENV = ("ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "OPENAI_API_KEY")


class DevError(FactoryError):
    pass


@dataclass
class DevConfig:
    repo: Path
    worktree_root: Path
    claude_exe: str
    unity_exe: str
    github_url: str
    code_root: str = "Assets/CatMergeTown"
    model: str = ""
    agent_timeout_sec: int = 3600
    unity_timeout_sec: int = 3600
    run_tests: bool = True
    check_criteria: bool = True
    game: str = "CatMergeTown"

    @property
    def verify_dir(self) -> Path:
        return self.worktree_root / "_verify"

    def worktree(self, task_id: str) -> Path:
        return self.worktree_root / task_id

    def branch(self, task_id: str) -> str:
        return f"task/{task_id}"

    def branch_url(self, task_id: str) -> str:
        return f"{self.github_url}/tree/{self.branch(task_id)}"


def load_dev_config(ai_cfg: dict[str, Any], bot_root: Path) -> DevConfig:
    d = ai_cfg.get("dev") or {}
    if not d:
        raise NotConfiguredError("개발 파이프라인 설정이 없습니다.", "config/ai.yaml 에 dev: 섹션을 추가하세요.")
    repo = (bot_root / d.get("repo", "../..")).resolve()
    root = (bot_root / d.get("worktree_root", "../../../_factory_worktrees")).resolve()
    claude = os.path.expandvars(os.path.expanduser(d.get("claude_exe", "~/.local/bin/claude.exe")))
    cfg = DevConfig(
        repo=repo, worktree_root=root, claude_exe=claude, unity_exe=d.get("unity_exe", ""),
        github_url=d.get("github_url", "").rstrip("/"), code_root=d.get("code_root", "Assets/CatMergeTown"),
        model=d.get("model", "") or "", agent_timeout_sec=int(d.get("agent_timeout_sec", 3600)),
        unity_timeout_sec=int(d.get("unity_timeout_sec", 3600)), run_tests=bool(d.get("run_tests", True)),
        check_criteria=bool(d.get("check_criteria", True)), game=ai_cfg.get("game") or "CatMergeTown",
    )
    if not Path(cfg.claude_exe).exists():
        raise NotConfiguredError(f"Claude Code CLI 를 찾지 못했습니다: {cfg.claude_exe}", "config/ai.yaml 의 dev.claude_exe 경로를 확인하세요.")
    if not (cfg.repo / ".git").exists():
        raise NotConfiguredError(f"git 저장소가 아닙니다: {cfg.repo}", "config/ai.yaml 의 dev.repo 를 확인하세요.")
    return cfg


# ───────────────────────── 실행 도우미 ─────────────────────────
async def run(cmd: list[str], cwd: Path, *, timeout: int = 600, stdin: str | None = None, env: dict[str, str] | None = None) -> tuple[int, str]:
    log.info("실행: %s (cwd=%s)", " ".join(cmd[:4]), cwd)
    proc = await asyncio.create_subprocess_exec(
        *cmd, cwd=str(cwd), env=env,
        stdin=asyncio.subprocess.PIPE if stdin is not None else asyncio.subprocess.DEVNULL,
        stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.STDOUT,
    )
    try:
        out, _ = await asyncio.wait_for(proc.communicate(stdin.encode("utf-8") if stdin is not None else None), timeout)
    except asyncio.TimeoutError:
        proc.kill()
        raise DevError(f"시간 초과 ({timeout // 60}분): {' '.join(cmd[:2])}", "config/ai.yaml 의 dev 시간 제한을 늘리거나 작업을 나누세요.")
    return proc.returncode or 0, out.decode("utf-8", errors="replace")


async def git(cwd: Path, *args: str, check: bool = True, timeout: int = 300) -> str:
    code, out = await run(["git", "-c", "core.quotepath=false", *args], cwd, timeout=timeout)
    if check and code != 0:
        raise DevError(f"git {args[0]} 실패:\n```\n{out[-1500:]}\n```", "로그를 확인하거나 저장소 상태를 정리한 뒤 다시 시도하세요.")
    return out


def agent_env() -> dict[str, str]:
    """API 키를 지운 환경 — Claude Code 가 요금제 로그인으로만 실행되게 한다."""
    env = {k: v for k, v in os.environ.items() if k not in _SECRET_ENV}
    env["PYTHONIOENCODING"] = "utf-8"
    return env


# ───────────────────────── worktree / git ─────────────────────────
async def ensure_worktree(cfg: DevConfig, task_id: str) -> Path:
    wt = cfg.worktree(task_id)
    cfg.worktree_root.mkdir(parents=True, exist_ok=True)
    if (wt / ".git").exists():
        return wt
    await git(cfg.repo, "fetch", "origin", "main", timeout=600)
    await add_sparse_worktree(cfg, cfg.branch(task_id), wt)
    return wt


SPARSE_DIRS = ("Packages", "ProjectSettings")


async def add_sparse_worktree(cfg: DevConfig, branch: str, wt: Path) -> None:
    """작업용 복사본은 게임 코드 폴더 + Packages + ProjectSettings 만 받는다 (전체 프로젝트는 검증용 복사본에만)."""
    if wt.exists() and not (wt / ".git").exists():
        shutil.rmtree(wt, ignore_errors=True)
    await git(cfg.repo, "worktree", "prune")
    await git(cfg.repo, "worktree", "add", "--no-checkout", "-B", branch, str(wt), "origin/main", timeout=900)
    await git(wt, "sparse-checkout", "set", cfg.code_root, *SPARSE_DIRS)
    await git(wt, "checkout", branch, timeout=900)


async def remove_worktree(cfg: DevConfig, wt: Path) -> None:
    """main 반영이 끝난 작업 복사본을 지운다 (브랜치는 GitHub 에 남음)."""
    if wt.exists():
        await git(cfg.repo, "worktree", "remove", "--force", str(wt), check=False, timeout=600)
        shutil.rmtree(wt, ignore_errors=True)
    await git(cfg.repo, "worktree", "prune", check=False)


async def changed_stat(wt: Path, base: str = "origin/main") -> str:
    return (await git(wt, "diff", "--stat", f"{base}...HEAD")).strip()


async def commit_and_push(cfg: DevConfig, wt: Path, task_id: str, message: str) -> str | None:
    """작업 폴더 변경을 커밋하고 task 브랜치를 푸시한다. 변경이 없으면 None."""
    await git(wt, "add", "-A")
    if not (await git(wt, "status", "--porcelain")).strip():
        return None
    await git(wt, "commit", "-q", "-m", message + "\n\nCo-Authored-By: Claude <noreply@anthropic.com>")
    await git(wt, "push", "-u", "origin", f"HEAD:{cfg.branch(task_id)}", "--force-with-lease", timeout=600)
    return (await git(wt, "rev-parse", "--short", "HEAD")).strip()


# ───────────────────────── DEV 에이전트 ─────────────────────────
@dataclass
class AgentResult:
    ok: bool
    text: str
    turns: int = 0
    session_id: str = ""
    raw: dict[str, Any] = field(default_factory=dict)


ALLOWED_DEV_TOOLS = [
    "Read", "Edit", "Write", "MultiEdit", "Glob", "Grep", "TodoWrite",
    "Bash(git status:*)", "Bash(git diff:*)", "Bash(git log:*)", "Bash(ls:*)", "Bash(dir:*)", "Bash(mkdir:*)",
]
BLOCKED_TOOLS = [
    "Bash(git commit:*)", "Bash(git push:*)", "Bash(git merge:*)", "Bash(git rebase:*)", "Bash(git reset:*)",
    "Bash(git checkout:*)", "Bash(git branch:*)", "Bash(rm:*)", "WebFetch", "WebSearch",
]
READONLY_TOOLS = ["Read", "Glob", "Grep", "Bash(git diff:*)", "Bash(git log:*)", "Bash(git show:*)"]


async def run_agent(cfg: DevConfig, wt: Path, prompt: str, *, add_dirs: list[Path] = (), readonly: bool = False) -> AgentResult:
    cmd = [cfg.claude_exe, "-p", "--output-format", "json", "--permission-mode", "acceptEdits"]
    cmd += ["--allowedTools", *(READONLY_TOOLS if readonly else ALLOWED_DEV_TOOLS)]
    cmd += ["--disallowedTools", *BLOCKED_TOOLS, *(["Edit", "Write", "MultiEdit"] if readonly else [])]
    for d in add_dirs:
        cmd += ["--add-dir", str(d)]
    if cfg.model:
        cmd += ["--model", cfg.model]
    code, out = await run(cmd, wt, timeout=cfg.agent_timeout_sec, stdin=prompt, env=agent_env())
    m = re.search(r"\{.*\}\s*$", out, re.S)
    data: dict[str, Any] = {}
    if m:
        try:
            data = json.loads(m.group(0))
        except json.JSONDecodeError:
            data = {}
    text = str(data.get("result") or out[-3000:])
    if data.get("is_error") or code != 0:
        low = out.lower()
        if "not logged in" in low or "/login" in low or "invalid api key" in low:
            raise DevError("Claude Code 가 로그인되어 있지 않습니다.", "PowerShell 에서 `claude auth login` 으로 Claude 계정(요금제)에 다시 로그인하세요.")
        if any(k in low for k in ("usage limit", "limit reached", "hit your limit", "rate limit", "rate_limit", "overloaded")):
            raise UsageLimit(_reset_time(out))
        return AgentResult(ok=False, text=text, raw=data)
    return AgentResult(ok=True, text=text, turns=int(data.get("num_turns", 0) or 0), session_id=str(data.get("session_id", "")), raw=data)


# ───────────────────────── 요금제 한도 대기 ─────────────────────────
class UsageLimit(Exception):
    def __init__(self, reset_at: datetime | None) -> None:
        super().__init__("usage limit")
        self.reset_at = reset_at


def _reset_time(out: str) -> datetime | None:
    """Claude Code 한도 메시지에서 초기화 시각을 읽는다. 못 읽으면 None."""
    now = datetime.now().astimezone()
    m = re.search(r"\|(\d{10})\b", out)  # "...usage limit reached|1764320400"
    if m:
        return datetime.fromtimestamp(int(m.group(1))).astimezone()
    m = re.search(r"resets?\s+(?:at\s+)?(\d{1,2})(?::(\d{2}))?\s*(am|pm)?", out, re.I)
    if m:
        h, mi, ap = int(m.group(1)), int(m.group(2) or 0), (m.group(3) or "").lower()
        if ap == "pm" and h < 12:
            h += 12
        if ap == "am" and h == 12:
            h = 0
        t = now.replace(hour=h % 24, minute=mi, second=0, microsecond=0)
        return t if t > now else t + timedelta(days=1)
    return None


RESUME_NOTE = (
    "\n\n## 이어서 하기\n이전 실행이 Claude 요금제 사용량 한도로 중간에 멈췄다. 작업 폴더에 이미 일부 변경이 있을 수 있다. "
    "먼저 `git status` 와 `git diff` 로 지금까지 한 내용을 확인하고, 처음부터 다시 하지 말고 이어서 완성하라."
)


async def run_agent_waiting(
    cfg: DevConfig, wt: Path, prompt: str, notify, *, add_dirs: list[Path] = (), readonly: bool = False, max_waits: int = 30,
) -> AgentResult:
    """한도에 걸리면 초기화 시각까지 기다렸다가 이어서 실행한다. notify(text) 로 상태를 알린다."""
    for attempt in range(max_waits + 1):
        try:
            return await run_agent(cfg, wt, prompt if attempt == 0 else prompt + RESUME_NOTE, add_dirs=add_dirs, readonly=readonly)
        except UsageLimit as e:
            now = datetime.now().astimezone()
            resume = (e.reset_at + timedelta(minutes=2)) if e.reset_at else now + timedelta(minutes=30)
            resume = max(resume, now + timedelta(minutes=5))
            await notify(
                f"⏸️ Claude 요금제 사용량 한도에 걸렸습니다. **{resume:%m/%d %H:%M}** 에 자동으로 이어서 합니다."
                + ("" if e.reset_at else " (초기화 시각을 몰라 30분 뒤 다시 시도)")
                + "\n> 그동안 봇·PC 를 끄면 대기가 취소됩니다. 그럴 땐 같은 명령을 다시 실행하세요."
            )
            await asyncio.sleep((resume - now).total_seconds())
            await notify("▶️ 한도 대기 끝 — 이어서 작업합니다.")
    raise DevError("한도 대기를 너무 여러 번 반복했습니다.", "요금제 상태를 확인한 뒤 같은 명령을 다시 실행하세요.")


# ───────────────────────── 검증 ─────────────────────────
@dataclass
class VerifyResult:
    ok: bool
    steps: list[str]
    detail: str = ""
    meta_files: int = 0


def _unity_errors(log_text: str) -> list[str]:
    errs = [l.strip() for l in log_text.splitlines() if re.search(r"error CS\d{4}", l)]
    return list(dict.fromkeys(errs))[:30]


def _test_summary(xml_path: Path) -> tuple[int, int, str]:
    if not xml_path.exists():
        return 0, 0, "테스트 결과 파일 없음"
    t = xml_path.read_text(encoding="utf-8", errors="replace")
    m = re.search(r'<test-run[^>]*total="(\d+)"[^>]*passed="(\d+)"[^>]*failed="(\d+)"', t)
    if not m:
        return 0, 0, "테스트 결과를 읽지 못함"
    total, passed, failed = map(int, m.groups())
    fails = re.findall(r'<test-case[^>]*fullname="([^"]+)"[^>]*result="Failed"', t)[:10]
    return total, failed, "\n".join(f"- {f}" for f in fails)


async def prepare_branch(cfg: DevConfig, wt: Path) -> tuple[bool, str]:
    """최신 main 을 작업 브랜치에 합친다. 충돌이면 되돌리고 False."""
    await git(wt, "fetch", "origin", "main", timeout=600)
    code, out = await run(["git", "merge", "--no-edit", "origin/main"], wt, timeout=600)
    if code != 0:
        await run(["git", "merge", "--abort"], wt)
        return False, out[-1500:]
    return True, ""


async def start_conflicted_merge(wt: Path) -> list[str]:
    """origin/main 을 합치되 충돌이 나면 되돌리지 않고 충돌 파일 목록을 돌려준다 (에이전트가 해결)."""
    await git(wt, "fetch", "origin", "main", timeout=600)
    code, _ = await run(["git", "merge", "--no-edit", "origin/main"], wt, timeout=600)
    if code == 0:
        return []
    out = await git(wt, "diff", "--name-only", "--diff-filter=U")
    return [l.strip() for l in out.splitlines() if l.strip()]


async def finish_conflicted_merge(wt: Path, files: list[str]) -> tuple[bool, str]:
    """충돌 표시가 남았는지 확인하고, 없으면 병합 커밋을 만든다."""
    left = []
    for f in files:
        p = wt / f
        if p.exists() and re.search(r"^(<<<<<<<|>>>>>>>) ", p.read_text(encoding="utf-8", errors="replace"), re.M):
            left.append(f)
    if left:
        await run(["git", "merge", "--abort"], wt)
        return False, "충돌 표시가 남은 파일: " + ", ".join(left)
    await git(wt, "add", "-A")
    await git(wt, "commit", "--no-edit", "-q")
    return True, ""


CONFLICT_PROMPT = """너는 {game} Unity 프로젝트의 개발자다. 이 작업 브랜치에 최신 main 을 합치다가 충돌이 났다.
충돌 파일의 `<<<<<<<` / `=======` / `>>>>>>>` 표시를 정리해 **두 쪽의 기능이 모두 동작하도록** 합친다.
- 한쪽을 통째로 버리지 않는다. main 쪽은 이미 검증되어 반영된 다른 작업의 결과다.
- 이 브랜치의 작업: {task}
- 충돌 파일: {files}
- 충돌 표시를 하나도 남기지 않는다. git 명령(add/commit/merge)은 쓰지 않는다 — 봇이 한다.
- 필요하면 관련 테스트(Tests/Editor)도 두 기능에 맞게 고친다.
마지막 답변: 어떤 파일을 어떻게 합쳤는지 3~6줄.
"""


async def unity_verify(cfg: DevConfig, wt: Path) -> VerifyResult:
    steps: list[str] = []
    sha = (await git(wt, "rev-parse", "HEAD")).strip()
    vd = cfg.verify_dir
    if not (vd / ".git").exists():
        await git(cfg.repo, "worktree", "add", "--detach", str(vd), sha, timeout=900)
        steps.append("검증용 복사본 생성 (첫 실행은 Unity 에셋 불러오기로 오래 걸림)")
    else:
        await git(vd, "fetch", "origin", timeout=600, check=False)
        await git(vd, "checkout", "-f", "--detach", sha)
        await git(vd, "clean", "-fd")
    if not cfg.unity_exe or not Path(cfg.unity_exe).exists():
        raise NotConfiguredError(f"Unity 실행 파일을 찾지 못했습니다: {cfg.unity_exe}", "config/ai.yaml 의 dev.unity_exe 를 확인하세요.")
    logs = cfg.worktree_root / "_logs"
    logs.mkdir(exist_ok=True)
    log_file, xml = logs / "unity_verify.log", logs / "test_results.xml"
    for f in (log_file, xml):
        f.unlink(missing_ok=True)
    cmd = [cfg.unity_exe, "-batchmode", "-nographics", "-projectPath", str(vd), "-logFile", str(log_file)]
    cmd += ["-runTests", "-testPlatform", "EditMode", "-testResults", str(xml)] if cfg.run_tests else ["-quit"]
    code, _ = await run(cmd, vd, timeout=cfg.unity_timeout_sec)
    text = log_file.read_text(encoding="utf-8", errors="replace") if log_file.exists() else ""
    errs = _unity_errors(text)
    if errs:
        return VerifyResult(False, steps + ["❌ Unity 컴파일 오류"], "\n".join(errs))
    if "another Unity instance is running" in text or "It looks like another Unity instance" in text:
        return VerifyResult(False, steps + ["❌ 다른 Unity 가 검증용 복사본을 열고 있음"], "Unity 에디터에서 _verify 폴더를 닫으세요.")
    steps.append("✅ Unity 컴파일 통과")
    if cfg.run_tests:
        total, failed, names = _test_summary(xml)
        if failed:
            return VerifyResult(False, steps + [f"❌ EditMode 테스트 {failed}/{total} 실패"], names)
        steps.append(f"✅ EditMode 테스트 {total}개 통과" if total else "ℹ️ EditMode 테스트 없음")
    elif code != 0:
        return VerifyResult(False, steps + [f"❌ Unity 종료 코드 {code}"], text[-1500:])

    # Unity 가 새로 만든 파일을 작업 브랜치에 넣는다:
    #  - 모든 .meta (없으면 기기마다 GUID 가 달라짐)
    #  - 게임 코드 폴더 아래에 에디터 스크립트가 만든 씬·에셋 (.unity, .asset 등)
    status = await git(vd, "status", "--porcelain", "--untracked-files=all")
    root = cfg.code_root.rstrip("/") + "/"
    new_files = [l[3:].strip().strip('"') for l in status.splitlines() if l.startswith("??")]
    # 작업 복사본은 sparse 라 게임 코드 폴더(와 그 .meta) 바깥 파일은 넣지 않는다
    picked = [p for p in new_files if p.startswith(root) or p == root.rstrip("/") + ".meta"]
    for rel in picked:
        dst = wt / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(vd / rel, dst)
    metas = sum(1 for p in picked if p.endswith(".meta"))
    others = [p for p in picked if not p.endswith(".meta")]
    if metas:
        steps.append(f"📎 Unity 가 만든 .meta {metas}개를 브랜치에 추가")
    if others:
        steps.append(f"📎 에디터가 생성한 파일 {len(others)}개를 브랜치에 추가: " + ", ".join(f"`{p.rsplit('/', 1)[-1]}`" for p in others[:6]))
    return VerifyResult(True, steps, meta_files=len(picked))


async def merge_to_main(cfg: DevConfig, wt: Path) -> str:
    """검증된 작업 브랜치를 main 에 fast-forward 로 반영한다."""
    for _ in range(2):
        code, out = await run(["git", "push", "origin", "HEAD:main"], wt, timeout=600)
        if code == 0:
            return (await git(wt, "rev-parse", "--short", "HEAD")).strip()
        ok, conflict = await prepare_branch(cfg, wt)
        if not ok:
            raise DevError("main 에 반영하려는 사이 main 이 바뀌어 충돌이 났습니다.", conflict)
        await git(wt, "push", "-u", "origin", "HEAD", "--force-with-lease", check=False)
    raise DevError("main 반영(push)에 실패했습니다.", out[-800:])
