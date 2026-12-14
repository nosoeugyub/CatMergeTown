using System.IO;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Extras;
using CatMergeTown.Inventory;
using CatMergeTown.Orders;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 레벨 부가 요소 보드 동작 — 미션 진행·보상, 버블(생성·터뜨리기·만료·머지/납품/인벤토리 불가),
    /// 소멸형 생산기(드롭·5회 생산 뒤 사라짐·마을당 상한), 저장 복원.
    /// </summary>
    public class LevelExtrasServiceTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            public double Value;
            public double NextDouble() => Value;
            public int Next(int maxExclusive) => 0;
        }

        private GameConfig _config;
        private GameDatabase _db;
        private double _now;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _now = 1000d;
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        private GameDatabase Load(string bubbles = null, string temps = null, string missions = null)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            db.Recipes = RecipeTable.FromCsv(db, ReadTable("recipes.csv")); // 12-14 마을 8~10 특제품 (이종머지) 레시피
            db.Extras = LevelExtras.FromCsv(db, missions ?? ReadTable(LevelExtras.MissionsTable),
                bubbles ?? ReadTable(LevelExtras.BubblesTable), temps ?? ReadTable(LevelExtras.TempGeneratorsTable));
            CollectionAssert.IsEmpty(db.Extras.Issues, string.Join("\n", db.Extras.Issues));
            return db;
        }

        private sealed class Run
        {
            public GameDatabase Db;
            public BoardModel Board;
            public OrderService Orders;
            public GoldWallet Gold;
            public EnergyService Energy;
            public LevelExtrasService Extras;
            public FixedRandom Random;
        }

        private Run Start(GameDatabase db, string village = "V01", ILevelExtrasStateStore store = null, double roll = 0.99)
        {
            var board = TestBoards.Ready(db);
            board.MergeRules = new MergeRules(db);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            var gold = new GoldWallet();
            var orders = new OrderService(db, village, board, energy, gold);
            orders.StartVillage();
            var rnd = new FixedRandom { Value = roll };
            var x = new LevelExtrasService(db, village, board, orders, gold, energy, () => _now, store) { Random = rnd };
            return new Run { Db = db, Board = board, Orders = orders, Gold = gold, Energy = energy, Extras = x, Random = rnd };
        }

        private static void Place(BoardModel board, ItemRef item, int n = 1)
        {
            for (int i = 0; i < n; i++)
            {
                Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var c));
                Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), c));
            }
        }

        /// <summary>보드에서 같은 아이템 2개를 찾아 머지한다.</summary>
        private static void Merge(BoardModel board, ItemRef item)
        {
            var cells = board.Pieces().Where(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(item)).Select(p => p.Key).Take(2).ToList();
            Assert.AreEqual(2, cells.Count, $"{item} 2개");
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(cells[0], cells[1]));
        }

        private static void Deliver(Run r, int orderNo)
        {
            foreach (var req in r.Orders.GetRequirements(r.Orders.Progress.GetOrder(orderNo)))
                Place(r.Board, req.Item, req.Count);
            Assert.AreEqual(DeliverResult.Delivered, r.Orders.TryDeliver(orderNo));
        }

        // ───────── 미션 ─────────

        [Test]
        public void Mission_OpensAfterOrder_CountsProduction_GrantsReward_ThenNext()
        {
            var r = Start(Load());
            Assert.IsNull(r.Extras.CurrentMission, "V01 첫 미션은 주문 1 뒤");
            Deliver(r, 1);
            var m = r.Extras.CurrentMission;
            Assert.AreEqual("밀 수확하기", m.Name);
            int energyBefore = r.Energy.Current;
            for (int i = 0; i < 5; i++) r.Extras.OnProduced("wheat_basket", new ItemRef("A", 1));
            r.Extras.OnProduced("tool_box", new ItemRef("B", 1));
            Assert.AreEqual(5, r.Extras.MissionProgress, "다른 생산기는 세지 않는다");
            MissionRow done = null;
            r.Extras.MissionCompleted += x => done = x;
            r.Extras.OnProduced("wheat_basket", new ItemRef("A", 1));
            Assert.AreSame(m, done);
            Assert.AreEqual(energyBefore + 3, r.Energy.Current, "에너지 3 보상");
            Assert.AreEqual(1, r.Extras.CompletedMissionCount);
            Assert.IsNull(r.Extras.CurrentMission, "다음 미션(판자)은 주문 3 뒤");
        }

        [Test]
        public void Mission_Make_CountsMergeResults()
        {
            var db = Load(missions: "village_id,mission_no,after_order,goal,target,count,reward_gold,reward_energy,name\nV01,1,0,make,A:3,2,7,0,반죽\n");
            var r = Start(db);
            Place(r.Board, new ItemRef("A", 2), 4);
            Merge(r.Board, new ItemRef("A", 2));
            Assert.AreEqual(1, r.Extras.MissionProgress);
            int gold = r.Gold.Amount;
            Merge(r.Board, new ItemRef("A", 2));
            Assert.AreEqual(gold + 7, r.Gold.Amount, "골드 보상");
            Assert.IsTrue(r.Extras.AllMissionsDone);
        }

        [Test]
        public void Mission_Progress_SurvivesRestart()
        {
            var store = new MemoryLevelExtrasStateStore();
            var db = Load();
            var r = Start(db, store: store);
            Deliver(r, 1);
            for (int i = 0; i < 4; i++) r.Extras.OnProduced("wheat_basket", new ItemRef("A", 1));
            r.Extras.Dispose();

            var again = new LevelExtrasService(db, "V01", r.Board, r.Orders, r.Gold, r.Energy, () => _now, store);
            Assert.AreEqual(4, again.MissionProgress);
            store.Clear("V01");
            Assert.IsFalse(store.TryLoad("V01", out _), "마을 정리 때 지워진다");
        }

        // ───────── 버블 ─────────

        private const string AlwaysBubble = "village_id,from_order,min_tier,chance_pct,life_sec,expire_gold,pop_gold\nV01,0,3,30,60,2,5\n";

        [Test]
        public void Bubble_SpawnsOnHighTierMerge_NotMergeableOrDeliverableOrStorable()
        {
            var r = Start(Load(bubbles: AlwaysBubble), roll: 0.0);
            Place(r.Board, new ItemRef("A", 1), 2);
            Merge(r.Board, new ItemRef("A", 1));
            Assert.IsFalse(r.Board.Pieces().Any(p => p.Value.IsBubble), "2단계 결과는 기준(3) 미만");

            Place(r.Board, new ItemRef("A", 2), 1);
            Merge(r.Board, new ItemRef("A", 2));
            var bubble = r.Board.Pieces().Single(p => p.Value.IsBubble).Value;
            Assert.AreEqual(new ItemRef("A", 3), bubble.Item, "같은 아이템이 버블로");
            Assert.AreEqual(_now + 60, bubble.BubbleExpireAt);

            var normal = r.Board.Pieces().Single(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(new ItemRef("A", 3))).Value;
            Assert.AreEqual(MergeBlockReason.Bubble, r.Board.MergeRules.Check(normal, bubble, out _), "버블은 머지 불가");
            Assert.AreEqual(1, r.Orders.CountOnBoard(new ItemRef("A", 3)), "버블은 납품 수에 안 들어간다");
            Assert.IsFalse(VillageInventory.CanStore(bubble), "인벤토리 불가");
        }

        [Test]
        public void Bubble_Pop_CostsDiamondsExactlyOnce_BecomesNormalItem()
        {
            var r = Start(Load(bubbles: AlwaysBubble), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            var bubble = r.Board.Pieces().Single(p => p.Value.IsBubble).Value;
            Assert.AreEqual(3, r.Extras.BubbleDiamondCost(bubble), "3단계 = 다이아 3");

            Diamonds.ResetForTests(2);
            Assert.IsFalse(r.Extras.TryPopBubble(bubble), "다이아 2 < 3 이면 못 꺼낸다");
            Assert.AreEqual(2, Diamonds.Amount, "모자라면 차감 없음");
            Assert.IsTrue(r.Extras.IsBubbleOnBoard(bubble));

            Diamonds.ResetForTests(10);
            Assert.IsTrue(r.Extras.TryPopBubble(bubble));
            Assert.AreEqual(7, Diamonds.Amount, "정확히 한 번 차감");
            Assert.IsFalse(r.Extras.TryPopBubble(bubble), "이미 꺼낸 방울");
            Assert.AreEqual(7, Diamonds.Amount);
            Assert.AreEqual(0, r.Gold.Amount, "골드는 쓰지 않는다");
            Assert.IsFalse(r.Board.Pieces().Any(p => p.Value.IsBubble));
            Assert.AreEqual(2, r.Orders.CountOnBoard(new ItemRef("A", 3)), "이제 납품에 쓸 수 있다");
        }

        [Test]
        public void Bubble_DiamondCost_ByTier_3_5_8()
        {
            var r = Start(Load(bubbles: AlwaysBubble), roll: 0.0);
            Assert.AreEqual(3, r.Extras.BubbleDiamondCost(BoardPiece.CreateBubble(new ItemRef("A", 3), 1d)));
            Assert.AreEqual(5, r.Extras.BubbleDiamondCost(BoardPiece.CreateBubble(new ItemRef("A", 4), 1d)));
            Assert.AreEqual(8, r.Extras.BubbleDiamondCost(BoardPiece.CreateBubble(new ItemRef("A", 5), 1d)));
            Assert.AreEqual(8, r.Extras.BubbleDiamondCost(BoardPiece.CreateBubble(new ItemRef("A", 7), 1d)));
        }

        [Test]
        public void Bubble_Ad_UnlocksOnlyWhenWatchedToEnd_FivePerDay()
        {
            var r = Start(Load(bubbles: AlwaysBubble), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            var bubble = r.Board.Pieces().Single(p => p.Value.IsBubble).Value;
            Diamonds.ResetForTests(0);

            var fake = new FakeAdService(() => 3f);
            var limits = new AdDailyLimits(_config, () => new System.DateTime(2026, 12, 4), new MemoryAdDailyStore());
            var ads = new AdRewardService(_config, fake, limits);
            AdWatchOutcome outcome = AdWatchOutcome.Busy;
            ads.Watch(AdType.BubbleUnlock, () => r.Extras.IsBubbleOnBoard(bubble), () => r.Extras.PopBubbleFree(bubble), o => outcome = o);
            fake.Close(); // 중간에 닫음
            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.IsTrue(r.Extras.IsBubbleOnBoard(bubble), "끝까지 안 보면 그대로");

            ads.Watch(AdType.BubbleUnlock, () => r.Extras.IsBubbleOnBoard(bubble), () => r.Extras.PopBubbleFree(bubble), o => outcome = o);
            fake.Tick(3.1f);
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.IsFalse(r.Extras.IsBubbleOnBoard(bubble), "끝까지 보면 꺼낸다");
            Assert.AreEqual(0, Diamonds.Amount, "다이아는 쓰지 않는다");
            Assert.AreEqual(_config.adDailyLimit - 1, ads.GetRemaining(AdType.BubbleUnlock), "하루 5번 중 1번");
        }

        [Test]
        public void Diamonds_StartTen_MissionGivesOne()
        {
            Diamonds.ResetForTests(0);
            Diamonds.Store.Clear();
            Diamonds.StartAmount = _config.diamondStart;
            Assert.AreEqual(10, Diamonds.Amount, "처음 10");
            Assert.AreEqual(1, _config.diamondPerMission);
            Assert.AreEqual(10, _config.diamondPerVillage);
        }

        [Test]
        public void Bubble_Expires_ToGold()
        {
            var r = Start(Load(bubbles: AlwaysBubble), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            _now += 59;
            Assert.AreEqual(0, r.Extras.Tick());
            _now += 1;
            Assert.AreEqual(1, r.Extras.Tick());
            Assert.AreEqual(2, r.Gold.Amount, "expire_gold 2");
            Assert.IsFalse(r.Board.Pieces().Any(p => p.Value.IsBubble));
        }

        [Test]
        public void Bubble_ShippedTiming_NoneDuringTutorial()
        {
            var r = Start(Load(), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            Assert.IsFalse(r.Board.Pieces().Any(p => p.Value.IsBubble), "V01 버블은 주문 2 뒤부터");
            Assert.IsNull(r.Extras.CurrentBubbleRule);
        }

        // ───────── 소멸형 생산기 ─────────

        private const string AlwaysTemp = "temp_gen_id,village_id,chain_id,summons,output_tier,drop_from,drop_chance_pct,from_order,max_per_village,name\n" +
                                          "wheat_sack,V01,A,5,1,A:3,50,0,1,작은 밀 자루\n";

        [Test]
        public void TempGenerator_Drops_ProducesFiveTimes_ThenDisappears()
        {
            var r = Start(Load(temps: AlwaysTemp), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            var gen = r.Board.Pieces().Single(p => p.Value.IsTempGenerator).Value;
            Assert.AreEqual("wheat_sack", gen.GenId);
            Assert.AreEqual(5, gen.UsesLeft);

            int wheatBefore = r.Orders.CountOnBoard(new ItemRef("A", 1));
            int energyBefore = r.Energy.Current;
            for (int i = 0; i < 5; i++) Assert.IsTrue(r.Extras.TapTempGenerator(gen), $"{i + 1}번째");
            Assert.AreEqual(wheatBefore + 5, r.Orders.CountOnBoard(new ItemRef("A", 1)));
            Assert.AreEqual(energyBefore, r.Energy.Current, "에너지를 쓰지 않는다");
            Assert.IsFalse(r.Board.TryFind(gen, out _), "5번 뒤 사라진다");
            Assert.IsFalse(r.Extras.TapTempGenerator(gen));
        }

        [Test]
        public void TempGenerator_RespectsMaxPerVillage()
        {
            var r = Start(Load(temps: AlwaysTemp), roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 4);
            Merge(r.Board, new ItemRef("A", 2));
            Merge(r.Board, new ItemRef("A", 2));
            Assert.AreEqual(1, r.Board.Pieces().Count(p => p.Value.IsTempGenerator), "마을당 1개");
            Assert.AreEqual(1, r.Extras.GetTempGeneratorDrops("wheat_sack"));
        }

        [Test]
        public void TempGeneratorAndBubble_SurviveBoardSave()
        {
            var db = Load(bubbles: AlwaysBubble, temps: AlwaysTemp);
            var r = Start(db, roll: 0.0);
            Place(r.Board, new ItemRef("A", 2), 2);
            Merge(r.Board, new ItemRef("A", 2));
            var gen = r.Board.Pieces().Single(p => p.Value.IsTempGenerator).Value;
            r.Extras.TapTempGenerator(gen);

            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", r.Board);
            var restored = save.RestoreBoard(db, "V01");
            Assert.AreEqual(4, restored.Pieces().Single(p => p.Value.IsTempGenerator).Value.UsesLeft, "남은 횟수");
            Assert.AreEqual(_now + 60, restored.Pieces().Single(p => p.Value.IsBubble).Value.BubbleExpireAt, "버블 만료 시각");
        }

        [Test]
        public void NoExtrasTables_ServiceDoesNothing()
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            var board = TestBoards.Ready(db);
            board.MergeRules = new MergeRules(db);
            var x = new LevelExtrasService(db, "V01", board, null, new GoldWallet(), null, () => _now) { Random = new FixedRandom() };
            Assert.IsFalse(x.HasContent);
            Place(board, new ItemRef("A", 3), 2);
            Merge(board, new ItemRef("A", 3));
            Assert.IsFalse(board.Pieces().Any(p => p.Value.IsBubble || p.Value.IsTempGenerator));
            Assert.IsNull(x.CurrentMission);
        }
    }
}
