using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Inventory;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 가십하버식 시작 보드: 빈 안개 없음 — 안개가 열리면 묶인 재료(같은 아이템 머지로 풀기) 또는
    /// 코인·에너지 수집 조각(탭해서 받기)이 나온다.
    /// </summary>
    public class BoardRewardsTests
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
        public void StartBoard_NoEmptyFog_BoundInside_RewardsMixedIn()
        {
            var issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(_db, issues);
            CollectionAssert.IsEmpty(issues, string.Join(";", issues));
            CollectionAssert.IsEmpty(DataValidator.Validate(_db).Where(i => i.Column == "fog_items"));

            var fogCells = _db.StartBoard.LockedCells.Where(c => board.IsLocked(c) && !board.SealedCells().Any(k => k.Key == c)).ToList();
            foreach (var c in fogCells)
                Assert.IsTrue(board.TryGetHidden(c, out _, out _), $"{c} 안개가 비어 있다 (가십하버식: 빈 상자 없음)");

            var hidden = board.HiddenCells().ToList();
            Assert.AreEqual(8, hidden.Count(h => h.sealedOnReveal));
            Assert.IsTrue(hidden.Where(h => h.sealedOnReveal).All(h => h.item.ChainId == "A" || h.item.ChainId == "B"), "묶인 건 V01 재료");
            Assert.IsFalse(hidden.Any(h => h.sealedOnReveal && BoardRewards.IsReward(h.item)), "보상 조각은 묶지 않는다");
        }

        [Test]
        public void BoundFogItem_OpensAsSealed_ThenFreedBySameItemMerge()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            board.Lock(V(0, 6));
            Assert.IsTrue(board.Hide(V(0, 6), new ItemRef("A", 1), true));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("B", 1)), V(0, 5));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("B", 1)), V(1, 5));

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(1, 5), V(0, 5)));
            Assert.IsTrue(board.SealedCells().Any(k => k.Key == V(0, 6)), "안개가 열려도 재료는 묶인 채 남는다");
            Assert.IsNull(board.Get(V(0, 6)));

            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 6));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(1, 6), V(0, 6)), "같은 아이템을 머지하면 풀린다");
            Assert.IsFalse(board.IsLocked(V(0, 6)));
            Assert.AreEqual(new ItemRef("A", 2), board.Get(V(0, 6)).Item);
        }

        [Test]
        public void RewardPiece_Collect_GrantsAndRemoves_NoMergeNoInventory()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            var energyPiece = BoardPiece.CreateItem(new ItemRef(BoardRewards.EnergyChain, 3));
            var goldPiece = BoardPiece.CreateItem(new ItemRef(BoardRewards.GoldChain, 5));
            var goldPiece2 = BoardPiece.CreateItem(new ItemRef(BoardRewards.GoldChain, 5));
            board.TryPlace(energyPiece, V(0, 0));
            board.TryPlace(goldPiece, V(1, 0));
            board.TryPlace(goldPiece2, V(2, 0));

            Assert.IsFalse(board.MergeRules.CanMerge(goldPiece2, goldPiece, out _), "보상 조각끼리는 머지 안 됨");
            Assert.IsFalse(VillageInventory.CanStore(goldPiece), "인벤토리에 못 넣는다");

            var energy = new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());
            var gold = new GoldWallet();
            int e0 = energy.Current, g0 = gold.Amount;
            Assert.IsTrue(BoardRewards.Collect(board, V(0, 0), energy, gold, out var r1));
            Assert.IsTrue(BoardRewards.Collect(board, V(1, 0), energy, gold, out _));
            Assert.AreEqual(e0 + 3, energy.Current);
            Assert.AreEqual(g0 + 5, gold.Amount);
            Assert.IsNull(board.Get(V(0, 0)));
            Assert.IsNull(board.Get(V(1, 0)));
            Assert.IsFalse(BoardRewards.Collect(board, V(5, 5), energy, gold, out _), "빈칸은 받을 게 없다");
        }

        [Test]
        public void BoundItems_AreReleased_WhenEnteringNextVillage()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var bound = _db.StartBoard.FogBound.ToList();
            var opened = bound[0];
            Assert.IsTrue(board.TryGetHidden(opened, out var key, out _));
            // 안개가 열려 묶인 채 나온 상태를 만든다 (봉인 아이템 칸)
            Assert.IsTrue(board.Unhide(opened));
            Assert.IsTrue(board.Unlock(opened));
            Assert.IsTrue(board.Seal(opened, key));

            Assert.AreEqual(0, VillageFog.ReleaseBound(board, _db, _db.Villages[0].VillageId), "첫 마을에서는 그대로");
            int n = VillageFog.ReleaseBound(board, _db, "V02");
            Assert.AreEqual(bound.Count, n);
            Assert.AreEqual(key, board.Get(opened)?.Item, "묶여 있던 칸은 그 아이템 그대로 풀린다");
            foreach (var c in bound.Skip(1))
                Assert.IsTrue(board.TryGetHidden(c, out _, out bool b) && !b, $"{c} 안개 속 재료는 묶임 없이 나온다");
            Assert.AreEqual(0, VillageFog.ReleaseBound(board, _db, "V02"), "두 번째는 할 게 없다");
        }

        [Test]
        public void RewardPiece_SurvivesSaveAndRestore()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var cell = board.HiddenCells().First(h => BoardRewards.IsReward(h.item)).cell;
            Assert.IsTrue(board.Unlock(cell));
            Assert.IsTrue(BoardRewards.IsReward(board.Get(cell)));

            var save = new CatMergeTown.Save.GameSaveService(new CatMergeTown.Save.MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            Assert.IsTrue(BoardRewards.IsReward(restored.Get(cell)), "열린 보상 조각이 저장 뒤에도 남는다");
            Assert.AreEqual(board.HiddenCount, restored.HiddenCount);
        }
    }
}
