using System.Collections.Generic;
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
    /// 12-10 안개 칸 속 아이템 (가십하버식, start_board.csv fog_items): 안개 칸 안에 아이템을 숨겨 두고,
    /// 옆에서 머지해 칸이 열리면 그 아이템이 나온다. V01 은 V02 주문 체인 사과·실 (봇 실측: V01 시간 그대로, V02 단축).
    /// </summary>
    public class FogItemTests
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
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void StartBoard_AllFogCellsHideNonV01OrderItems()
        {
            // 12-10 가십하버식 (BoardModelConfig: 상자 60칸 모두 무언가 들어 있음): 안개 28칸 모두 채운다.
            // 테두리 12칸 = V02 사과·실 예고 · 안쪽 10칸 = V01 밀·판자 재료(묶인 채 나옴) · 6칸 = 코인·에너지 조각.
            var fog = _db.StartBoard.FogItems;
            Assert.AreEqual(28, fog.Count);
            Assert.AreEqual(8, _db.StartBoard.FogBound.Count, "안쪽 재료 대부분은 묶인 채 나온다 (봇: 10칸이면 V02 보통 15분 넘음)");
            Assert.AreEqual(6, fog.Count(f => BoardRewards.IsReward(f.Item)), "코인·에너지 조각");
            CollectionAssert.IsSubsetOf(fog.Select(f => V(f.X, f.Y)), _db.StartBoard.LockedCells, "안개 칸에만");
            Assert.AreEqual(fog.Count, fog.Select(f => V(f.X, f.Y)).Distinct().Count(), "칸마다 1개");
            Assert.AreEqual(12, fog.Count(f => f.Item.ChainId == "C" || f.Item.ChainId == "D"), "V02 예고는 테두리 12칸");
            Assert.IsTrue(fog.Where(f => f.Item.ChainId == "A" || f.Item.ChainId == "B").All(f => f.Item.Tier <= 2), "V01 재료는 낮은 단계");

            var issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(_db, issues);
            CollectionAssert.IsEmpty(issues, string.Join(";", issues));
            Assert.AreEqual(fog.Count, board.HiddenCount);
        }

        [Test]
        public void MergeNextToFogCell_RevealsHiddenItem()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.Lock(V(0, 6)));
            Assert.IsTrue(board.Hide(V(0, 6), new ItemRef("C", 1)));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 5));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 5));
            var opened = new List<Vector2Int>();
            board.CellUnlocked += opened.Add;

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(1, 5), V(0, 5)));

            CollectionAssert.Contains(opened, V(0, 6));
            Assert.IsFalse(board.IsLocked(V(0, 6)));
            var revealed = board.Get(V(0, 6));
            Assert.IsNotNull(revealed, "열린 칸에 숨긴 아이템이 나온다");
            Assert.IsTrue(revealed.IsItem && revealed.Item.Equals(new ItemRef("C", 1)));
            Assert.AreNotEqual(0, revealed.Id);
            Assert.AreEqual(0, board.HiddenCount);
        }

        [Test]
        public void ThickFogCell_RevealsItemOnSecondMerge()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.LockThick(V(0, 6)));
            Assert.IsTrue(board.Hide(V(0, 6), new ItemRef("D", 1)));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 5));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 5));

            board.Drop(V(1, 5), V(0, 5)); // 1번째: 옅어지기만 (0,5 = 밀가루)
            Assert.IsTrue(board.IsLocked(V(0, 6)));
            Assert.IsNull(board.Get(V(0, 6)));

            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), V(1, 5));
            board.Drop(V(1, 5), V(0, 5)); // 2번째: 열리며 아이템
            Assert.IsFalse(board.IsLocked(V(0, 6)));
            Assert.IsTrue(board.Get(V(0, 6))?.Item.Equals(new ItemRef("D", 1)) ?? false);
        }

        [Test]
        public void HiddenItems_SurviveSaveAndRestore()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");

            Assert.AreEqual(board.HiddenCount, restored.HiddenCount);
            foreach (var h in board.HiddenCells())
            {
                Assert.IsTrue(restored.TryGetHidden(h.cell, out var item, out bool sealedOnReveal), $"{h.cell}");
                Assert.AreEqual(h.item, item);
                Assert.AreEqual(h.sealedOnReveal, sealedOnReveal);
            }
        }

        [Test]
        public void ForcedUnlock_StillGivesHiddenItem()
        {
            var board = new BoardModel(7, 7);
            board.Lock(V(3, 3));
            board.Hide(V(3, 3), new ItemRef("C", 2));
            Assert.IsTrue(board.Unlock(V(3, 3)));
            Assert.IsTrue(board.Get(V(3, 3))?.Item.Equals(new ItemRef("C", 2)) ?? false, "직접 열어도 아이템은 나온다");
            Assert.AreEqual(0, board.HiddenCount);
        }
    }
}
