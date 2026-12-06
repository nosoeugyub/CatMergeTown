using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-012 완료 기준: 증강 상태(목록·리롤), cap_group 합산·상한, 상한 판정, 속도·수익 효과 4종, 에너지 미지급.
    /// 실제 데이터 테이블(augments.csv = 레벨 §2 증강 표)을 읽는다.
    /// </summary>
    public class AugmentTests
    {
        private const string WheatBasket = "wheat_basket";
        private const string ToolBox = "tool_box";
        private const string FruitBasket = "fruit_basket";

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

        private AugmentService NewAugments(string village, IAugmentStateStore store = null) =>
            new AugmentService(_db, village, store ?? new MemoryAugmentStateStore());

        // ───────── 상태: 목록·리롤 ─────────

        [Test]
        public void State_StartsEmpty_WithRerollPerVillage()
        {
            var aug = NewAugments("V01");
            CollectionAssert.IsEmpty(aug.SelectedIds);
            Assert.AreEqual(_config.rerollPerVillage, aug.RerollsLeft);
            Assert.AreEqual(1, aug.RerollsLeft, "메커닉 §3 reroll_per_village = 1");
        }

        [Test]
        public void Select_AddsToList_RejectsDuplicateAndOtherVillagePool()
        {
            var aug = NewAugments("V01");
            Assert.AreEqual(AugmentSelectResult.Selected, aug.Select("A6"));
            Assert.AreEqual(AugmentSelectResult.Selected, aug.Select("F4"), "대체 풀은 어느 마을에서나");
            Assert.AreEqual(AugmentSelectResult.AlreadySelected, aug.Select("A6"));
            Assert.AreEqual(AugmentSelectResult.WrongPool, aug.Select("B8"));
            Assert.AreEqual(AugmentSelectResult.Unknown, aug.Select("ZZ"));
            CollectionAssert.AreEqual(new[] { "A6", "F4" }, aug.SelectedIds);
        }

        [Test]
        public void Reroll_OncePerVillage()
        {
            var aug = NewAugments("V01");
            Assert.IsTrue(aug.TryUseReroll());
            Assert.AreEqual(0, aug.RerollsLeft);
            Assert.IsFalse(aug.TryUseReroll());
        }

        [Test]
        public void State_PersistsAndRestores_ClearedOnLeave()
        {
            var store = new MemoryAugmentStateStore();
            var a = NewAugments("V01", store);
            a.Select("A6");
            a.Select("A8");
            a.TryUseReroll();

            var b = NewAugments("V01", store);
            CollectionAssert.AreEqual(new[] { "A6", "A8" }, b.SelectedIds);
            Assert.AreEqual(0, b.RerollsLeft);

            b.ClearSaved();
            var c = NewAugments("V01", store);
            CollectionAssert.AreEqual(new[] { "A6", "A8" }, c.SelectedIds, "12-06: 증강은 영구 보유 (마을을 떠나도 남는다)");
            Assert.AreEqual(1, c.RerollsLeft, "리롤은 마을마다 새로");
            var d = NewAugments("V02", store);
            CollectionAssert.AreEqual(new[] { "A6", "A8" }, d.EquippedIds, "다음 마을에서도 장착 그대로");
        }

        // ───────── 12-06 장착 칸 3개 ─────────

        [Test]
        public void Equip_ThreeSlots_FourthGoesToBag_OnlyEquippedApply()
        {
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("A8");
            aug.Select("A1");
            Assert.AreEqual(3, aug.EquipSlots);
            CollectionAssert.AreEqual(new[] { "A6", "A8", "A1" }, aug.EquippedIds, "칸이 비었으면 바로 장착");
            Assert.AreEqual(AugmentSelectResult.Selected, aug.Select("F4"));
            Assert.IsTrue(aug.IsSelected("F4"), "가진다");
            Assert.IsFalse(aug.IsEquipped("F4"), "칸이 꽉 차 보관");
            Assert.AreEqual(20f, aug.GetCooldownDownPct(WheatBasket), 1e-4f, "보관한 F4 는 효과 없음");

            Assert.IsFalse(aug.Equip("F4"), "칸이 꽉 차면 뺄 증강을 정해야 한다");
            Assert.IsTrue(aug.Equip("F4", "A8"));
            CollectionAssert.AreEqual(new[] { "A6", "F4", "A1" }, aug.EquippedIds);
            Assert.AreEqual(30f, aug.GetCooldownDownPct(WheatBasket), 1e-4f, "A6 20 + F4 10 = 30");
            Assert.AreEqual(0f, aug.GetGoldUpPct(), 1e-4f, "뺀 A8 은 효과 없음");
            Assert.IsTrue(aug.IsSelected("A8"), "뺀 증강도 계속 가진다");

            Assert.IsTrue(aug.Unequip("A1"));
            Assert.IsTrue(aug.Equip("A8"));
            Assert.AreEqual(15f, aug.GetGoldUpPct(), 1e-4f);
        }

        // ───────── cooldown_down ─────────

        [Test]
        public void A6_WheatBasketCooldown_150To120()
        {
            var aug = NewAugments("V01");
            var gen = NewGenerators("V01", aug, out _);
            Assert.AreEqual(150d, gen.GetCooldownSec(WheatBasket), 1e-9, "12-06 5단계: 쿨타임 180 → 150초");

            aug.Select("A6");
            Assert.AreEqual(20f, aug.GetCooldownDownPct(WheatBasket), 1e-4f, "12-06 5단계: 30 → 20%");
            Assert.AreEqual(120d, gen.GetCooldownSec(WheatBasket), 1e-9);
            Assert.AreEqual(150d, gen.GetCooldownSec(ToolBox), 1e-9, "A6 은 밀 바구니만");

            // 실제로 생산량을 다 쓰면 120초 쿨타임에 들어간다.
            DrainToCooldown(gen, WheatBasket);
            Assert.AreEqual(120d, gen.GetCooldownRemainingSec(WheatBasket), 1e-6);
            _now += 119.9;
            Assert.IsTrue(gen.IsCoolingDown(WheatBasket));
            _now += 0.2;
            Assert.IsFalse(gen.IsCoolingDown(WheatBasket));
            gen.Dispose();
        }

        [Test]
        public void A6PlusF4_WheatBasketCooldownDown30Pct_UnderCap40()
        {
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("F4");
            Assert.AreEqual(30f, aug.GetRawSum(EffectTypes.CooldownDown, WheatBasket), 1e-4f);
            Assert.AreEqual(30f, aug.GetCooldownDownPct(WheatBasket), 1e-4f, "12-06: 쿨타임 감소 상한 40% 아래");
            Assert.AreEqual(105d, aug.ModifyCooldownSec(WheatBasket, 150d), 1e-9);
            Assert.AreEqual(10f, aug.GetCooldownDownPct(ToolBox), 1e-4f, "F4 는 모든 생산기");
        }

        [Test]
        public void CooldownDown_OverCap_ClampedTo40Pct()
        {
            // 데이터 표에는 밀 바구니 합이 50% 를 넘는 조합이 없어서, 같은 cap_group 의 시험용 증강을 1줄 더한다.
            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX1,V01,cooldown_down,wheat_basket,30,cooldown_down,1-6,시험용,밀 바구니 쿨타임 -30%\n");
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("F4");
            aug.Select("X1");
            Assert.AreEqual(60f, aug.GetRawSum(EffectTypes.CooldownDown, WheatBasket), 1e-4f);
            Assert.AreEqual(_config.capCooldownDownPct, aug.GetCooldownDownPct(WheatBasket), 1e-4f);
            Assert.AreEqual(40f, aug.GetCooldownDownPct(WheatBasket), 1e-4f, "12-06: 상한 50 → 40");
            Assert.AreEqual(90d, aug.ModifyCooldownSec(WheatBasket, 150d), 1e-9);
        }

        [Test]
        public void CooldownCap_ReadFromConfig()
        {
            _config.capCooldownDownPct = 25f; // A6 + F4 = 30 → 25
            var aug = NewAugments("V01");
            aug.Select("A6");
            aug.Select("F4");
            Assert.AreEqual(25f, aug.GetCooldownDownPct(WheatBasket), 1e-4f);
            Assert.AreEqual(112.5d, aug.ModifyCooldownSec(WheatBasket, 150d), 1e-9);
        }

        // ───────── capacity_up ─────────

        [Test]
        public void A7_ToolBoxCapacity_12()
        {
            var aug = NewAugments("V01");
            var gen = NewGenerators("V01", aug, out _);
            Assert.AreEqual(10, gen.GetCapacity(ToolBox));

            aug.Select("A7");
            Assert.AreEqual(12, gen.GetCapacity(ToolBox), "12-06 5단계: +4 → +2");
            Assert.AreEqual(10, gen.GetCapacity(WheatBasket), "A7 은 공구 상자만");

            // 해금되면 12회로 시작한다.
            Assert.IsTrue(gen.Unlock(ToolBox), "섬 홈 목공소 수리");
            Assert.AreEqual(12, gen.GetRemaining(ToolBox));
            gen.Dispose();
        }

        [Test]
        public void CapacityUp_ClampedToCap()
        {
            _config.capCapacityUp = 5;
            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX2,V01,capacity_up,tool_box,4,capacity_up,4-6,시험용,공구 상자 충전량 +4\n");
            var aug = NewAugments("V01");
            aug.Select("A7");
            aug.Select("X2");
            Assert.AreEqual(6f, aug.GetRawSum(EffectTypes.CapacityUp, ToolBox), 1e-4f);
            Assert.AreEqual(5, aug.GetCapacityUp(ToolBox));
            Assert.AreEqual(15, aug.ModifyCapacity(ToolBox, 10));
        }

        // ───────── gold_up ─────────

        [Test]
        public void A8_Village1StoryOrderGold_Plus15Pct()
        {
            var aug = NewAugments("V01");
            var orders = _db.GetOrders("V01");
            Assert.AreEqual(60, orders.Sum(o => o.Gold), "12-06: 이야기 주문 4개 (나머지는 랜덤 주문)");

            aug.Select("A8");
            int total = orders.Sum(o => aug.ModifyOrderGold(o, o.Gold));
            // 12-06 5단계: 주문별 +15% 후 반올림(0.5 올림): 11.5→12 + 17.25→17 + 17.25→17 + 23 = 69
            CollectionAssert.AreEqual(new[] { 12, 17, 17, 23 }, orders.Select(o => aug.ModifyOrderGold(o, o.Gold)).ToArray());
            Assert.AreEqual(69, total);
        }

        [Test]
        public void A8_AppliedOnDeliver_ThroughOrderService()
        {
            var aug = NewAugments("V01");
            aug.Select("A8");
            var run = StartOrders("V01", aug);
            run.Deliver(1);
            Assert.AreEqual(12, run.Gold.Amount, "주문 1 골드 10 +15% = 11.5 → 12");
            Assert.AreEqual(12, run.LastCompleted.GoldGranted);
        }

        [Test]
        public void GoldUp_ClampedTo100Pct()
        {
            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX3,V01,gold_up,*,80,gold_up,*,시험용,주문 골드 +80%\n");
            var aug = NewAugments("V01");
            aug.Select("A8");
            aug.Select("F5");
            aug.Select("X3");
            Assert.AreEqual(105f, aug.GetRawSum(EffectTypes.GoldUp, AugmentService.GlobalScopeKey), 1e-4f);
            Assert.AreEqual(100f, aug.GetGoldUpPct(), 1e-4f);
            Assert.AreEqual(20, aug.ModifyOrderGold(_db.GetOrder("V01", 1), 10));
        }

        // ───────── stage_gold_up ─────────

        [Test]
        public void B8_Village2StageGold_50To75()
        {
            var aug = NewAugments("V02");
            aug.Select("B8");
            var run = StartOrders("V02", aug);
            Assert.AreEqual(75, run.Restore.StageGold);

            foreach (int no in _db.GetOrders("V02").Select(o => o.OrderNo)) run.Deliver(no);
            Assert.AreEqual(1, run.Completed.Count);
            Assert.AreEqual(75, run.Completed[0].StageGold);
            Assert.AreEqual(10, run.Completed[0].StageEnergy, "완료 에너지는 그대로");
        }

        [Test]
        public void NoAugment_StageGoldUnchanged()
        {
            var run = StartOrders("V02", NewAugments("V02"));
            Assert.AreEqual(50, run.Restore.StageGold);
        }

        // ───────── 상한 판정 ─────────

        [Test]
        public void HasEffect_FalseWhenCapReached()
        {
            _config.capCooldownDownPct = 20f; // A6 하나로 밀 바구니 상한
            var aug = NewAugments("V01");
            Assert.IsTrue(aug.HasEffect("A6"));
            aug.Select("A6");
            Assert.IsTrue(aug.IsCapped("A6"));
            Assert.IsFalse(aug.HasEffect("A6"), "상한에 닿은 효과 종류 → 효과 없음");
            // F4 는 모든 생산기라 공구 상자에는 아직 효과가 있다.
            Assert.IsTrue(aug.HasEffect("F4"));
        }

        [Test]
        public void HasEffect_WildcardCappedOnlyWhenAllGeneratorsCapped()
        {
            _config.capCooldownDownPct = 30f;
            var aug = NewAugments("V01");
            aug.Select("F4"); // 10 (밀 바구니·공구 상자)
            aug.Select("A6"); // 밀 바구니 30 ≥ 30
            Assert.IsTrue(aug.HasEffect("F4"), "공구 상자 10 < 30");

            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX4,V01,cooldown_down,tool_box,20,cooldown_down,4-6,시험용,공구 상자 쿨타임 -20%\n");
            var aug2 = NewAugments("V01");
            aug2.Select("A6");
            aug2.Select("X4");
            // 공구 상자 20 + F4 10 = 30 → 모든 생산기 상한이 되는지는 F4 를 고른 뒤 확인
            Assert.IsTrue(aug2.HasEffect("F4"));
            aug2.Select("F4");
            // 12-06: "*" = 게임 전체 생산기 (과일 바구니·실타래 포함) → 그쪽은 아직 10 이라 상한이 아니다
            Assert.IsTrue(aug2.HasEffect("F4"));
            _config.capCooldownDownPct = 10f;
            Assert.IsFalse(aug2.HasEffect("F4"), "모든 생산기가 상한이면 효과 없음");
        }

        [Test]
        public void HasEffect_GoldUpCapped()
        {
            _config.capGoldUpPct = 50f;
            _db = Load(ReadTable("augments.csv").TrimEnd('\r', '\n') +
                       "\nX5,V01,gold_up,*,35,gold_up,*,시험용,주문 골드 +35%\n");
            var aug = NewAugments("V01");
            aug.Select("A8"); // 15
            Assert.IsTrue(aug.HasEffect("F5"));
            aug.Select("X5"); // 50
            Assert.IsFalse(aug.HasEffect("F5"), "gold_up 합이 상한 50% 에 닿음");
        }

        [Test]
        public void HasEffect_NoCapGroup_AlwaysTrue()
        {
            var aug = NewAugments("V02");
            aug.Select("B8");
            Assert.IsTrue(aug.HasEffect("B8"), "stage_gold_up 은 cap_group 이 비어 상한 없음");
        }

        [Test]
        public void DefaultData_NoCapReachedWithinVillagePools()
        {
            // 기본 데이터로 한 마을 풀 + 대체 풀을 전부 골라도 cooldown·capacity·gold 는 상한 이하
            foreach (var v in new[] { "V01", "V02" })
            {
                var aug = NewAugments(v);
                foreach (var a in _db.GetVillageAugments(v).Concat(_db.GetFallbackAugments())) aug.Select(a.AugId);
                foreach (var g in aug.VillageGenerators)
                {
                    Assert.LessOrEqual(aug.GetCooldownDownPct(g), _config.capCooldownDownPct);
                    Assert.LessOrEqual(aug.GetCapacityUp(g), _config.capCapacityUp);
                }
                Assert.LessOrEqual(aug.GetGoldUpPct(), _config.capGoldUpPct);
            }
        }

        // ───────── 에너지 미지급 ─────────

        [Test]
        public void NoAugment_GrantsEnergy()
        {
            foreach (var v in new[] { "V01", "V02" })
            {
                var aug = NewAugments(v);
                var run = StartOrders(v, aug);
                int before = run.Energy.Current;
                foreach (var a in _db.GetVillageAugments(v).Concat(_db.GetFallbackAugments()))
                    Assert.AreEqual(AugmentSelectResult.Selected, aug.Select(a.AugId));
                Assert.AreEqual(before, run.Energy.Current, $"{v}: 증강 선택만으로 에너지가 바뀌지 않는다");

                // 아이템을 직접 놓아 납품하므로 생산 에너지 사용이 없다 → 늘어난 양 = orders.csv energy 뿐.
                foreach (int no in _db.GetOrders(v).Select(o => o.OrderNo))
                {
                    int energyBefore = run.Energy.Current;
                    int orderEnergy = _db.GetOrder(v, no).Energy;
                    run.Deliver(no);
                    Assert.AreEqual(orderEnergy, run.LastCompleted.EnergyGranted, $"{v} 주문 {no} 에너지 = orders.csv 그대로");
                    Assert.AreEqual(energyBefore + orderEnergy, run.Energy.Current);
                }
                Assert.AreEqual(_db.GetVillage(v).StageEnergy, run.Completed.Single().StageEnergy, "완료 에너지 = villages.csv 그대로");
            }
        }

        [Test]
        public void NoEffectType_IsEnergy()
        {
            foreach (var a in _db.Augments)
                StringAssert.DoesNotContain("energy", a.EffectType, $"{a.AugId}: 증강은 에너지를 직접 지급하지 않는다 (M7)");
        }

        // ───────── 도우미 ─────────

        private GeneratorService NewGenerators(string village, AugmentService aug, out BoardModel board)
        {
            board = BoardSetup.CreateStartBoard(_db);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            energy.Grant(100);
            return new GeneratorService(_db, board, energy, () => _now, village, new MemoryGeneratorStateStore(), aug);
        }

        private static void DrainToCooldown(GeneratorService gen, string genId)
        {
            int n = gen.GetRemaining(genId);
            for (int i = 0; i < n; i++) Assert.AreEqual(ProduceResult.Produced, gen.Tap(genId));
            Assert.IsTrue(gen.IsCoolingDown(genId));
        }

        private sealed class OrderRun
        {
            public GameDatabase Db;
            public string Village;
            public BoardModel Board;
            public EnergyService Energy;
            public GoldWallet Gold;
            public OrderService Orders;
            public RestoreService Restore;
            public OrderCompletedEvent LastCompleted;
            public readonly List<VillageCompletedEvent> Completed = new List<VillageCompletedEvent>();

            public void Deliver(int orderNo)
            {
                var order = Db.GetOrder(Village, orderNo);
                foreach (var r in order.Req)
                    for (int i = 0; i < r.Count; i++)
                    {
                        Assert.IsTrue(Board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                        Assert.IsTrue(Board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                    }
                Assert.AreEqual(DeliverResult.Delivered, Orders.TryDeliver(orderNo, out LastCompleted), $"{Village} 주문 {orderNo}");
                if (Orders.Progress.AllCompleted) Restore.CompleteVillage(); // 12-04: 섬 홈 해금 건물을 고친 셈
            }
        }

        private OrderRun StartOrders(string village, AugmentService aug)
        {
            var board = new BoardModel(_config.BoardSize);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            var gold = new GoldWallet();
            var orders = new OrderService(_db, village, board, energy, gold) { RewardModifiers = aug };
            var run = new OrderRun
            {
                Db = _db, Village = village, Board = board, Energy = energy, Gold = gold, Orders = orders,
                Restore = new RestoreService(_db, orders) { StageRewardModifiers = aug },
            };
            run.Restore.VillageCompleted += run.Completed.Add;
            orders.StartVillage();
            return run;
        }
    }
}
