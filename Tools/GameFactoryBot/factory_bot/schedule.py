"""📅 일정 관리 AI: 작업 → 마일스톤·목표 시각, 진행률·예상 완료 보고, 일정 기반 우선순위, 일감 추가.
AI 는 Claude Code CLI(요금제)로 돌려 API 크레딧을 쓰지 않는다.
"""
from __future__ import annotations

import json
import re
from datetime import datetime, timedelta
from pathlib import Path
from typing import Any

from . import devpipe
from .ai.base import parse_json_object
from .settings import CONFIG_DIR
from .store import Store, now_iso

DEFAULT_AVG_MIN = 15
WORK_HOURS = 10


def _dt(s: str) -> datetime | None:
    try:
        d = datetime.fromisoformat(s)
        return d if d.tzinfo else d.astimezone()
    except (TypeError, ValueError):
        return None


def avg_minutes(store: Store) -> float:
    """완료된 개발 작업의 '진행 시작 → 완료' 평균 (분)."""
    mins = []
    for t in store.state["tasks"].values():
        if t["track"] != "개발" or t["status"] != "완료":
            continue
        starts = [_dt(h["at"]) for h in t["history"] if h["status"] == "진행"]
        ends = [_dt(h["at"]) for h in t["history"] if h["status"] == "완료"]
        if starts and ends and starts[0] and ends[-1]:
            mins.append((ends[-1] - starts[0]).total_seconds() / 60)
    return round(sum(mins) / len(mins), 1) if mins else DEFAULT_AVG_MIN


def task_lines(store: Store) -> str:
    out = []
    for t in sorted(store.state["tasks"].values(), key=lambda x: int(x["id"][2:])):
        out.append(f"- {t['id']} · {t['track']} · {t['status']} · 선행 {','.join(t.get('depends_on', [])) or '-'} · {t['title']}")
    return "\n".join(out)


def _fill(tpl: str, **kw: str) -> str:
    for k, v in kw.items():
        tpl = tpl.replace("{" + k + "}", v)
    return tpl


async def generate(store: Store, cfg: devpipe.DevConfig, spec_path: Path, notify, extra: str = "") -> dict[str, Any]:
    old = store.schedule()
    if old.get("milestones"):
        extra += "\n## 기존 일정\n" + "\n".join(f"- {m['id']} {m['name']} (due {m.get('due')}): {', '.join(m['task_ids'])}" for m in old["milestones"])
    prompt = _fill(
        (CONFIG_DIR / "prompts" / "scheduler.md").read_text(encoding="utf-8"),
        now=now_iso()[:16], avg_min=str(avg_minutes(store)), work_hours=str(WORK_HOURS),
        spec_path=str(spec_path), extra=extra, tasks=task_lines(store),
    )
    res = await devpipe.run_agent_waiting(cfg, cfg.repo, prompt, notify, add_dirs=[spec_path.parent], readonly=True)
    data = parse_json_object(res.text, "일정 AI")
    known = set(store.state["tasks"])
    ms = []
    for m in data.get("milestones", []):
        ids = [i for i in m.get("task_ids", []) if i in known]
        if ids:
            ms.append({"id": m.get("id") or f"M{len(ms) + 1}", "name": m.get("name", ""), "goal": m.get("goal", ""),
                       "task_ids": ids, "due": m.get("due", "")})
    placed = {i for m in ms for i in m["task_ids"]}
    missing = sorted(known - placed, key=lambda x: int(x[2:]))
    if missing and ms:
        ms[-1]["task_ids"] += missing
    sched = {"milestones": ms, "notes": [str(n) for n in data.get("notes", [])][:3], "created_at": now_iso(),
             "avg_min": avg_minutes(store), "reported": old.get("reported", {})}
    await store.set_schedule(sched)
    return sched


def milestone_of(store: Store, task_id: str) -> int:
    for i, m in enumerate(store.schedule().get("milestones", [])):
        if task_id in m["task_ids"]:
            return i
    return 99


def progress(store: Store, m: dict[str, Any]) -> tuple[int, int, int]:
    tasks = [store.task(i) for i in m["task_ids"] if store.task(i)]
    done = sum(1 for t in tasks if t["status"] == "완료")
    dev_left = sum(1 for t in tasks if t["status"] != "완료" and t["track"] == "개발")
    return done, len(tasks), dev_left


def report(store: Store) -> str:
    s = store.schedule()
    if not s.get("milestones"):
        return "아직 일정이 없습니다. `/일정생성` 으로 만드세요."
    avg = avg_minutes(store)
    now = datetime.now().astimezone()
    eta = now
    lines = [f"## 📅 {getattr(store, "game", "CatMergeTown")} 일정 (작업 1개 평균 {avg}분 · 하루 작업 {WORK_HOURS}시간 가정)", "| 마일스톤 | 진행 | 목표 | 예상 완료 | |", "|---|---|---|---|---|"]
    for m in s["milestones"]:
        done, total, dev_left = progress(store, m)
        day_minutes = WORK_HOURS * 60
        need = dev_left * avg
        days, rem = divmod(need, day_minutes)
        eta = eta + timedelta(days=days, minutes=rem) if need else eta
        due = _dt(m.get("due", ""))
        if done == total:
            mark = "✅"
        elif due and eta > due + timedelta(hours=2):
            mark = "🔴 지연"
        elif due and eta > due:
            mark = "🟡 빠듯"
        else:
            mark = "🟢"
        bar = "█" * round(done / total * 8) + "░" * (8 - round(done / total * 8)) if total else ""
        lines.append(f"| **{m['id']} {m['name']}** | {bar} {done}/{total} | {m.get('due', '')[5:16].replace('T', ' ')} | "
                     f"{'완료' if done == total else eta.strftime('%m-%d %H:%M')} | {mark} |")
    cur = next((m for m in s["milestones"] if progress(store, m)[0] < progress(store, m)[1]), None)
    if cur:
        lines.append(f"\n**지금 마일스톤 {cur['id']}** — {cur['goal']}")
        left = [store.task(i) for i in cur["task_ids"] if store.task(i) and store.task(i)["status"] != "완료"]
        lines.append("남은 작업: " + ", ".join(f"{t['id']}({t['status']})" for t in left[:12]))
    if s.get("notes"):
        lines.append("\n⚠️ " + " / ".join(s["notes"]))
    return "\n".join(lines)


async def plan_work(store: Store, cfg: devpipe.DevConfig, spec_path: Path, request: str, due: str, notify) -> dict[str, Any]:
    prompt = _fill(
        (CONFIG_DIR / "prompts" / "work_planner.md").read_text(encoding="utf-8"),
        request=request, due=due or "미지정", spec_path=str(spec_path), tasks=task_lines(store),
        knowledge_dir=str(CONFIG_DIR / "knowledge"),
    )
    res = await devpipe.run_agent_waiting(cfg, cfg.repo, prompt, notify, add_dirs=[spec_path.parent, CONFIG_DIR / "knowledge"], readonly=True)
    return parse_json_object(res.text, "일감 분해 AI")


async def attach_to_schedule(store: Store, created: list[dict[str, Any]], plan: dict[str, Any], due: str) -> str:
    s = store.schedule() or {"milestones": [], "notes": [], "created_at": now_iso()}
    ids = [t["id"] for t in created]
    want = (plan.get("milestone") or {})
    target = next((m for m in s["milestones"] if m["id"] == want.get("use_existing")), None)
    if target is None:
        mid = f"M{len(s['milestones']) + 1}"
        target = {"id": mid, "name": want.get("name") or "추가 일감", "goal": want.get("goal") or "", "task_ids": [], "due": due or ""}
        s["milestones"].append(target)
    target["task_ids"] += ids
    if due and (not target.get("due") or due < target["due"]):
        target["due"] = due
    await store.set_schedule(s)
    return target["id"]


def parse_due(text: str) -> str:
    """'12/5', '12-05 18:00', '2026-12-05' 등을 ISO 로. 못 읽으면 빈 문자열."""
    if not text:
        return ""
    now = datetime.now().astimezone()
    m = re.search(r"(?:(\d{4})[-/.])?(\d{1,2})[-/.](\d{1,2})(?:\s+(\d{1,2}):(\d{2}))?", text)
    if not m:
        return ""
    y = int(m.group(1) or now.year)
    d = datetime(y, int(m.group(2)), int(m.group(3)), int(m.group(4) or 18), int(m.group(5) or 0)).astimezone()
    if not m.group(1) and d < now - timedelta(days=1):
        d = d.replace(year=y + 1)
    return d.isoformat(timespec="minutes")[:16]


def to_json(sched: dict[str, Any]) -> str:
    return json.dumps(sched, ensure_ascii=False, indent=2)
