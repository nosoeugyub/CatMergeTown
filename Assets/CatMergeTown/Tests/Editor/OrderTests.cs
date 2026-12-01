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
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"));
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
            while (_orders.OpenOrders.Count > 0)
            {
                var open = _orders.OpenOrders;
                int no = latestFirst ? open.Last().OrderNo : open.First().OrderNo;
                Deliver(no);
                Assert.LessOrEqual(_orders.Progress.OpenCount, _config.openOrdersMax, $"주문 {no} 뒤");
            }
            Assert.IsTrue(_orders.Progress.AllCompleted);
            Assert.AreEqual(100, _orders.Progress.RestorePct);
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
        public void CompletedEvent_CarriesRestoreUnlockAndVillageCompletion()
        {
            var events = new List<OrderCompletedEvent>();
            _orders.OrderCompleted += events.Add;

            for (int no = 1; no <= 6; no++) Deliver(no);

            Assert.AreEqual(6, events.Count);
            CollectionAssert.AreEqual(new[] { 10, 25, 40, 55, 75, 100 }, events.Select(e => e.RestorePctAfter).ToArray());
            Assert.AreEqual(40, events[3].RestorePctBefore);
            Assert.AreEqual("tool_box", events[2].UnlockGen, "주문 3 완료 시 공구 상자 해금");
            Assert.IsTrue(events.Where((e, i) => i != 2).All(e => !e.HasUnlock));
            CollectionAssert.AreEqual(new[] { 2, 3 }, events[0].NewlyOpened.Select(o => o.OrderNo).ToArray());
            Assert.IsTrue(events.Take(5).All(e => !e.VillageCompleted));
            Assert.IsTrue(events[5].VillageCompleted);
            Assert.AreEqual(115, _gold.Amount, "마을 1 주문 골드 합 115 (레벨 §2)");
        }

        [Test]
        public void OrderNeedingLockedGenerator_WaitsUntilUnlockOrderCompleted()
        {
            // 마을 1: 주문 3 이 공구 상자(B)를 연다 → 판자(B)가 필요한 주문 4 는 주문 3 완료 전까지 열리지 않는다
            _orders.StartVillage();
            Deliver(1);
            Deliver(2);
            CollectionAssert.AreEqual(new[] { 3 }, OpenNos, "주문 4(판자)는 공구 상자가 열릴 때까지 대기");
            Assert.IsTrue(_orders.Progress.IsWaitingForGenerator(_orders.Progress.GetOrder(4)));
            Deliver(3);
            CollectionAssert.AreEqual(new[] { 4, 5 }, OpenNos, "주문 3 완료(공구 상자 해금) → 주문 4·5 열림");
            Assert.IsFalse(_orders.Progress.IsWaitingForGenerator(_orders.Progress.GetOrder(4)));
        }

        [Test]
        public void Restore_KeepsCompletedAndOpen_CappedAtMax()
        {
            var p = new OrderProgress(_config, "V01", _db.GetOrders("V01"));
            p.Restore(new[] { 1, 2 }, new[] { 3, 4, 5 });
            CollectionAssert.AreEqual(new[] { 1, 2 }, p.CompletedOrderNos);
            CollectionAssert.AreEqual(new[] { 3, 4 }, p.OpenOrderNos);
            Assert.AreEqual(25, p.RestorePct);
        }

        [Test]
        public void OpenCounts_ReadFromConfig()
        {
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
