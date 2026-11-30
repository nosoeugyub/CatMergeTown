"""🧹 Git 정리 (1시간마다): main 에 반영된 작업 브랜치 삭제, 남은 작업 복사본 정리, 로컬 main 동기화, 오래된 로그 정리.

지우는 조건 (모두 만족할 때만): ① 작업 상태가 '완료' ② 브랜치가 main 에 반영됨 ③ 작업 복사본에 커밋 안 된 변경 없음.
지우지 않는 것: main, 사람 브랜치(task/ 로 시작하지 않는 것), 완료가 아닌 작업(대기·진행·검토·보류), main 에 없는 커밋, 커밋 안 된 파일.
"""
from __future__ import annotations

import time
from dataclasses import dataclass, field
from pathlib import Path

from . import devpipe

BOT_PREFIX = "task/"


@dataclass
class CareResult:
    deleted_remote: list[str] = field(default_factory=list)
    deleted_local: list[str] = field(default_factory=list)
    removed_worktrees: list[str] = field(default_factory=list)
    main_synced: str = ""
    main_note: str = ""
    kept: list[str] = field(default_factory=list)
    people: list[str] = field(default_factory=list)
    logs_removed: int = 0

    @property
    def changed(self) -> bool:
        return bool(self.deleted_remote or self.deleted_local or self.removed_worktrees or self.main_synced or self.logs_removed)


async def _merged(repo: Path, ref: str) -> bool:
    """ref 의 커밋이 모두 origin/main 에 들어 있으면 True."""
    code, _ = await devpipe.run(["git", "merge-base", "--is-ancestor", ref, "origin/main"], repo)
    return code == 0


async def _clean(wt: Path) -> bool:
    """작업 복사본에 커밋 안 된 변경(추적·새 파일)이 없으면 True."""
    code, out = await devpipe.run(["git", "status", "--porcelain"], wt, timeout=300)
    return code == 0 and not out.strip()


async def run(cfg: devpipe.DevConfig, done_task_ids: set[str]) -> CareResult:
    """done_task_ids: 상태가 '완료'이고 지금 실행 중이 아닌 작업만. 그 밖의 작업 브랜치·복사본은 절대 건드리지 않는다."""
    r = CareResult()
    repo = cfg.repo
    await devpipe.git(repo, "fetch", "--prune", "origin", timeout=600)
    done = {cfg.branch(t) for t in done_task_ids}

    # 작업 복사본: 진행 중이 아닌 것 삭제
    wt_list = await devpipe.git(repo, "worktree", "list", "--porcelain")
    checked_out: set[str] = set()
    cur_path = ""
    for line in wt_list.splitlines():
        if line.startswith("worktree "):
            cur_path = line[9:].strip()
        elif line.startswith("branch refs/heads/"):
            br = line[len("branch refs/heads/"):].strip()
            p = Path(cur_path)
            if (br.startswith(BOT_PREFIX) and br in done and p.parent == cfg.worktree_root
                    and await _merged(repo, br) and await _clean(p)):
                await devpipe.remove_worktree(cfg, p)
                r.removed_worktrees.append(p.name)
            else:
                checked_out.add(br)
    await devpipe.git(repo, "worktree", "prune", check=False)

    # 원격: main 에 반영된 task/* 브랜치 삭제
    merged_remote = (await devpipe.git(repo, "branch", "-r", "--merged", "origin/main")).split()
    for ref in merged_remote:
        if not ref.startswith("origin/" + BOT_PREFIX):
            continue
        br = ref[len("origin/"):]
        if br not in done or not await _merged(repo, ref):
            continue
        code, _ = await devpipe.run(["git", "push", "origin", "--delete", br], repo, timeout=300)
        if code == 0:
            r.deleted_remote.append(br)

    # 로컬: main 에 반영됐고 어디에도 체크아웃되지 않은 task/* 삭제
    merged_local = [b.strip("*+ ").strip() for b in (await devpipe.git(repo, "branch", "--merged", "origin/main")).splitlines()]
    for br in merged_local:
        if br.startswith(BOT_PREFIX) and br in done and br not in checked_out and await _merged(repo, br):
            code, _ = await devpipe.run(["git", "branch", "-D", br], repo)
            if code == 0:
                r.deleted_local.append(br)

    # 로컬 main 동기화 (fast-forward 만, 사용자 파일을 덮어쓰면 git 이 거부)
    cur = (await devpipe.git(repo, "branch", "--show-current")).strip()
    behind = int((await devpipe.git(repo, "rev-list", "--count", "HEAD..origin/main")).strip() or 0) if cur == "main" else 0
    if cur == "main" and behind:
        code, out = await devpipe.run(["git", "merge", "--ff-only", "origin/main"], repo, timeout=600)
        if code == 0:
            r.main_synced = (await devpipe.git(repo, "rev-parse", "--short", "HEAD")).strip() + f" (+{behind} 커밋)"
        else:
            r.main_note = "로컬 main 을 자동으로 맞추지 못했습니다 (편집 중인 파일과 겹침). GitHub Desktop 에서 Pull 하세요."
    elif cur != "main":
        r.main_note = f"로컬 프로젝트가 `{cur}` 브랜치라 main 동기화는 건너뜀"

    # 남은 브랜치
    for b in (await devpipe.git(repo, "branch", "-r")).split():
        if b.startswith("origin/") and "->" not in b and b != "origin/HEAD":
            name = b[len("origin/"):]
            if name.startswith(BOT_PREFIX):
                r.kept.append(name)
    for b in (await devpipe.git(repo, "branch")).splitlines():
        name = b.strip("*+ ").strip()
        if name and name != "main" and not name.startswith(BOT_PREFIX):
            r.people.append(name)

    # 오래된 로그 (3일)
    logs = cfg.worktree_root / "_logs"
    if logs.exists():
        for f in logs.glob("*"):
            if f.is_file() and time.time() - f.stat().st_mtime > 3 * 86400:
                f.unlink(missing_ok=True)
                r.logs_removed += 1

    await devpipe.run(["git", "gc", "--auto", "--quiet"], repo, timeout=1800)
    return r


def report(r: CareResult) -> str:
    lines = ["## 🧹 Git 정리 (1시간마다)"]
    if r.deleted_remote:
        lines.append(f"- main 에 반영된 브랜치 {len(r.deleted_remote)}개 삭제 (GitHub): " + ", ".join(f"`{b[5:]}`" for b in r.deleted_remote))
    if r.deleted_local:
        lines.append(f"- 로컬 브랜치 {len(r.deleted_local)}개 삭제")
    if r.removed_worktrees:
        lines.append("- 남은 작업 복사본 정리: " + ", ".join(r.removed_worktrees))
    if r.main_synced:
        lines.append(f"- 로컬 main 을 GitHub main 에 맞춤 → `{r.main_synced}`")
    if r.main_note:
        lines.append(f"- ⚠️ {r.main_note}")
    if r.logs_removed:
        lines.append(f"- 오래된 로그 {r.logs_removed}개 삭제")
    lines.append("- 남은 작업 브랜치 (완료·반영 전이라 보존): " + (", ".join(f"`{b[5:]}`" for b in r.kept) or "없음"))
    if r.people:
        lines.append("- 사람 브랜치(건드리지 않음): " + ", ".join(f"`{b}`" for b in r.people))
    return "\n".join(lines)
