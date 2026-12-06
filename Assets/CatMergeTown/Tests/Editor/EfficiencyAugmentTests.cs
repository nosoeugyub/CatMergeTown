using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-013 완료 기준: 효율 증강 5종 (bonus_output·extra_recipe·merge_luck·order_discount·return_on_deliver)과 난수 시드 고정.
    /// 실제 데이터 테이블(augments.csv = 레벨 §2 증강 표)을 읽는다. 확률 시뮬레이션은 시드 고정으로 항상 같은 결과다.
    /// </summary>
    public class EfficiencyAugmentTests
    {
        private const string V01 = "V01";
        private const string WheatBasket = "wheat_basket";
        private const string ToolBox = "tool_box";
        private const int Runs = 10_000;
        private const int Seed = 20261129;

        private static readonly ItemRef Wheat = new ItemRef("A", 1);
        private static readonly ItemRef Flour = new ItemRef("A", 2);
        private static readonly ItemRef Twig = new ItemRef("B", 1);
        private static readonly ItemRef Plank = new ItemRef("B", 2);

        private GameConfig _config;
        private GameDatabase _db;
        private double _now;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = Load(ReadTable("augments.csv"));
            _now = 1_800_000_000d;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private GameDatabase Load(string augmentsCsv)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), augmentsCsv, ReadTable("start_board.csv"));
            db.Homes = HomeTable.FromCsv(db, ReadTable("homes.csv")); // 12-04: 공구 상자·실타래 = 섬 홈 집 생산기
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            return db;
        }

        private AugmentService NewAugments(params string[] ids)
        {
            var aug = new AugmentService(_db, V01, new MemoryAugmentStateStore());
            foreach (var id in ids) Assert.AreEqual(AugmentSelectResult.Selected, aug.Select(id), id);
            return aug;
        }

        // ───────── 난수 시드 ─────────

        [Test]
        public void SeededRandom_SameSeed_SameSequence()
        {
            var a = new SeededRandom(Seed);
            var b = new SeededRandom(Seed);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextDouble(), b.NextDouble());
            Assert.IsFalse(a.RollPercent(0f));
            Assert.IsTrue(a.RollPercent(100f));
        }

        [Test]
        public void Simulation_IsReproducible_WithFixedSeed()
        {
            var aug = NewAugments("A1");
            var g1 = NewGenerators(aug, out _, Seed);
            var g2 = NewGenerators(aug, out _, Seed);
            for (int i = 0; i < 500; i++) Assert.AreEqual(g1.RollOutput(WheatBasket), g2.RollOutput(WheatBasket));
        }

        // ───────── A1 bonus_output ─────────

        [Test]
        public void A1_WheatBasket_FlourRatio_20Percent()
        {
            var gen = NewGenerators(NewAugments("A1"), out _, Seed);
            Assert.AreEqual(20f, ((IGeneratorOutputModifiers)gen.OutputModifiers).GetBonusOutputPct(WheatBasket));

            int flour = 0;
            for (int i = 0; i < Runs; i++)
            {
                var item = gen.RollOutput(WheatBasket);
                if (item.Equals(Flour)) flour++;
                else Assert.AreEqual(Wheat, item);
            }
            double ratio = (double)flour / Runs;
            Assert.That(ratio, Is.InRange(0.19, 0.21), $"밀가루 비율 {ratio:P2}");
        }

        [Test]
        public void A1_Tap_PlacesFlourOrWheat_AndNoAugmentAlwaysWheat()
        {
            var gen = NewGenerators(NewAugments("A1"), out var board, Seed);
            gen.Random = new ConstRandom(0.0, 0); // 항상 확률 성공
            var before = board.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList();
            for (int i = 0; i < 10; i++) Assert.AreEqual(ProduceResult.Produced, gen.Tap(WheatBasket));
            var items = board.Pieces().Where(p => p.Value.IsItem && !before.Contains(p.Key)).Select(p => p.Value.Item).ToList();
            Assert.AreEqual(10, items.Count);
            Assert.IsTrue(items.All(it => it.Equals(Flour)), "확률 성공이면 탭으로 보드에 밀가루가 놓인다");

            gen.Random = new ConstRandom(0.9999, 0); // 항상 확률 실패
            Assert.AreEqual(Wheat, gen.RollOutput(WheatBasket));

            var plain = NewGenerators(NewAugments(), out _, Seed);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(Wheat, plain.RollOutput(WheatBasket));
        }

        [Test]
        public void BonusOutput_CappedAt50PercentPerGenerator()
        {
            // A1 20 + F2 10 = 30 (상한 미만)
            var aug = NewAugments("A1", "F2");
            Assert.AreEqual(30f, aug.GetBonusOutputPct(WheatBasket), 1e-4f);
            Assert.AreEqual(10f, aug.GetBonusOutputPct(ToolBox), 1e-4f);

            // 상한 확인: 40% 증강 두 개 → 50
            string csv = ReadTable("augments.csv") +
                         "X1,fallback,bonus_output,wheat_basket,40,bonus_output,*,x1,x1\n" +
                         "X2,fallback,bonus_output,wheat_basket,40,bonus_output,*,x2,x2\n";
            _db = Load(csv);
            var capped = NewAugments("X1", "X2");
            Assert.AreEqual(_config.capBonusOutputPct, capped.GetBonusOutputPct(WheatBasket), 1e-4f);
        }

        // ───────── A2 extra_recipe ─────────

        [Test]
        public void A2_ToolBox_ProducesWheat_RecipesAtMostCap()
        {
            var gen = NewGenerators(NewAugments("A2"), out _, Seed);
            Assert.IsTrue(gen.Unlock(ToolBox), "섬 홈 목공소 수리 → 공구 상자 해금");

            var outputs = new HashSet<ItemRef>();
            for (int i = 0; i < 1000; i++) outputs.Add(gen.RollOutput(ToolBox));
            CollectionAssert.AreEquivalent(new[] { Twig, Wheat }, outputs, "공구 상자 = 나뭇가지 + 밀(보조 레시피)");

            var recipes = gen.GetRecipeChains(ToolBox);
            CollectionAssert.AreEqual(new[] { "B", "A" }, recipes);
            Assert.LessOrEqual(recipes.Count - 1, _config.capExtraRecipe);

            Assert.AreEqual(ProduceResult.Produced, gen.Tap(ToolBox));
        }

        [Test]
        public void ExtraRecipe_NeverMoreThanCapPerGenerator()
        {
            string csv = ReadTable("augments.csv") +
                         "X1,fallback,extra_recipe,tool_box>C,1,extra_recipe,*,x1,x1\n" +
                         "X2,fallback,extra_recipe,tool_box>D,1,extra_recipe,*,x2,x2\n";
            _db = Load(csv);
            var aug = NewAugments("A2", "X1", "X2");
            Assert.AreEqual(2, _config.capExtraRecipe, "메커닉 §3 cap_extra_recipe = 2");
            CollectionAssert.AreEqual(new[] { "A", "C" }, aug.GetExtraRecipeChains(ToolBox), "고른 순서로 2개까지");

            var gen = NewGenerators(aug, out _, Seed);
            gen.Unlock(ToolBox);
            var outputs = new HashSet<string>();
            for (int i = 0; i < 2000; i++) outputs.Add(gen.RollOutput(ToolBox).ChainId);
            CollectionAssert.AreEquivalent(new[] { "B", "A", "C" }, outputs);
            Assert.IsEmpty(aug.GetExtraRecipeChains(WheatBasket), "다른 생산기에는 붙지 않는다");
        }

        // ───────── A5 merge_luck ─────────

        [Test]
        public void A5_BreadMerge_LuckRatio_10Percent_OnlyBreadChain()
        {
            var aug = NewAugments("A5");
            var board = NewMergeBoard(aug, Seed);

            int lucky = 0;
            for (int i = 0; i < Runs; i++)
            {
                var r = MergeOnce(board, Wheat);
                if (r.Equals(new ItemRef("A", 3))) lucky++;
                else Assert.AreEqual(Flour, r);
            }
            double ratio = (double)lucky / Runs;
            Assert.That(ratio, Is.InRange(0.09, 0.11), $"빵 체인 +1단계 비율 {ratio:P2}");

            for (int i = 0; i < Runs; i++) Assert.AreEqual(Plank, MergeOnce(board, Twig), "목재 체인에는 적용되지 않는다");
            for (int i = 0; i < 1000; i++)
                Assert.AreEqual(new ItemRef("C", 2), MergeOnce(board, new ItemRef("C", 1)), "과일 체인에도 적용되지 않는다");
        }

        [Test]
        public void MergeLuck_NeverExceedsMaxTier_AndLuckyFlag()
        {
            var aug = NewAugments("A5");
            var board = NewMergeBoard(aug, Seed);
            int max = _db.GetMaxTier("A");
            for (int i = 0; i < 300; i++) Assert.AreEqual(new ItemRef("A", max), MergeOnce(board, new ItemRef("A", max - 1)));

            bool sawLucky = false;
            board.Merged += e => sawLucky |= e.Lucky;
            for (int i = 0; i < 200; i++) MergeOnce(board, Wheat);
            Assert.IsTrue(sawLucky);
        }

        [Test]
        public void MergeLuck_CappedAt30Percent()
        {
            var aug = NewAugments("A5", "F1"); // 10 + 5
            Assert.AreEqual(15f, aug.GetMergeLuckPct("A"), 1e-4f);
            Assert.AreEqual(5f, aug.GetMergeLuckPct("B"), 1e-4f);

            string csv = ReadTable("augments.csv") +
                         "X1,fallback,merge_luck,A,25,merge_luck,*,x1,x1\n";
            _db = Load(csv);
            var capped = NewAugments("A5", "X1");
            Assert.AreEqual(_config.capMergeLuckPct, capped.GetMergeLuckPct("A"), 1e-4f);
        }

        // ───────── A3 order_discount ─────────

        [Test]
        public void A3_Order4_PlankRequirement_ShownAndJudgedAsOne()
        {
            var run = StartRun(NewAugments("A3"));
            run.Deliver(1);
            run.Deliver(2);
            run.Deliver(3);
            Assert.IsTrue(run.Orders.OpenOrders.Any(o => o.OrderNo == 4));

            var order4 = _db.GetOrder(V01, 4);
            var reqs = run.Orders.GetRequirements(order4);
            Assert.AreEqual(1, reqs.First(r => r.Item.Equals(Plank)).Count, "판자 2개 → 1개");
            Assert.AreEqual(1, reqs.First(r => r.Item.Equals(new ItemRef("A", 3))).Count, "반죽은 그대로");

            // 표시: 주문 패널 카드
            var card = OrderPanelModel.Build(run.Orders).First(c => c.OrderNo == 4);
            Assert.AreEqual(1, card.Reqs.First(r => r.Item.Equals(Plank)).Required);

            // 판정: 판자 1개 + 반죽 1개로 납품된다
            run.Place(Plank, 1);
            run.Place(new ItemRef("A", 3), 1);
            Assert.IsTrue(run.Orders.CanDeliver(4));
            Assert.AreEqual(DeliverResult.Delivered, run.Orders.TryDeliver(4));
        }

        [Test]
        public void OrderDiscount_KeepsMinimumOne_AndOnlyValidOrders()
        {
            string csv = ReadTable("augments.csv").Replace("A3,V01,order_discount,B:2,1,,*,", "A3,V01,order_discount,B:2,5,,4,"); // 12-06: 기본은 * — 주문 제한 동작은 직접 4로 걸어 확인
            _db = Load(csv);
            var aug = NewAugments("A3");
            var order4 = _db.GetOrder(V01, 4);
            Assert.AreEqual(1, aug.ModifyRequiredCount(order4, Plank, 2), "최소 1 유지");

            var run = StartRun(aug);
            Assert.AreEqual(1, run.Orders.GetRequirements(order4).First(r => r.Item.Equals(Plank)).Count);

            // valid_orders 밖(가짜 주문 5 에 판자 2개)에는 적용되지 않는다
            var fake = new OrderRow { VillageId = V01, OrderNo = 5, Req = { new ItemCount(Plank, 2) } };
            Assert.AreEqual(2, aug.ModifyRequiredCount(fake, Plank, 2));
        }

        // ───────── A4 return_on_deliver ─────────

        [Test]
        public void A4_WoodOrder_Delivery_PlacesTwoTwigs()
        {
            var run = StartRun(NewAugments("A4"));
            run.Deliver(1);
            run.Deliver(2);
            Assert.AreEqual(0, run.Orders.CountOnBoard(Twig), "목재가 없는 주문은 반환 없음");
            run.Deliver(3);

            var returned = new List<ItemRef>();
            run.Orders.ItemReturned += (_, item) => returned.Add(item);
            run.Deliver(4);
            Assert.AreEqual(2, run.Orders.CountOnBoard(Twig), "나뭇가지 2개가 보드에 생긴다");
            CollectionAssert.AreEqual(new[] { Twig, Twig }, returned);
        }

        [Test]
        public void F3_MostUsedChain_ReturnsOneTierOne()
        {
            var aug = NewAugments("F3");
            // 주문 4: 판자×2 (2×2=4회) vs 반죽×1 (4회) → 같으면 req 앞쪽 = 목재
            var r4 = aug.GetDeliverReturns(_db.GetOrder(V01, 4), _db.GetOrder(V01, 4).Req);
            CollectionAssert.AreEqual(new[] { new ItemCount(Twig, 1).ToString() }, r4.Select(r => r.ToString()));
            // 의자(8회) vs 식빵(8회) → 같으면 req 앞쪽 = 목재 (12-06: 옛 주문 6 은 랜덤 주문으로 바뀌어 직접 만든다)
            var chairBread = new OrderRow { VillageId = V01, OrderNo = 6, Req = { new ItemCount(new ItemRef("B", 4), 1), new ItemCount(new ItemRef("A", 4), 1) } };
            var r6 = aug.GetDeliverReturns(chairBread, chairBread.Req);
            CollectionAssert.AreEqual(new[] { new ItemCount(Twig, 1).ToString() }, r6.Select(r => r.ToString()));
        }

        // ───────── 해금 전 선택 ─────────

        [Test]
        public void A2A4_PickedBeforeToolBoxUnlock_NoError_ApplyRightAfterUnlock()
        {
            var aug = NewAugments("A2", "A4");
            var run = StartRun(aug, withGenerators: true);

            // 해금 전: 오류 없이 잠김, 반환 없음
            Assert.IsFalse(run.Generators.IsUnlocked(ToolBox));
            Assert.AreEqual(ProduceResult.Locked, run.Generators.Tap(ToolBox), "12-05: 보드에 있지만 잠긴 생산기");
            CollectionAssert.AreEqual(new[] { "B", "A" }, run.Generators.GetRecipeChains(ToolBox));
            run.Deliver(1);
            run.Deliver(2);
            Assert.AreEqual(0, run.Orders.CountOnBoard(Twig));

            // 주문 3 완료 → 해금 → 바로 적용
            run.Deliver(3);
            Assert.IsTrue(run.Generators.IsUnlocked(ToolBox));
            var produced = new List<ItemRef>();
            run.Generators.Produced += (_, __, item) => produced.Add(item);
            run.Generators.Random = new ConstRandom(0.5, 1); // 레시피 [B, A] 중 두 번째 = 밀
            Assert.AreEqual(ProduceResult.Produced, run.Generators.Tap(ToolBox));
            run.Generators.Random = new ConstRandom(0.5, 0); // 첫 번째 = 나뭇가지
            Assert.AreEqual(ProduceResult.Produced, run.Generators.Tap(ToolBox));
            CollectionAssert.AreEqual(new[] { Wheat, Twig }, produced, "해금 직후 공구 상자가 밀도 낸다");

            ClearItems(run.Board);
            run.Deliver(4);
            Assert.AreEqual(2, run.Orders.CountOnBoard(Twig), "해금 뒤 목재 주문 납품 → 나뭇가지 2개");
        }

        // ───────── 도우미 ─────────

        /// <summary>항상 같은 값을 내는 난수 (분기 고정용).</summary>
        private sealed class ConstRandom : IRandomSource
        {
            private readonly double _d;
            private readonly int _i;

            public ConstRandom(double d, int i)
            {
                _d = d;
                _i = i;
            }

            public double NextDouble() => _d;
            public int Next(int maxExclusive) => maxExclusive <= 1 ? 0 : System.Math.Min(_i, maxExclusive - 1);
        }

        private GeneratorService NewGenerators(AugmentService aug, out BoardModel board, int seed)
        {
            board = BoardSetup.CreateStartBoard(_db);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            energy.Grant(1000);
            return new GeneratorService(_db, board, energy, () => _now, V01, new MemoryGeneratorStateStore(), aug)
            {
                Random = new SeededRandom(seed),
            };
        }

        private BoardModel NewMergeBoard(AugmentService aug, int seed) =>
            new BoardModel(_config.BoardSize)
            {
                MergeRules = new MergeRules(_db) { Modifiers = aug, Random = new SeededRandom(seed) },
            };

        /// <summary>같은 아이템 2개를 놓고 머지한 결과 (결과는 지운다).</summary>
        private static ItemRef MergeOnce(BoardModel board, ItemRef item)
        {
            var a = new Vector2Int(0, 0);
            var b = new Vector2Int(1, 0);
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), a));
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), b));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(a, b));
            var result = board.Remove(b).Item;
            return result;
        }

        private static void ClearItems(BoardModel board)
        {
            foreach (var cell in board.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList()) board.Remove(cell);
        }

        private sealed class Run
        {
            public GameDatabase Db;
            public BoardModel Board;
            public OrderService Orders;
            public GeneratorService Generators;

            public void Place(ItemRef item, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Assert.IsTrue(Board.TryFindNearestEmpty(new Vector2Int(Board.Width - 1, Board.Height - 1), out var cell));
                    Assert.IsTrue(Board.TryPlace(BoardPiece.CreateItem(item), cell));
                }
            }

            /// <summary>실제 요구량(증강 반영)만큼 놓고 납품한다.</summary>
            public void Deliver(int orderNo)
            {
                var order = Db.GetOrder(V01, orderNo);
                foreach (var r in Orders.GetRequirements(order)) Place(r.Item, r.Count);
                Assert.AreEqual(DeliverResult.Delivered, Orders.TryDeliver(orderNo), $"주문 {orderNo}");
            }
        }

        private Run StartRun(AugmentService aug, bool withGenerators = false)
        {
            BoardModel board = withGenerators ? BoardSetup.CreateStartBoard(_db) : new BoardModel(_config.BoardSize);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            energy.Grant(1000);
            var orders = new OrderService(_db, V01, board, energy, new GoldWallet())
            {
                RewardModifiers = aug,
                RequirementModifiers = aug,
                ReturnModifiers = aug,
            };
            var run = new Run { Db = _db, Board = board, Orders = orders };
            if (withGenerators)
            {
                run.Generators = new GeneratorService(_db, board, energy, () => _now, V01, new MemoryGeneratorStateStore(), aug);
                orders.OrderCompleted += e =>
                {
                    run.Generators.OnOrderCompleted(e.OrderNo);
                    if (e.OrderNo == 3) run.Generators.Unlock(ToolBox); // 12-04: 주문 3 무렵 섬 홈 목공소를 고친 셈
                };
            }
            orders.StartVillage();
            return run;
        }
    }
}
