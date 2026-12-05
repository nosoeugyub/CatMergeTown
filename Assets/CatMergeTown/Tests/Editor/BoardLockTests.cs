using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-04 T-112: 보드 7x7 은 그대로, 아래 줄(locked_rows)을 잠그고 시작한다.
    /// 잠긴 칸에는 놓거나 옮길 수 없고, 바로 옆(상하좌우) 칸에서 머지하면 열린다 (머지 맨션·가십하버 방식).
    /// </summary>
    public class BoardLockTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [TestCase("V01")]
        [TestCase("V02")]
        public void Village_StartsWithBottomTwoRowsLocked_7x7(string village)
        {
            Assert.AreEqual(2, _db.GetVillage(village).LockedRows);
            var board = BoardSetup.CreateForVillage(_db, village);
            Assert.AreEqual(7, board.Width);
            Assert.AreEqual(7, board.Height);
            Assert.AreEqual(14, board.LockedCount, "아래 2줄");
            Assert.IsTrue(board.LockedCells().All(c => c.y >= 5));
            Assert.IsFalse(board.Pieces().Any(p => board.IsLocked(p.Key)), "생산기·시작 아이템은 열린 칸에");
            Assert.AreEqual(49 - 14 - board.Pieces().Count(), board.EmptyCount, "잠긴 칸은 빈칸으로 세지 않는다");
        }

        [Test]
        public void LockedCell_CannotPlaceOrMoveInto()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.Lock(V(0, 6)));
            Assert.IsFalse(board.IsEmpty(V(0, 6)));
            Assert.IsFalse(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 6)), "놓을 수 없다");
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 4));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(0, 4), V(0, 6)), "옮길 수 없다");
            Assert.IsNotNull(board.Get(V(0, 4)));
            Assert.IsTrue(board.TryFindNearestEmpty(V(0, 6), out var near));
            Assert.IsFalse(board.IsLocked(near), "가까운 빈칸 찾기는 잠긴 칸을 건너뛴다");
        }

        [Test]
        public void MergeNextToLockedCell_UnlocksOnlyNeighbors()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            BoardSetup.LockRows(board, 2);
            var opened = new System.Collections.Generic.List<Vector2Int>();
            board.CellUnlocked += opened.Add;
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(2, 4));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(2, 4), V(3, 4)));
            CollectionAssert.AreEqual(new[] { V(3, 5) }, opened, "머지한 칸 바로 아래 1칸만");
            Assert.IsFalse(board.IsLocked(V(3, 5)));
            Assert.IsTrue(board.IsLocked(V(3, 6)), "한 줄 더 아래는 그대로");
            Assert.AreEqual(13, board.LockedCount);

            // 열린 칸에서 다시 머지하면 그 아래도 열린다
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 5));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(4, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(4, 4), V(3, 5)));
            Assert.IsFalse(board.IsLocked(V(3, 6)));
            Assert.IsFalse(board.IsLocked(V(2, 5)));
            Assert.IsFalse(board.IsLocked(V(4, 5)));
        }

        [Test]
        public void UnlockedCells_SurviveSaveAndRestore()
        {
            var board = BoardSetup.CreateForVillage(_db, "V01");
            Assert.IsTrue(board.Unlock(V(0, 5)));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            Assert.AreEqual(13, restored.LockedCount);
            Assert.IsFalse(restored.IsLocked(V(0, 5)), "열린 칸 유지");
            Assert.IsTrue(restored.IsLocked(V(1, 5)));
        }

        [Test]
        public void OldSaveWithoutLocks_RestoresUnlocked()
        {
            var board = BoardSetup.CreateForVillage(_db, "V01");
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            save.GetVillage("V01").hasLocks = false; // 12-04 이전 저장본
            Assert.AreEqual(0, save.RestoreBoard(_db, "V01").LockedCount, "옛 저장본은 막지 않는다");
        }

        // ───────── 12-05 잠긴 칸 레벨디자인: 봉인 아이템 칸 + 안개 칸 ─────────

        [TestCase("V01", "A")]
        [TestCase("V02", "C")]
        public void Village_HasSealedItemCells_InLockedRows(string village, string chain)
        {
            var board = BoardSetup.CreateForVillage(_db, village);
            var sealedCells = board.SealedCells().ToList();
            Assert.AreEqual(5, sealedCells.Count, "봉인 아이템 칸 5개 (첫 줄 3 + 맨 아래 줄 2)");
            Assert.IsTrue(sealedCells.All(kv => kv.Key.y >= 5 && board.IsLocked(kv.Key)), "잠긴 줄 안");
            Assert.IsTrue(sealedCells.All(kv => kv.Value.ChainId == chain && kv.Value.Tier <= 3), "그 마을 체인 1~3단계");
            Assert.AreEqual(14, board.LockedCount, "나머지 9칸은 안개 칸");
        }

        [Test]
        public void SealedCell_OpensOnlyByMergingSameItem_AndOpensFogAround()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.Seal(V(1, 5), new ItemRef("A", 1)));
            Assert.IsTrue(board.Lock(V(0, 5)));
            Assert.IsTrue(board.Lock(V(1, 6)));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), V(1, 3));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(2, 3));

            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(1, 3), V(1, 5)), "다른 아이템은 못 연다");
            Assert.IsTrue(board.IsLocked(V(1, 5)));

            // 옆 칸 머지로는 봉인 칸이 열리지 않는다
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 4));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(0, 4), V(1, 4)));
            Assert.IsTrue(board.IsLocked(V(1, 5)), "봉인 칸은 옆 머지로 안 열림");

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(2, 3), V(1, 5)), "같은 아이템 → 머지");
            Assert.IsFalse(board.IsLocked(V(1, 5)));
            Assert.AreEqual(new ItemRef("A", 2), board.Get(V(1, 5)).Item, "한 단계 위 아이템이 그 칸에");
            Assert.IsNull(board.Get(V(2, 3)), "끌어온 아이템은 없어진다");
            Assert.IsFalse(board.IsLocked(V(0, 5)), "옆 안개 칸도 열림");
            Assert.IsFalse(board.IsLocked(V(1, 6)), "아래 안개 칸도 열림");
            Assert.IsFalse(board.TryGetKey(V(1, 5), out _));
        }

        [Test]
        public void SealedCells_SavedAndRestored()
        {
            var board = BoardSetup.CreateForVillage(_db, "V01");
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            CollectionAssert.AreEquivalent(board.SealedCells().ToList(), restored.SealedCells().ToList());
            Assert.AreEqual(board.LockedCount, restored.LockedCount);
        }

        [Test]
        public void LockedGeneratorMessage_NamesBuilding()
        {
            var homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            Assert.AreEqual("목공소를 복구하세요", homes.LockedGeneratorMessage("V01", "tool_box"));
            Assert.AreEqual("재봉소를 복구하세요", homes.LockedGeneratorMessage("V02", "yarn"));
            Assert.AreEqual("섬 홈에서 건물을 복구하세요", homes.LockedGeneratorMessage("V01", "nope"));
            Assert.AreEqual("을", KoreanJosa.EulReul("선장집"));
            Assert.AreEqual("을", KoreanJosa.EulReul("광장 우물"), "받침 ㄹ → 을");
            Assert.AreEqual("를", KoreanJosa.EulReul("빵집 모카네"), "받침 없음 → 를");
        }

        // ───────── 12-05 레벨 시트: 마을별 덮개·칸 색·열림 효과 ─────────

        [TestCase("V01", "01", "dust", 0)]
        [TestCase("V02", "02", "leaves", 2)]
        public void Village_HasThemedCoversColorsAndUnlockFx(string village, string digits, string fx, int colors)
        {
            var row = _db.GetVillage(village);
            Assert.AreEqual(fx, row.UnlockFx);
            Assert.AreEqual(colors, row.CellColors.Count, "칸 2색 (비면 기본 베이지)");
            foreach (bool sealedCell in new[] { true, false })
            {
                string key = BoardView.CoverKey(village, sealedCell);
                Assert.AreEqual($"cover_board_village{digits}_{(sealedCell ? "seal" : "fog")}", key);
                Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "CatMergeTown", "Art", "Backgrounds", key + ".png")), key + " 그림");
            }
        }

        [Test]
        public void V02_JamSealIsInFirstLockedRow_ForOrder2()
        {
            var keys = _db.GetVillage("V02").LockKeys;
            Assert.IsTrue(keys.Any(k => k.Y == 5 && k.Item.Equals(new ItemRef("C", 3))), "주문 2(사과 잼) 무렵 열 수 있게 잼 칸은 첫 잠긴 줄");
        }

        // ───────── 12-05 생산기 배치 레벨디자인 ─────────

        [TestCase("V01", "wheat_basket", 3, "tool_box", 6)]
        [TestCase("V02", "fruit_basket", 3, "yarn", 0)]
        public void Generators_SitOnStoreroomDoorRow_MainAboveSealedCell(string village, string main, int mainX, string locked, int lockedX)
        {
            var board = BoardSetup.CreateForVillage(_db, village);
            int doorRow = board.Height - _db.GetVillage(village).LockedRows - 1; // 열린 칸의 맨 아래 줄 = 창고 문 앞
            Assert.AreEqual(main, board.Get(V(mainX, doorRow))?.GenId, "주 생산기는 창고 문 앞 가운데");
            Assert.AreEqual(locked, board.Get(V(lockedX, doorRow))?.GenId, "잠긴 생산기는 같은 줄 구석 (가운데 머지 공간을 막지 않게)");
            Assert.IsTrue(board.TryGetKey(V(mainX, doorRow + 1), out _), "주 생산기 바로 아래가 회색 아이템 칸 → 처음 만든 아이템으로 바로 열 수 있다");
        }

        [Test]
        public void LockedGenerator_RePlacedAtItsDesignedCell()
        {
            var board = BoardSetup.CreateForVillage(_db, "V01");
            Assert.IsTrue(board.Remove(V(6, 4)) != null);
            Assert.IsTrue(BoardSetup.TryPlaceGenerator(board, "tool_box", out var cell, BoardSetup.LayoutCell(_db, "V01", "tool_box")));
            Assert.AreEqual(V(6, 4), cell);
        }
    }
}
