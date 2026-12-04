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
    }
}
