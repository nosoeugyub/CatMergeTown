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
        public void RewardPiece_Collect_GrantsTierValue_AndRemoves_NoInventory()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            var energyPiece = BoardPiece.CreateItem(new ItemRef(BoardRewards.EnergyChain, 2));
            var goldPiece = BoardPiece.CreateItem(new ItemRef(BoardRewards.GoldChain, 2));
            board.TryPlace(energyPiece, V(0, 0));
            board.TryPlace(goldPiece, V(1, 0));
            Assert.IsFalse(VillageInventory.CanStore(goldPiece), "인벤토리에 못 넣는다");
            Assert.AreEqual("+6", BoardRewards.Label(energyPiece.Item), "단계 2 = 에너지 6 (가십하버 2·6·15·40·100)");

            var energy = new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());
            var gold = new GoldWallet();
            int e0 = energy.Current, g0 = gold.Amount;
            Assert.IsTrue(BoardRewards.Collect(board, V(0, 0), energy, gold, out _));
            Assert.IsTrue(BoardRewards.Collect(board, V(1, 0), energy, gold, out _));
            Assert.AreEqual(e0 + 6, energy.Current);
            Assert.AreEqual(g0 + 6, gold.Amount);
            Assert.IsNull(board.Get(V(0, 0)));
            Assert.IsNull(board.Get(V(1, 0)));
            Assert.IsFalse(BoardRewards.Collect(board, V(5, 5), energy, gold, out _), "빈칸은 받을 게 없다");
        }

        [Test]
        public void RewardPieces_MergeLikeGossipHarbor_BiggerThanSum()
        {
            // 12-11: 같은 보상 조각끼리 머지 → 다음 단계. 2 + 2 = 4 가 아니라 6 (합쳐 쓰면 이득)
            CollectionAssert.AreEqual(new[] { 2, 6, 15, 40, 100 }, Enumerable.Range(1, 5).Select(t => BoardRewards.Value(BoardRewards.Energy(t))));
            CollectionAssert.AreEqual(new[] { 2, 6, 14, 30, 62 }, Enumerable.Range(1, 5).Select(t => BoardRewards.Value(new ItemRef(BoardRewards.GoldChain, t))));
            var rules = new MergeRules(_db);
            BoardPiece P(string c, int t) => BoardPiece.CreateItem(new ItemRef(c, t));
            Assert.IsTrue(rules.CanMerge(P("$E", 1), P("$E", 1), out var r));
            Assert.AreEqual(BoardRewards.Energy(2), r);
            Assert.Greater(BoardRewards.Value(r), 2 * BoardRewards.Value(BoardRewards.Energy(1)));
            Assert.IsFalse(rules.CanMerge(P("$E", 1), P("$G", 1), out _), "에너지 + 코인은 안 됨");
            Assert.IsFalse(rules.CanMerge(P("$E", 1), P("$E", 2), out _), "단계가 다르면 안 됨");
            Assert.IsFalse(rules.CanMerge(P("$E", 5), P("$E", 5), out _), "마지막 단계는 더 안 됨");
            Assert.IsFalse(rules.CanMerge(P("$E", 1), P("A", 1), out _), "재료와는 안 됨");
            Assert.IsFalse(BoardRewards.IsReward(new ItemRef("$E", 6)), "없는 단계");

            var board = new BoardModel(7, 7) { MergeRules = rules };
            board.TryPlace(P("$G", 2), V(0, 0));
            board.TryPlace(P("$G", 2), V(1, 0));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(0, 0), V(1, 0)));
            Assert.AreEqual(new ItemRef("$G", 3), board.Get(V(1, 0)).Item);
        }

        [Test]
        public void Chest_PutsEnergyPiecesOnBoard_OrGrantsWhenFull()
        {
            // 12-11 가십하버 에너지 상자: 나무 없음 (작은 상자) · 은 2+2+6 (마을 완료 = 레벨업)
            Assert.AreEqual(0, TreasureChests.Roll(ChestGrade.Wood, "t").EnergyTotal);
            Assert.AreEqual(10, TreasureChests.Roll(ChestGrade.Silver, "t").EnergyTotal);
            StringAssert.Contains("에너지 조각 3개", TreasureChests.Roll(ChestGrade.Silver, "t").Message);

            var board = new BoardModel(3, 1) { MergeRules = new MergeRules(_db) };
            var placed = new System.Collections.Generic.List<ItemRef>();
            int granted = 0;
            try
            {
                TreasureChests.PlaceOnBoard = item =>
                {
                    if (!board.TryFindNearestEmpty(V(1, 0), out var c)) return false;
                    placed.Add(item);
                    return board.TryPlace(BoardPiece.CreateItem(item), c);
                };
                TreasureChests.GrantEnergy = n => granted += n;
                Diamonds.Store = new MemoryDiamondStore();
                board.TryPlace(P2("A", 1), V(0, 0)); // 빈칸 2개
                TreasureChests.Grant(ChestGrade.Silver, "t");
                Assert.AreEqual(2, placed.Count, "빈칸만큼 보드에");
                Assert.AreEqual(6, granted, "못 놓은 6 은 바로 에너지로");
            }
            finally
            {
                TreasureChests.PlaceOnBoard = null;
                TreasureChests.GrantEnergy = null;
                Diamonds.Store = null;
            }
        }

        private static BoardPiece P2(string c, int t) => BoardPiece.CreateItem(new ItemRef(c, t));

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
