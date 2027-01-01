"""콘솔 기획 확정: 잘못된 작업 목록을 막고, 등록·일정·상태 변경이 그 게임에만 적용되는지. Drive 는 가짜."""
import dataclasses
import json
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from factory_bot import games, plans  # noqa: E402
from factory_bot.errors import InputError  # noqa: E402
from factory_bot.settings import DOC_KINDS, TEMPLATE_FILES, load_settings  # noqa: E402
from factory_bot.store import Store  # noqa: E402

STOCK = "주식용병단"


def t(key, deps=(), **kw):
    return {"key": key, "title": key, "track": "개발", "role": "r", "goal": "g", "done_criteria": ["c"], "depends_on": list(deps), **kw}


def plan(tasks, *keys):
    return {"tasks": tasks, "open_questions": ["질문"],
            "milestones": [{"id": f"M{i + 1}", "name": "n", "goal": "g", "due": "2027-01-31T23:59", "keys": list(k)} for i, k in enumerate(keys)]}


class PlansTest(unittest.IsolatedAsyncioTestCase):
    def test_validate(self):
        plans.validate(plan([t("A"), t("B", "A")], "A", "B"))
        for bad in (plan([t("A"), t("A")], "A"), plan([t("A")], ""), plan([t("A")], "A", "A"), plan([t("A", "Z")], "A"),
                    plan([t("A", "B"), t("B", "A")], "AB"), plan([t("A", "B"), t("B")], "A", "B"), plan([t("A", done_criteria=[])], "A")):
            with self.assertRaises(InputError):
                plans.validate(bad)

    async def test_confirm_and_task(self):
        with tempfile.TemporaryDirectory() as d:
            d = Path(d)
            s = dataclasses.replace(load_settings(), data_dir=d / "data")
            s.ai["games"]["list"][STOCK]["board"] = str(d / "board.md")
            for k in DOC_KINDS:
                (d / TEMPLATE_FILES[k]).write_text(f"{k} 내용", encoding="utf-8")
            (d / "p.json").write_text(json.dumps(plan([t("A"), t("B", "A", hold="값 미정")], "A", "B"), ensure_ascii=False), encoding="utf-8")
            drive = SimpleNamespace(
                game_folders=AsyncMock(return_value={"planning": "P", "baseline": "B"}),
                upsert_doc=AsyncMock(side_effect=lambda f, n, x: SimpleNamespace(id="id_" + n, name=n, link="l", version="1")),
                save_text=AsyncMock(return_value=SimpleNamespace(link="l")))
            with patch.object(plans, "create_drive", return_value=drive):
                self.assertEqual(await plans.confirm(s, STOCK, str(d), str(d / "p.json")), 0)
                with self.assertRaises(InputError):   # 두 번 확정하면 작업이 겹치므로 막는다
                    await plans.confirm(s, STOCK, str(d), str(d / "p.json"))
            store = Store(s.data_dir)
            self.assertEqual(store.task("T-002")["depends_on"], ["T-001"])
            self.assertEqual(store.task("T-002")["status"], "보류")
            self.assertEqual(len(games.GameView(s.ai, store, STOCK).schedule()["milestones"]), 2)
            self.assertFalse(games.GameView(s.ai, store, "CatMergeTown").state["tasks"])
            self.assertIn("값 미정", (d / "board.md").read_text(encoding="utf-8"))
            with self.assertRaises(InputError):       # 선행 작업이 안 끝났다
                await plans.task(s, STOCK, "T-002", "진행")
            with self.assertRaises(InputError):       # 다른 게임 작업은 못 바꾼다
                await plans.task(s, "CatMergeTown", "T-001", "완료")
            await plans.task(s, STOCK, "t-001", "완료")
            self.assertEqual(Store(s.data_dir).task("T-001")["status"], "완료")
            self.assertIn("| T-001 | 완료 |", (d / "board.md").read_text(encoding="utf-8"))
            self.assertIn("질문", (d / "board.md").read_text(encoding="utf-8"))

            # 추가 등록: 완료 기록은 남고, 번호와 선행·일정이 이어진다
            more = {"tasks": [t("C", ["T-001"], milestone="M1")], "changes": [{"id": "T-002", "depends_on": ["C"], "note": "순서 변경"}],
                    "due": {"M2": "2027-03-15T23:59"}}
            (d / "a.json").write_text(json.dumps(more, ensure_ascii=False), encoding="utf-8")
            with patch.object(plans, "create_drive", return_value=drive):
                await plans.add(s, STOCK, str(d), str(d / "a.json"))
                with self.assertRaises(InputError):   # 같은 파일을 두 번 등록
                    await plans.add(s, STOCK, str(d), str(d / "a.json"))
            store = Store(s.data_dir)
            self.assertEqual([store.task("T-001")["status"], store.task("T-002")["status"], store.task("T-003")["status"]], ["완료", "보류", "대기"])
            self.assertEqual(store.task("T-002")["depends_on"], ["T-003"])
            ms = games.GameView(s.ai, store, STOCK).schedule()["milestones"]
            self.assertEqual([ms[0]["task_ids"], ms[1]["due"]], [["T-001", "T-003"], "2027-03-15T23:59"])


if __name__ == "__main__":
    unittest.main()
