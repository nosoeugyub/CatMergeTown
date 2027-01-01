"""Discord·AI 키 없이 기획 확정 → T-번호 작업 → 일정을 공장에 등록하고 작업 목록 파일을 만든다.

작업 분해는 사람이나 Claude Code 가 JSON 으로 만든다 (양식은 config/prompts/task_planner.md 에
"hold": "보류 사유" 와 "milestones": [{"id","name","goal","due","keys"}] 를 더한 것).
"""
from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from . import games, schedule
from .drive import create_drive
from .drive.base import DriveDoc
from .errors import InputError
from .pipeline import format_task
from .settings import DOC_KINDS, TEMPLATE_FILES, Settings
from .store import Store, now_iso

STATUSES = ("대기", "진행", "검토", "완료", "보류")


def validate(plan: dict[str, Any]) -> None:
    """등록 전에 걸러낸다: 중복·빈 완료 조건·없는 선행·순환·일정에서 빠지거나 겹친 작업·선행보다 앞선 마일스톤."""
    tasks = {t["key"]: t for t in plan["tasks"]}
    bad = [] if len(tasks) == len(plan["tasks"]) else ["작업 key 가 겹칩니다"]
    place = [(k, i) for i, m in enumerate(plan["milestones"]) for k in m["keys"]]
    at = dict(place)
    if sorted(k for k, _ in place) != sorted(tasks):
        bad.append("마일스톤에 빠졌거나 두 번 들어간 작업이 있습니다: " + ", ".join(sorted(set(tasks) ^ set(at))))
    for k, t in tasks.items():
        if not t.get("done_criteria"):
            bad.append(f"{k}: 완료 조건 없음")
        if t.get("track") not in ("개발", "아트"):
            bad.append(f"{k}: 트랙은 개발 또는 아트")
        for d in t.get("depends_on", []):
            if d not in tasks:
                bad.append(f"{k}: 없는 선행 작업 {d}")
            elif at.get(d, 0) > at.get(k, 0):
                bad.append(f"{k}: 선행 작업 {d} 가 더 뒤 마일스톤에 있음")
    left = {k: set(t.get("depends_on", [])) & set(tasks) for k, t in tasks.items()}
    while free := [k for k, d in left.items() if not d]:
        left = {k: d - set(free) for k, d in left.items() if k not in free}
    if left:
        bad.append("선행 관계가 순환합니다: " + ", ".join(sorted(left)))
    if bad:
        raise InputError("작업 목록을 등록할 수 없습니다.", "\n".join(bad))


def board(store: Any, questions: list[str] | None = None) -> str:
    """사람이 읽는 작업 목록. 일정표 + 마일스톤별 작업."""
    out = [f"# {store.game} 작업 목록", f"> 공장이 만든 파일입니다. 직접 고치지 마세요. 갱신: {now_iso()[:16].replace('T', ' ')}", "", schedule.report(store)]
    for m in store.schedule().get("milestones", []):
        out += ["", f"## {m['id']} {m['name']}", "", "| 번호 | 상태 | 담당 | 작업 | 먼저 할 것 |", "|---|---|---|---|---|"]
        ts = [store.task(i) for i in m["task_ids"]]
        out += [f"| {t['id']} | {t['status']} | {t['role']} | {t['title']} | {', '.join(t['depends_on']) or '-'} |" for t in ts]
        for t in ts:
            note = t["history"][-1].get("note")
            out += ["", format_task(t).rstrip()] + ([f"- 비고: {note}"] if note else [])
    if questions:
        out += ["", "## 정해야 할 것", ""] + [f"- {q}" for q in questions]
    return "\n".join(out) + "\n"


def write_board(settings: Settings, store: Store, game: str) -> Path | None:
    """games.yaml 의 board 경로에 작업 목록을 다시 쓴다."""
    path = (settings.ai["games"]["list"][game] or {}).get("board")
    if not path:
        return None
    docs = [d for d in store.docs() if d.get("game") == game and d["baselines"]]
    questions = next((d["baselines"][-1]["open_questions"] for d in docs if d["baselines"][-1].get("open_questions")), None)
    Path(path).write_text(board(games.GameView(settings.ai, store, game), questions), encoding="utf-8")
    return Path(path)


async def confirm(settings: Settings, game: str, doc_dir: str, plan_file: str) -> int:
    """기획서 5종을 Drive 에 올려 제작 기준으로 확정하고 작업·일정을 등록한다."""
    game = games.canonical(settings.ai, game)
    plan = json.loads(Path(plan_file).read_text(encoding="utf-8"))
    validate(plan)
    texts = {k: (Path(doc_dir) / TEMPLATE_FILES[k]).read_text(encoding="utf-8") for k in DOC_KINDS}
    store = Store(settings.data_dir)
    if games.GameView(settings.ai, store, game).state["tasks"]:
        raise InputError(f"`{game}` 은(는) 이미 작업이 등록돼 있습니다.", "두 번 확정하면 작업이 겹칩니다. 추가 일감은 따로 등록하세요.")
    drive = create_drive(settings)
    folders = await drive.game_folders(game)
    docs: dict[str, DriveDoc] = {}
    for k, text in texts.items():   # 등록은 모두 올라간 뒤에 한다 (도중에 끊겨도 반쯤 등록되지 않게)
        docs[k] = await drive.upsert_doc(folders["planning"], f"{game}_{k}", text)
    for k, d in docs.items():
        await store.upsert_doc(doc_id=d.id, name=d.name, kind=k, link=d.link, game=game)
        extra = {"open_questions": plan.get("open_questions", [])} if k == "볼륨" else {}
        await store.add_baseline(d.id, content=texts[k], record={"by": "콘솔", "drive_version": d.version, **extra})
    vol = docs["볼륨"].id   # 마일스톤이 있는 볼륨 기획서에 작업을 붙인다
    ids = {t["key"]: t["id"] for t in await store.add_tasks(vol, 1, plan["tasks"])}
    for t in plan["tasks"]:
        if t.get("hold"):
            await store.update_task_status(ids[t["key"]], "보류", "콘솔", t["hold"])
    await games.GameView(settings.ai, store, game).set_schedule({
        "milestones": [{"id": m["id"], "name": m["name"], "goal": m["goal"], "due": m["due"], "task_ids": [ids[k] for k in m["keys"]]}
                       for m in plan["milestones"]], "notes": plan.get("notes", []), "created_at": now_iso()})
    path = write_board(settings, store, game)
    if path:
        saved = await drive.save_text(folders["baseline"], f"{game}_작업목록_v1.md", path.read_text(encoding="utf-8"))
        print(f"📁 {saved.link}")
    print(f"✅ 기획서 {len(docs)}종 확정 · 작업 {len(ids)}개 등록 · {path or ''}")
    return 0


async def task(settings: Settings, game: str, task_id: str = "", status: str = "", note: str = "") -> int:
    """task → 일정 보기 / task T-001 → 작업 보기 / task T-001 완료 [비고] → 상태 변경."""
    game = games.canonical(settings.ai, game)
    store = Store(settings.data_dir)
    view = games.GameView(settings.ai, store, game)
    if not task_id:
        print(schedule.report(view))
        return 0
    t = view.state["tasks"].get(task_id.upper())
    if not t:
        raise InputError(f"`{game}` 에 `{task_id}` 작업이 없습니다.")
    if status:
        if status not in STATUSES:
            raise InputError(f"상태는 {' / '.join(STATUSES)} 중 하나입니다.")
        if status in ("진행", "완료"):
            wait = [d for d in t["depends_on"] if (store.task(d) or {}).get("status") != "완료"]
            if wait:
                raise InputError(f"먼저 끝낼 작업이 있습니다: {', '.join(wait)}")
        t = await store.update_task_status(t["id"], status, "콘솔", note)
        write_board(settings, store, game)
    print(format_task(t))
    return 0
