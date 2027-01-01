"""기획 문서 / 검토 기록 / 확정 버전 / 작업 상태 저장소.

data/state.json 하나에 저장하고(원자적 쓰기), 모든 변경은 data/audit.jsonl 에 한 줄씩 추가 기록한다.
확정 시점의 문서 원문은 data/snapshots/<문서>/v<번호>.md 로 보관한다.
"""
from __future__ import annotations

import asyncio
import json
import os
import re
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

TASK_STATUSES = ["대기", "진행", "검토", "완료", "보류"]


def now_iso() -> str:
    return datetime.now(timezone.utc).astimezone().isoformat(timespec="seconds")


def _safe_name(s: str) -> str:
    return re.sub(r"[^\w가-힣.-]+", "_", s)[:80]


class Store:
    def __init__(self, data_dir: Path) -> None:
        self.dir = data_dir
        self.dir.mkdir(parents=True, exist_ok=True)
        self.path = self.dir / "state.json"
        self.audit_path = self.dir / "audit.jsonl"
        self._lock = asyncio.Lock()
        self.state: dict[str, Any] = {"docs": {}, "tasks": {}, "counters": {"task": 0, "review": 0}}
        if self.path.exists():
            self.state = json.loads(self.path.read_text(encoding="utf-8"))
            self.state.setdefault("docs", {})
            self.state.setdefault("tasks", {})
            self.state.setdefault("counters", {"task": 0, "review": 0})

    # ── 내부 ──
    def _save(self) -> None:
        tmp = self.path.with_suffix(".tmp")
        tmp.write_text(json.dumps(self.state, ensure_ascii=False, indent=2), encoding="utf-8")
        os.replace(tmp, self.path)

    def _audit(self, event: str, **data: Any) -> None:
        with self.audit_path.open("a", encoding="utf-8") as f:
            f.write(json.dumps({"at": now_iso(), "event": event, **data}, ensure_ascii=False) + "\n")

    # ── 조회 ──
    def doc(self, doc_id: str) -> dict[str, Any] | None:
        return self.state["docs"].get(doc_id)

    def docs(self) -> list[dict[str, Any]]:
        return sorted(self.state["docs"].values(), key=lambda d: d.get("updated_at", ""), reverse=True)

    def tasks_for(self, doc_id: str, baseline_no: int | None = None) -> list[dict[str, Any]]:
        out = [t for t in self.state["tasks"].values() if t["doc_id"] == doc_id]
        if baseline_no is not None:
            out = [t for t in out if t["baseline_no"] == baseline_no]
        return sorted(out, key=lambda t: t["id"])

    def task(self, task_id: str) -> dict[str, Any] | None:
        return self.state["tasks"].get(task_id.upper())

    def games(self) -> list[str]:
        return sorted({d["game"] for d in self.state["docs"].values() if d.get("game")})

    def find_by_title(self, title: str, game: str | None = None) -> dict[str, Any] | None:
        """제출 파일 제목(확장자 제외)으로 기존 문서를 찾는다. Drive 에선 'A', 테스트 모드에선 'A.md' 로 저장된다. game 이 주어지면 같은 게임의 문서만."""
        for d in self.docs():
            if game and d.get("game") != game:
                continue
            if d["name"] in (title, f"{title}.md"):
                return d
        return None

    def find_by_thread(self, thread_id: int) -> dict[str, Any] | None:
        return next((d for d in self.state["docs"].values() if d.get("thread_id") == thread_id), None)

    def find_doc(self, query: str) -> dict[str, Any] | None:
        if query in self.state["docs"]:
            return self.state["docs"][query]
        hits = [d for d in self.state["docs"].values() if query in d["name"] or query in d.get("link", "")]
        return hits[0] if len(hits) == 1 else None

    # ── 변경 ──
    async def upsert_doc(self, *, doc_id: str, name: str, kind: str, link: str, game: str | None = None) -> dict[str, Any]:
        async with self._lock:
            d = self.state["docs"].setdefault(
                doc_id,
                {"doc_id": doc_id, "reviews": [], "baselines": [], "thread_id": None, "status": "등록", "created_at": now_iso()},
            )
            d.update(name=name, kind=kind, link=link, updated_at=now_iso())
            if game:
                d["game"] = game
            self._save()
            return d

    async def set_thread(self, doc_id: str, thread_id: int) -> None:
        async with self._lock:
            self.state["docs"][doc_id]["thread_id"] = thread_id
            self._save()

    async def set_status(self, doc_id: str, status: str) -> None:
        async with self._lock:
            d = self.state["docs"][doc_id]
            d["status"] = status
            d["updated_at"] = now_iso()
            self._save()
            self._audit("doc_status", doc_id=doc_id, status=status)

    def last_reviewed_text(self, doc_id: str) -> tuple[dict[str, Any], str] | None:
        """가장 최근 검토의 (기록, 검토 당시 문서 원문). 원문을 보관하기 전의 검토면 None."""
        d = self.state["docs"].get(doc_id) or {}
        for r in reversed(d.get("reviews", [])):
            snap = r.get("snapshot")
            if snap and (self.dir / snap).exists():
                return r, (self.dir / snap).read_text(encoding="utf-8")
        return None

    async def add_review(self, doc_id: str, record: dict[str, Any], *, content: str | None = None) -> dict[str, Any]:
        async with self._lock:
            self.state["counters"]["review"] += 1
            rid = f"R-{self.state['counters']['review']:03d}"
            record = {"review_id": rid, "at": now_iso(), **record}
            d = self.state["docs"][doc_id]
            if content is not None:  # 다음 '변경분 검토' 의 비교 기준으로 검토 당시 원문을 보관
                snap_dir = self.dir / "snapshots" / _safe_name(d["name"] + "_" + doc_id[-8:])
                snap_dir.mkdir(parents=True, exist_ok=True)
                (snap_dir / f"review_{rid}.md").write_text(content, encoding="utf-8")
                record["snapshot"] = (snap_dir / f"review_{rid}.md").relative_to(self.dir).as_posix()
            d["reviews"].append(record)
            d["status"] = "검토 완료"
            d["updated_at"] = now_iso()
            self._save()
            self._audit("review", doc_id=doc_id, **record)
            return record

    async def add_edit(self, doc_id: str, record: dict[str, Any]) -> dict[str, Any]:
        """채팅 요청(/기획수정)으로 반영한 수정 기록."""
        async with self._lock:
            d = self.state["docs"][doc_id]
            edits = d.setdefault("edits", [])
            record = {"edit_no": len(edits) + 1, "at": now_iso(), **record}
            edits.append(record)
            d["status"] = "수정 반영 (재검토 전)"
            d["updated_at"] = now_iso()
            self._save()
            self._audit("edit", doc_id=doc_id, **record)
            return record

    async def add_baseline(self, doc_id: str, *, content: str, record: dict[str, Any]) -> dict[str, Any]:
        async with self._lock:
            d = self.state["docs"][doc_id]
            no = len(d["baselines"]) + 1
            snap_dir = self.dir / "snapshots" / _safe_name(d["name"] + "_" + doc_id[-8:])
            snap_dir.mkdir(parents=True, exist_ok=True)
            snap = snap_dir / f"v{no}.md"
            snap.write_text(content, encoding="utf-8")
            record = {"baseline_no": no, "at": now_iso(), "snapshot": str(snap.relative_to(self.dir)), "task_ids": [], **record}
            d["baselines"].append(record)
            d["status"] = f"제작 기준 v{no} 확정"
            d["updated_at"] = now_iso()
            self._save()
            self._audit("baseline", doc_id=doc_id, **{k: v for k, v in record.items() if k != "task_ids"})
            return record

    async def add_tasks(self, doc_id: str, baseline_no: int, tasks: list[dict[str, Any]]) -> list[dict[str, Any]]:
        """tasks 의 depends_on 은 모델이 붙인 로컬 key. 여기서 전역 작업 ID(T-001...)로 바꾼다."""
        async with self._lock:
            key_to_id: dict[str, str] = {}
            for t in tasks:
                self.state["counters"]["task"] += 1
                key_to_id[str(t.get("key", ""))] = f"T-{self.state['counters']['task']:03d}"
            created = []
            for t in tasks:
                tid = key_to_id[str(t.get("key", ""))]
                deps = [key_to_id.get(str(k), str(k)) for k in t.get("depends_on", [])]
                rec = {
                    "id": tid,
                    "key": str(t.get("key", "")),
                    "doc_id": doc_id,
                    "baseline_no": baseline_no,
                    "title": t.get("title", ""),
                    "track": t.get("track", ""),
                    "role": t.get("role", ""),
                    "goal": t.get("goal", ""),
                    "inputs": list(t.get("inputs", [])),
                    "deliverables": list(t.get("deliverables", [])),
                    "done_criteria": list(t.get("done_criteria", [])),
                    "depends_on": deps,
                    "status": "대기",
                    "history": [{"at": now_iso(), "status": "대기", "by": "bot"}],
                }
                self.state["tasks"][tid] = rec
                created.append(rec)
            d = self.state["docs"][doc_id]
            d["baselines"][baseline_no - 1]["task_ids"] = [t["id"] for t in created]
            d["status"] = f"제작 중 (기준 v{baseline_no})"
            self._save()
            self._audit("tasks_created", doc_id=doc_id, baseline_no=baseline_no, task_ids=[t["id"] for t in created])
            return created

    async def update_baseline(self, doc_id: str, baseline_no: int, **fields: Any) -> None:
        async with self._lock:
            self.state["docs"][doc_id]["baselines"][baseline_no - 1].update(fields)
            if "status" in fields:
                self.state["docs"][doc_id]["status"] = fields["status"]
            self._save()
            self._audit("baseline_update", doc_id=doc_id, baseline_no=baseline_no, **fields)

    # ── 일정 ──
    def schedule(self, game: str = "") -> dict[str, Any]:
        """게임별 일정. 비우면 기본 게임 (games.GameView 가 이름을 넣는다)."""
        return (self.state.get("schedules", {}).get(game) if game else self.state.get("schedule")) or {}

    async def set_schedule(self, schedule: dict[str, Any], game: str = "") -> None:
        async with self._lock:
            if game:
                self.state.setdefault("schedules", {})[game] = schedule
            else:
                self.state["schedule"] = schedule
            self._save()
            self._audit("schedule", game=game, milestones=[m.get("id") for m in schedule.get("milestones", [])])

    async def add_extra_tasks(self, doc_id: str, baseline_no: int, tasks: list[dict[str, Any]], source: str) -> list[dict[str, Any]]:
        """확정 이후 추가 일감(/일정추가)을 같은 제작 기준에 덧붙인다. depends_on 은 로컬 key 또는 기존 T-ID."""
        async with self._lock:
            key_to_id: dict[str, str] = {}
            for t in tasks:
                self.state["counters"]["task"] += 1
                key_to_id[str(t.get("key", ""))] = f"T-{self.state['counters']['task']:03d}"
            created = []
            for t in tasks:
                tid = key_to_id[str(t.get("key", ""))]
                deps = [key_to_id.get(str(k), str(k).upper()) for k in t.get("depends_on", [])]
                rec = {
                    "id": tid, "key": str(t.get("key", "")), "doc_id": doc_id, "baseline_no": baseline_no,
                    "title": t.get("title", ""), "track": t.get("track", "개발"), "role": t.get("role", ""),
                    "goal": t.get("goal", ""), "inputs": list(t.get("inputs", [])), "deliverables": list(t.get("deliverables", [])),
                    "done_criteria": list(t.get("done_criteria", [])), "depends_on": deps, "status": "대기", "source": source,
                    "history": [{"at": now_iso(), "status": "대기", "by": "일정 AI"}],
                }
                self.state["tasks"][tid] = rec
                created.append(rec)
            self.state["docs"][doc_id]["baselines"][baseline_no - 1].setdefault("task_ids", []).extend(t["id"] for t in created)
            self._save()
            self._audit("tasks_added", doc_id=doc_id, source=source, task_ids=[t["id"] for t in created])
            return created

    async def update_task_dev(self, task_id: str, **fields: Any) -> dict[str, Any]:
        """개발 파이프라인 상태(브랜치, worktree, 스레드, 실행 기록)를 task['dev'] 에 저장."""
        async with self._lock:
            t = self.state["tasks"][task_id.upper()]
            dev = t.setdefault("dev", {"runs": []})
            run = fields.pop("add_run", None)
            dev.update(fields)
            if run:
                dev["runs"].append({"at": now_iso(), **run})
            self._save()
            self._audit("task_dev", task_id=t["id"], **{k: v for k, v in fields.items()}, run=run)
            return t

    async def update_task_status(self, task_id: str, status: str, by: str, note: str = "") -> dict[str, Any]:
        async with self._lock:
            t = self.state["tasks"][task_id.upper()]
            t["status"] = status
            t["history"].append({"at": now_iso(), "status": status, "by": by, "note": note})
            self._save()
            self._audit("task_status", task_id=t["id"], status=status, by=by, note=note)
            return t
