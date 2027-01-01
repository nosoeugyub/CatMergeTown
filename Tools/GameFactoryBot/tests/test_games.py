"""공장 하나로 여러 게임을 만들 때 서로 섞이지 않는지 확인. 키·네트워크·AI 없이 돈다.

  python -m unittest discover -s tests
"""
import asyncio
import copy
import dataclasses
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from factory_bot import build, devpipe, games, knowledge, qa, schedule  # noqa: E402
from factory_bot.discord_bot import FactoryBot  # noqa: E402
from factory_bot.errors import InputError, NotConfiguredError  # noqa: E402
from factory_bot.settings import BOT_ROOT, load_settings  # noqa: E402
from factory_bot.store import Store  # noqa: E402
from factory_bot.usage import set_job  # noqa: E402

CMT, STOCK = "CatMergeTown", "주식용병단"


class GamesTest(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        self.dir = tempfile.TemporaryDirectory()
        s = load_settings()
        ai = copy.deepcopy(s.ai)
        ai["games"]["list"][STOCK]["dev"]["github_url"] = "https://example.test/stock"
        ai["games"]["list"][STOCK]["build"]["git_url"] = "https://example.test/stock.git"
        self.s = dataclasses.replace(s, ai=ai, data_dir=Path(self.dir.name), test_mode=True, openai_api_key="", anthropic_api_key="")
        self.ai = ai
        self.store = Store(self.s.data_dir)
        self.bot = FactoryBot(self.s, self.store, None, None)

    async def asyncTearDown(self):
        await self.bot.close()
        self.dir.cleanup()

    async def add(self, game, doc="d1", n=2):
        await self.store.upsert_doc(doc_id=doc, name=f"{game}_메커닉", kind="메커닉", link="", game=game)
        await self.store.add_baseline(doc, content=f"{game} {doc} 기준", record={})
        return await self.store.add_tasks(doc, 1, [{"key": str(i), "title": f"{game}{i}", "track": "개발"} for i in range(n)])

    def test_names(self):
        self.assertEqual(games.find(self.ai, None), CMT)
        self.assertEqual(games.find(self.ai, "주식 용병단"), STOCK)
        self.assertEqual(games.find(self.ai, "stockmercenaries"), STOCK)
        with self.assertRaises(InputError):
            games.config(self.ai, "없는게임")

    def test_stock_never_inherits_cmt(self):
        """주식용병단 설정 어디에도 모카 저장소·경로·작업 이름이 나오지 않는다."""
        c = games.config(self.ai, STOCK, "dev")
        b = build.load_config(games.config(self.ai, STOCK, "build"), BOT_ROOT, self.s.data_dir)
        text = repr(c["dev"]) + repr(b.values) + repr(c["qa"]) + repr(c["knowledge"]) + repr(c["art_feedback"])
        self.assertNotIn("catmerge", text.lower())
        self.assertIn(">StockMercenaries<", build.job_xml(b).replace("defaultValue", ""))

    def test_missing_repo_stops(self):
        self.ai["games"]["list"][STOCK]["dev"]["github_url"] = ""
        with self.assertRaises(NotConfiguredError):
            games.config(self.ai, STOCK, "dev")
        self.ai["games"]["list"]["새게임X"] = {}
        for need in ("dev", "build", "qa"):
            with self.assertRaises(NotConfiguredError):
                games.config(self.ai, "새게임X", need)

    def test_build_overrides_separate(self):
        cmt, stock = games.config(self.ai, CMT), games.config(self.ai, STOCK)
        build.save_overrides(stock, self.s.data_dir, {"git_branch": "test"})
        self.assertEqual(build.load_config(stock, BOT_ROOT, self.s.data_dir).git_branch, "test")
        self.assertEqual(build.load_config(cmt, BOT_ROOT, self.s.data_dir).git_branch, "main")

    async def test_tasks_and_prompt_use_own_game(self):
        a, b = await self.add(CMT, "d1"), await self.add(STOCK, "d2")
        for t, game, root in ((a[0], CMT, "Assets/CatMergeTown"), (b[0], STOCK, "Assets/StockMercenaries")):
            self.assertEqual(self.bot._task_game(t), game)
            ai = self.bot._ai_for(game, "dev")
            cfg = devpipe.DevConfig(Path("."), Path("."), "", "", "", ai["dev"]["code_root"], game=game)
            p = self.bot._dev_prompt(cfg, t, "")
            self.assertIn(root, p)
            self.assertNotRegex(p, r"\{(game|code_root|tests_dir|knowhow|spec)")
        self.assertNotIn("머지 보드", p)
        self.assertNotIn("CatMergeTown(", p)

    async def test_schedule_and_spec_separate(self):
        a, b = await self.add(CMT, "d1"), await self.add(STOCK, "d2")
        await self.add(STOCK, "d3", 0)
        cv, sv = self.bot._view(None), self.bot._view("주식 용병단")
        self.assertEqual(set(sv.state["tasks"]), {t["id"] for t in b})
        ms = lambda ts: {"milestones": [{"id": "M1", "name": "n", "goal": "g", "task_ids": [t["id"] for t in ts]}]}  # noqa: E731
        await cv.set_schedule(ms(a))
        await sv.set_schedule(ms(b))
        self.assertEqual(self.store.state["schedule"], ms(a))     # 기존 일정 자리를 그대로 쓴다
        self.assertIn(STOCK, schedule.report(sv))
        self.assertNotIn(b[0]["id"], schedule.report(cv))
        spec = self.bot._bundle_spec(STOCK).read_text(encoding="utf-8")
        self.assertIn("d2 기준", spec)
        self.assertIn("d3 기준", spec)
        self.assertNotIn(CMT, spec)
        self.assertEqual(len(self.bot._ready_tasks()), 4)
        self.ai["games"]["list"][STOCK]["dev"]["github_url"] = ""   # 저장소 없는 게임은 자동 진행에서 빠진다
        self.assertEqual(len(self.bot._ready_tasks()), 2)

    async def test_knowledge(self):
        async def ask(doc, text):
            set_job("기획검토", doc)
            return knowledge.for_role(self.s, "reviewer", text)
        stock = await asyncio.create_task(ask("주식용병단_컨셉", "CatMergeTown 에서 배운 것"))
        self.assertIn("신작", stock)
        self.assertNotIn("지금 게임 데이터", stock)
        cmt = await asyncio.create_task(ask("CatMergeTown_컨셉", "CatMergeTown 마을"))
        self.assertIn("지금 게임 데이터", cmt)

    async def test_art_hold(self):
        self.bot._check_art(STOCK)                                # 지금은 보류가 없다
        self.ai["games"]["list"][STOCK]["hold"] = {"art": "보류"}
        self.bot._check_art(None)
        with self.assertRaises(InputError):
            self.bot._check_art(STOCK)

    async def test_commands_take_game(self):
        for name in ("빌드", "점검", "빌드설정", "일정", "일정생성", "일정추가", "아트반영", "아트피드백", "반영", "기획업데이트"):
            cmd = self.bot.tree.get_command(name) or next(c for c in self.bot.tree.get_commands(guild=None) if c.name == name)
            self.assertIn("게임", [p.display_name for p in cmd.parameters], name)

    def test_player_qa_only_for_stock(self):
        self.assertTrue(qa.load_config(games.config(self.ai, STOCK, "qa"), BOT_ROOT).player)
        self.assertFalse(qa.load_config(games.config(self.ai, CMT, "qa"), BOT_ROOT).player)


if __name__ == "__main__":
    unittest.main()
