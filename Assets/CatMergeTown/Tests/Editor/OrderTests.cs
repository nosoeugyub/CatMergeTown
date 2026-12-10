using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-009 완료 기준: 주문(M5) 열기·납품·보상. 실제 orders.csv (레벨 §2) 를 읽어 확인한다.
    /// </summary>
    public class OrderTests
    {
        private static readonly ItemRef Flour = new ItemRef("A", 2);   // 밀가루
        private static readonly ItemRef Dough = new ItemRef("A", 3);   // 반죽
        private static readonly ItemRef Plank = new ItemRef("B", 2);   // 판자

        private GameConfig _config;
        private GameDatabase _db;
        private BoardModel _board;
        private EnergyService _energy;
        private GoldWallet _gold;
        private OrderService _orders;
        private double _now = 1_800_000_000d;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _config.openOrdersMax = 2; // 주문 진행 규칙은 2개 기준으로 검사 (실제 값 3 은 LevelDataTests·BoardScreenHudTests)
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            _board = new BoardModel(_config.BoardSize);
            _energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore()); // 시작 20, 시간 멈춤
            _gold = new GoldWallet();
            _orders = new OrderService(_db, "V01", _board, _energy, _gold);
            _orders.StartVillage();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private void Put(ItemRef item, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(_board.TryFindNearestEmpty(Vector2Int.zero, out var cell), "보드에 빈칸이 없다");
                Assert.IsTrue(_board.TryPlace(BoardPiece.CreateItem(item), cell));
            }
        }

        private int[] OpenNos => _orders.OpenOrders.Select(o => o.OrderNo).ToArray();

        private void Deliver(int orderNo)
        {
            var order = _db.GetOrder("V01", orderNo);
            foreach (var r in order.Req) Put(r.Item, r.Count);
            Assert.AreEqual(DeliverResult.Delivered, _orders.TryDeliver(orderNo), $"주문 {orderNo} 납품");
        }

        // ───────── 열기 ─────────

        [Test]
        public void VillageStart_OpensOnlyOrder1_ThenTwoAfterOrder1()
        {
            CollectionAssert.AreEqual(new[] { 1 }, OpenNos);
            Deliver(1);
            CollectionAssert.AreEqual(new[] { 2, 3 }, OpenNos);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OpenOrders_NeverExceedMax_InAnyCompletionOrder(bool latestFirst)
        {
            // 매번 열린 주문 중 번호가 큰 것 / 작은 것을 먼저 끝내는 두 경로
            Assert.LessOrEqual(_orders.Progress.OpenCount, _config.openOrdersMax);
            for (int n = 0; n < 15; n++) // 12-04: 주문은 끝나지 않는다 → 정해진 횟수만 납품
            {
                var open = _orders.OpenOrders;
                Assert.IsNotEmpty(open, $"납품 {n}번 뒤에도 주문이 있다");
                int no = latestFirst ? open.Last().OrderNo : open.First().OrderNo;
                Deliver(no);
                Assert.LessOrEqual(_orders.Progress.OpenCount, _config.openOrdersMax, $"주문 {no} 뒤");
            }
            // 번호가 작은 것만 고르면 마지막 주문은 열린 채 남을 수 있다 (선택은 플레이어 몫)
            if (latestFirst) Assert.IsTrue(_orders.Progress.AllCompleted, "모든 주문을 한 번 이상 납품");
            Assert.AreEqual(15, _orders.Progress.DeliveredCount);
        }

        // ───────── 납품 판정 ─────────

        [Test]
        public void CanDeliver_OnlyWhenAllRequiredItemsOnBoard_AndConsumesExactCount()
        {
            Deliver(1);
            Deliver(2);
            Deliver(3); // 열림: 4, 5
            CollectionAssert.Contains(OpenNos, 4);

            Put(Plank, 1);
            Assert.IsFalse(_orders.CanDeliver(4), "판자 1개만");
            Put(Dough, 1);
            Assert.IsFalse(_orders.CanDeliver(4), "판자 1개 + 반죽");
            Assert.AreEqual(DeliverResult.MissingItems, _orders.TryDeliver(4));
            Put(Plank, 2); // 판자 3개, 반죽 1개 (판자 1개 여분)
            Assert.IsTrue(_orders.CanDeliver(4));

            Assert.AreEqual(DeliverResult.Delivered, _orders.TryDeliver(4));
            Assert.AreEqual(1, _orders.CountOnBoard(Plank), "판자 2개만 사라진다");
            Assert.AreEqual(0, _orders.CountOnBoard(Dough));
            Assert.AreEqual(OrderStatus.Completed, _orders.Progress.GetStatus(4));
        }

        [Test]
        public void CanDeliver_FalseForLockedOrCompletedOrders()
        {
            Put(Dough);
            Assert.IsFalse(_orders.CanDeliver(2), "주문 2는 아직 잠김");
            Assert.AreEqual(DeliverResult.NotOpen, _orders.TryDeliver(2));
            Assert.AreEqual(1, _orders.CountOnBoard(Dough), "잠긴 주문은 아이템을 지우지 않는다");

            Deliver(1);
            Put(Flour);
            Assert.AreEqual(DeliverResult.NotOpen, _orders.TryDeliver(1), "완료한 주문은 다시 납품 불가");
        }

        [Test]
        public void ItemsOffBoard_InVillageInventory_AreNotCounted()
        {
            // 마을 인벤토리(M9)로 옮긴 아이템 = 보드에서 빠진 아이템. 판정은 보드만 센다.
            Put(Flour);
            Assert.IsTrue(_orders.CanDeliver(1));
            var cell = _board.Pieces().First(p => p.Value.IsItem && p.Value.Item.Equals(Flour)).Key;
            var inventory = new List<BoardPiece> { _board.Remove(cell) };

            Assert.AreEqual(1, inventory.Count);
            Assert.IsFalse(_orders.CanDeliver(1), "인벤토리의 밀가루는 납품 판정에 포함되지 않는다");
            Assert.AreEqual(DeliverResult.MissingItems, _orders.TryDeliver(1));
        }

        [Test]
        public void Generators_AreNotCountedAsItems()
        {
            _board.TryPlace(BoardPiece.CreateGenerator("wheat_basket"), new Vector2Int(3, 3));
            Assert.AreEqual(0, _orders.CountOnBoard(new ItemRef("A", 1)));
        }

        // ───────── 보상 ─────────

        [Test]
        public void Order4_GrantsGold20_Energy3()
        {
            Deliver(1);
            Deliver(2);
            Deliver(3);
            int gold = _gold.Amount, energy = _energy.Current;

            OrderCompletedEvent? got = null;
            _orders.OrderCompleted += e => got = e;
            Put(Plank, 2);
            Put(Dough, 1);
            Assert.AreEqual(DeliverResult.Delivered, _orders.TryDeliver(4));

            Assert.AreEqual(gold + 20, _gold.Amount, "골드 20");
            Assert.AreEqual(energy + 3, _energy.Current, "에너지 3");
            Assert.IsTrue(got.HasValue);
            Assert.AreEqual(20, got.Value.GoldGranted);
            Assert.AreEqual(3, got.Value.EnergyGranted);
        }

        [Test]
        public void EnergyReward_CanExceedMax()
        {
            Assert.Greater(_energy.Current, _config.energyMax); // 시작 20 > 상한 5
            int before = _energy.Current;
            Deliver(1);
            Assert.AreEqual(before + 2, _energy.Current);
        }

        // ───────── 완료 이벤트 ─────────

        [Test]
        public void CompletedEvent_CarriesRewardAndNewlyOpened()
        {
            var events = new List<OrderCompletedEvent>();
            _orders.OrderCompleted += events.Add;

            for (int no = 1; no <= 4; no++) Deliver(no);

            Assert.AreEqual(4, events.Count);
            Assert.IsTrue(events.All(e => !e.HasUnlock), "12-04: 생산기는 주문이 아니라 섬 홈 집 건물이 준다 (unlock_gen 비움)");
            CollectionAssert.AreEqual(new[] { 2, 3 }, events[0].NewlyOpened.Select(o => o.OrderNo).ToArray());
            Assert.AreEqual(60, _gold.Amount, "마을 1 이야기 주문 골드 합 60 (12-06: 이야기 주문 4개)");
            Assert.IsNotEmpty(OpenNos, "이야기 주문을 다 끝내도 주문이 계속 나온다");
        }

        [Test]
        public void Orders_RepeatAfterAllDelivered_StartingAfterLastDelivered()
        {
            // 랜덤 주문 주민 표가 없을 때(RandomOrders = null)의 예전 방식. 게임은 RandomOrderTests 참고.
            for (int no = 1; no <= 4; no++) Deliver(no);
            Assert.IsTrue(_orders.Progress.AllCompleted);
            // 새 주문이 없으면 마지막 납품 다음 번호부터 다시 연다: 3 뒤 → 1, 4 뒤 → 2
            CollectionAssert.AreEqual(new[] { 1, 2 }, OpenNos);
            Deliver(1);
            Assert.AreEqual(2, OpenNos.Length, "다시 연 주문도 납품하면 다음 주문이 채운다");
            Assert.AreEqual(OrderStatus.Completed, _orders.Progress.GetStatus(1));
        }

        [Test]
        public void IneligibleOrders_AreSkipped_UntilRefill()
        {
            // 12-04 T-107: 주민이 아직 이사 오지 않은 주문(N03)은 건너뛰고, 집을 고친 뒤 Refill 로 열린다
            bool n03Here = false;
            var p = new OrderProgress(_config, "V01", _db.GetOrders("V01")) { Eligible = o => o.NpcId != "N03" || n03Here };
            p.StartVillage();
            p.Complete(1);
            p.Complete(2);
            p.Complete(3);
            CollectionAssert.DoesNotContain(p.OpenOrderNos, 4, "N03 주문 4 는 아직");
            CollectionAssert.IsNotEmpty(p.OpenOrderNos, "건너뛰고 다른 주문으로 채운다");
            n03Here = true;
            Assert.GreaterOrEqual(p.Refill(), 0);
            p.Complete(p.OpenOrderNos[0]);
            CollectionAssert.Contains(p.OpenOrderNos.Concat(p.CompletedOrderNos), 4, "목수가 오면 주문 4 가 나온다");
        }

        [Test]
        public void OrderNeedingLockedGenerator_WaitsUntilUnlockOrderCompleted()
        {
            // unlock_gen 규칙(지금 데이터는 비어 있음): 주문 3 이 공구 상자(B)를 열면 판자(B)가 필요한 주문 4 는 주문 3 완료 전까지 열리지 않는다
            var rows = _db.GetOrders("V01").Select(o => new OrderRow
            {
                Line = o.Line, VillageId = o.VillageId, OrderNo = o.OrderNo, NpcId = o.NpcId, Req = o.Req,
                Gold = o.Gold, Energy = o.Energy, UnlockGen = o.OrderNo == 3 ? "tool_box" : "",
            }).ToList();
            var p = new OrderProgress(_config, "V01", rows) { GeneratorChainOf = g => _db.GetGenerator(g)?.ChainId };
            p.StartVillage();
            p.Complete(1);
            p.Complete(2);
            CollectionAssert.Contains(p.OpenOrderNos, 3);
            CollectionAssert.DoesNotContain(p.OpenOrderNos, 4, "주문 4(판자)는 공구 상자가 열릴 때까지 대기");
            Assert.IsTrue(p.IsWaitingForGenerator(p.GetOrder(4)));
            p.Complete(3);
            Assert.IsFalse(p.IsWaitingForGenerator(p.GetOrder(4)));
            CollectionAssert.Contains(p.OpenOrderNos, 4, "주문 3 완료(공구 상자 해금) → 주문 4 열림");
        }

        [Test]
        public void Restore_KeepsCompletedAndOpen_CappedAtMax()
        {
            var p = new OrderProgress(_config, "V01", _db.GetOrders("V01"));
            p.Restore(new[] { 1, 2 }, new[] { 3, 4, 5 });
            CollectionAssert.AreEqual(new[] { 1, 2 }, p.CompletedOrderNos);
            CollectionAssert.AreEqual(new[] { 3, 4 }, p.OpenOrderNos);
        }

        [Test]
        public void OpenCounts_ReadFromConfig()
        {
            _config.orderSlotRampVillage = ""; // 12-10 손님 칸 단계는 GossipHarborOpeningTests 에서 본다
            _config.openOrdersAtVillageStart = 2;
            _orders.StartVillage();
            CollectionAssert.AreEqual(new[] { 1, 2 }, OpenNos);

            _config.openOrdersMax = 1;
            _orders.StartVillage();
            CollectionAssert.AreEqual(new[] { 1 }, OpenNos, "시작 개수는 상한을 넘지 않는다");
        }

        [Test]
        public void Village2_UsesSameOpeningRule()
        {
            var o2 = new OrderService(_db, "V02", _board, _energy, _gold);
            o2.StartVillage();
            CollectionAssert.AreEqual(new[] { 1 }, o2.OpenOrders.Select(o => o.OrderNo).ToArray());
        }
    }
}
