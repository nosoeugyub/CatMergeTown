"""Discord 없이 도는 ship: 순서, 게임 선택, 실패하면 업로드하지 않는지. 젠킨스·Drive·Unity 는 가짜."""
import dataclasses
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import AsyncMock, patch

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import httpx  # noqa: E402

from factory_bot import build, console, qa  # noqa: E402
from factory_bot.errors import NotConfiguredError  # noqa: E402
from factory_bot.settings import load_settings  # noqa: E402

STOCK = "주식용병단"


class ConsoleTest(unittest.IsolatedAsyncioTestCase):
    async def ship(self, result):
        drive = SimpleNamespace(game_folders=AsyncMock(return_value={"root": "R"}),
                                upload_path=AsyncMock(return_value=SimpleNamespace(link="https://link")))
        params = {k: "" for k in ("GIT_BRANCH", "FLAVOR", "FORMAT", "COPY_TO")}
        r = build.BuildResult(1, "u/", result, artifacts=["a.apk"], params=params)
        ok = qa.QaResult(tests_total=1, fullplay_done=True)
        with tempfile.TemporaryDirectory() as d, \
                patch.object(console, "create_drive", return_value=drive), \
                patch.object(build, "ensure_running", AsyncMock()), patch.object(build, "setup_job", AsyncMock()) as job, \
                patch.object(build, "run_build", AsyncMock(return_value=r)), \
                patch.object(build, "local_artifact", AsyncMock(return_value=Path("a.apk"))), \
                patch.object(qa, "run_all", AsyncMock(return_value=ok)) as check, \
                patch.object(qa, "contact_sheets", return_value=[]):
            code = await console.run(dataclasses.replace(load_settings(), data_dir=Path(d)), "ship", STOCK)
        return code, drive, job, check

    async def test_success(self):
        code, drive, job, check = await self.ship("SUCCESS")
        self.assertEqual(code, 0)
        drive.game_folders.assert_awaited_with(STOCK)
        self.assertEqual(drive.upload_path.await_args.args[:2], ("R", "빌드/AOS"))
        self.assertEqual(job.await_args.args[0].job, "StockMercenaries-AOS")
        check.assert_awaited_once()

    async def test_build_failure_stops(self):
        code, drive, _, check = await self.ship("FAILURE")
        self.assertEqual(code, 1)
        drive.upload_path.assert_not_awaited()
        check.assert_not_awaited()

    async def test_waits_while_jenkins_restarts(self):
        ok = httpx.Response(200, json={"result": "SUCCESS"})
        c = SimpleNamespace(get=AsyncMock(side_effect=[httpx.ConnectError("꺼짐"), httpx.Response(503), ok]))
        self.assertIs(await build._get_patiently(c, "/x", every=0), ok)
        c = SimpleNamespace(get=AsyncMock(side_effect=httpx.ConnectError("꺼짐")))
        with self.assertRaises(httpx.ConnectError):
            await build._get_patiently(c, "/x", wait_sec=0, every=0)

    async def test_no_login_stops_before_build(self):
        with patch.object(console, "create_drive", side_effect=NotConfiguredError("x")), \
                patch.object(build, "run_build", AsyncMock()) as b:
            with self.assertRaises(NotConfiguredError):
                await console.run(load_settings(), "ship", STOCK)
            b.assert_not_awaited()


if __name__ == "__main__":
    unittest.main()
