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
            Assert.AreEqual(20, hidden.Count(h => h.sealedOnReveal), "안쪽 재료 8 + 12-11 테두리 사과·실 12");
            Assert.IsTrue(hidden.Where(h => h.sealedOnReveal).All(h => "ABCD".Contains(h.item.ChainId)), "묶인 건 V01 재료(A·B) + V02 예고(C·D)");
            Assert.IsTrue(hidden.Where(h => h.item.ChainId == "C" || h.item.ChainId == "D").Where(h => _db.StartBoard.LockedCells.Contains(h.cell)).All(h => h.sealedOnReveal), "12-11 V02 예고 사과·실은 묶인 채 나온다 (다음 마을에서 풀림)");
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
        public void Chest_PutsEnergyChestOnBoard_OrGrantsWhenFull()
        {
            // 12-11 가십하버 에너지 상자: 나무 없음 (작은 상자) · 은 2 ×5 (마을 완료 = 레벨업) · 금 6 ×5
            Assert.AreEqual(0, TreasureChests.Roll(ChestGrade.Wood, "t").EnergyTotal);
            Assert.AreEqual(10, TreasureChests.Roll(ChestGrade.Silver, "t").EnergyTotal);
            Assert.AreEqual(30, TreasureChests.Roll(ChestGrade.Gold, "t").EnergyTotal);
            StringAssert.Contains("에너지 상자", TreasureChests.Roll(ChestGrade.Silver, "t").Message);

            var board = new BoardModel(2, 1) { MergeRules = new MergeRules(_db) };
            int granted = 0;
            try
            {
                TreasureChests.PlaceOnBoard = piece => board.TryFindNearestEmpty(V(1, 0), out var c) && board.TryPlace(piece, c);
                TreasureChests.GrantEnergy = n => granted += n;
                Diamonds.Store = new MemoryDiamondStore();
                board.TryPlace(P2("A", 1), V(0, 0)); // 빈칸 1개
                TreasureChests.Grant(ChestGrade.Silver, "t");
                var chest = board.Get(V(1, 0));
                Assert.IsTrue(chest != null && chest.IsTempGenerator && chest.GenId == EnergyChests.SilverId, "빈칸에 에너지 상자 1개");
                Assert.AreEqual(5, chest.UsesLeft);
                Assert.AreEqual(0, granted);

                TreasureChests.Grant(ChestGrade.Silver, "t"); // 보드가 꽉 찼다
                Assert.AreEqual(10, granted, "못 놓으면 다 뽑은 만큼 바로 에너지로");
            }
            finally
            {
                TreasureChests.PlaceOnBoard = null;
                TreasureChests.GrantEnergy = null;
                Diamonds.Store = null;
            }
        }

        [Test]
        public void EnergyChest_TapsOutEnergyPieces_ThenDisappears()
        {
            // 에너지 0 으로 탭 → 에너지 조각 1단계, 5번이면 사라진다. 뽑은 조각끼리 머지된다.
            var board = new BoardModel(7, 1) { MergeRules = new MergeRules(_db) };
            var energy = new EnergyService(_config, () => 0, new MemoryEnergyStateStore());
            int before = energy.Current;
            var x = new CatMergeTown.Extras.LevelExtrasService(_db, "V01", board, null, new GoldWallet(), energy, () => 0);
            var chest = BoardPiece.CreateTempGenerator(EnergyChests.SilverId, EnergyChests.Silver.Summons);
            board.TryPlace(chest, V(0, 0));
            for (int i = 0; i < 5; i++) Assert.IsTrue(x.TapTempGenerator(chest), $"{i + 1}번째");
            Assert.IsFalse(board.TryFind(chest, out _), "다 뽑으면 사라진다");
            Assert.AreEqual(before, energy.Current, "탭에 에너지가 들지 않는다");
            var pieces = board.Pieces().Select(p => p.Value.Item).ToList();
            Assert.AreEqual(5, pieces.Count);
            Assert.IsTrue(pieces.All(i => i.Equals(BoardRewards.Energy(1))));
            Assert.AreEqual(10, pieces.Sum(BoardRewards.Value));
        }

        [Test]
        public void BadgeIcons_AreDrawn_AndRewardPiecesShowStackByTier()
        {
            // 12-11 피드백: 조각·공사 중·잠김 글자 → 아이콘, "+2" → 단계별로 쌓인 더미 + 값 배지
            // PNG 리소스를 먼저 쓴다 (디자이너 교체용) — 없으면 코드 그림
            Assert.AreEqual(BoardBadgeIcons.LockName, BoardBadgeIcons.Lock().name, "Resources PNG");
            Assert.AreEqual(BoardBadgeIcons.HammerName, BoardBadgeIcons.Hammer().name);
            Assert.AreEqual(BoardBadgeIcons.PuzzleName, BoardBadgeIcons.Puzzle().name);
            foreach (var s in new[] { BoardBadgeIcons.CodeLock(), BoardBadgeIcons.CodeHammer(), BoardBadgeIcons.CodePuzzle() })
            {
                Assert.IsNotNull(s);
                var tex = s.texture;
                Assert.Greater(tex.GetPixel(128, 128).a, 0.9f, $"{s.name}: 가운데가 채워져 있다");
                Assert.Less(tex.GetPixel(2, 2).a, 0.05f, $"{s.name}: 모서리는 투명 (둥근 배지)");
            }

            var go = new GameObject("RewardLookTest", typeof(RectTransform));
            try
            {
                ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 700f);
                var view = go.AddComponent<BoardView>();
                var board = new BoardModel(5, 1) { MergeRules = new MergeRules(_db) };
                for (int t = 1; t <= 5; t++) board.TryPlace(BoardPiece.CreateItem(new ItemRef("$G", t)), V(t - 1, 0));
                view.Bind(_db, board);
                foreach (var pv in view.PieceViews.Values)
                {
                    var stack = pv.transform.Find(BoardView.RewardStackName);
                    Assert.IsNotNull(stack, "더미");
                    Assert.AreEqual(pv.Piece.Item.Tier, stack.childCount, "단계만큼 쌓인다");
                    var value = pv.transform.Find(BoardView.RewardValueName).GetComponent<TMPro.TMP_Text>();
                    Assert.AreEqual(BoardRewards.Label(pv.Piece.Item), value.text);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test, Explicit("미리보기 (12-11 코드로 그린 배지 아이콘 PNG → Logs/BadgePreview, Resources 의 처음 PNG 를 이걸로 만들었다)")]
        public void Preview_BadgeIcons()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BadgePreview");
            Directory.CreateDirectory(dir);
            foreach (var s in new[] { BoardBadgeIcons.CodeLock(), BoardBadgeIcons.CodeHammer(), BoardBadgeIcons.CodePuzzle() })
                File.WriteAllBytes(Path.Combine(dir, s.name + ".png"), s.texture.EncodeToPNG());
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
