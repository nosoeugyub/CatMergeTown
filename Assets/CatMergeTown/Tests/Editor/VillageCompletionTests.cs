using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-018 완료 기준: 마을 완료 처리(주문 보상·스테이지 보상 1회, 완료 기록, 다음 마을 해금),
    /// 마을 데이터 삭제(보드·주문·생산기·인벤토리 내용물·증강·리롤)와 유지 항목(에너지·골드·슬롯 수), 재방문 불가.
    /// 실제 데이터 테이블(villages.csv stage_gold 50·stage_energy 10)을 읽는다.
    /// </summary>
    public class VillageCompletionTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private double _now = 1_800_000_000d;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        /// <summary>마을 1개 진행 묶음 (서비스만, 화면 없음).</summary>
        private sealed class Run
        {
            public BoardModel Board;
            public EnergyService Energy;
            public GoldWallet Gold;
            public OrderService Orders;
            public RestoreService Restore;
            public AugmentService Augments;
            public MemoryAugmentStateStore AugmentStore;
            public VillageProgressService Progress;
            public MemoryVillageProgressStore ProgressStore;
            public VillageCompletionService Completion;
            public readonly List<VillageCompletionResult> Completed = new List<VillageCompletionResult>();
            public readonly List<OrderCompletedEvent> OrderEvents = new List<OrderCompletedEvent>();
        }

        private Run Start(string village, MemoryVillageProgressStore progressStore = null, EnergyService energy = null,
            GoldWallet gold = null)
        {
            var run = new Run
            {
                Board = BoardSetup.CreateStartBoard(_db),
                Energy = energy ?? new EnergyService(_config, () => _now, new MemoryEnergyStateStore()),
                Gold = gold ?? new GoldWallet(),
                AugmentStore = new MemoryAugmentStateStore(),
                ProgressStore = progressStore ?? new MemoryVillageProgressStore(),
            };
            run.Augments = new AugmentService(_db, village, run.AugmentStore);
            run.Orders = new OrderService(_db, village, run.Board, run.Energy, run.Gold) { RewardModifiers = run.Augments };
            run.Restore = new RestoreService(_db, run.Orders) { StageRewardModifiers = run.Augments };
            run.Progress = new VillageProgressService(_db, run.ProgressStore);
            run.Completion = new VillageCompletionService(run.Progress, run.Gold, run.Energy);
            run.Completion.Attach(run.Restore);
            run.Completion.Completed += run.Completed.Add;
            run.Orders.OrderCompleted += run.OrderEvents.Add;
            run.Orders.StartVillage();
            return run;
        }

        private static void Deliver(OrderService orders, BoardModel board, int orderNo)
        {
            foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(orderNo)))
                for (int i = 0; i < r.Count; i++)
                {
                    Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                    Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                }
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(orderNo), $"주문 {orderNo} 납품");
        }

        /// <summary>열린 주문을 앞에서부터 한 바퀴(모든 주문 1회) 납품한다. 주문은 끝나지 않으므로 마을 완료는 따로 (12-04).</summary>
        private static void DeliverAll(OrderService orders, BoardModel board)
        {
            int guard = 0;
            while (!orders.Progress.AllCompleted && guard++ < 50) Deliver(orders, board, orders.Progress.PreferredOpenOrder.OrderNo);
            Assert.IsTrue(orders.Progress.AllCompleted);
        }

        /// <summary>골드 계산에 영향을 주지 않는(수익 갈래가 아닌) 마을 1 증강.</summary>
        private AugmentRow NonProfitAugment() =>
            _db.GetVillageAugments("V01").Concat(_db.GetFallbackAugments()).First(a => a.Branch != AugmentBranch.Profit);

        // ───────── 데이터 ─────────

        [Test]
        public void Village1_StageReward_Is50Gold_10Energy()
        {
            var v = _db.GetVillage("V01");
            Assert.AreEqual(50, v.StageGold);
            Assert.AreEqual(10, v.StageEnergy);
            Assert.AreEqual("V01", _db.Villages[0].VillageId, "마을 순서 = villages.csv 행 순서");
            Assert.AreEqual("V02", _db.Villages[1].VillageId);
        }

        [Test]
        public void NewProgress_UnlocksOnlyFirstVillage()
        {
            var p = new VillageProgressService(_db, new MemoryVillageProgressStore());
            Assert.IsTrue(p.CanEnter("V01"));
            Assert.IsFalse(p.IsUnlocked("V02"));
            Assert.IsFalse(p.CanEnter("V02"));
            Assert.AreEqual("V01", p.CurrentVillageId);
        }

        // ───────── 완료 기준 1: 보상 각 1회 ─────────

        [Test]
        public void Village1_Orders_GiveOrderRewardOnly_UnlockBuilding_GivesStageRewardOnce()
        {
            // 12-04 T-105: 주문은 끝나지 않는다 → 주문 보상만. 마을 완료(스테이지 보상·다음 마을)는 섬 홈 해금 건물을 고칠 때 1회.
            var run = Start("V01");
            int energyStart = run.Energy.Current;
            var orders = _db.GetOrders("V01");

            for (int n = 0; n < orders.Count; n++)
            {
                int no = run.Orders.Progress.PreferredOpenOrder.OrderNo;
                int goldBefore = run.Gold.Amount;
                int energyBefore = run.Energy.Current;
                Deliver(run.Orders, run.Board, no);
                var order = _db.GetOrder("V01", no);
                Assert.AreEqual(order.Gold, run.Gold.Amount - goldBefore);
                Assert.AreEqual(order.Energy, run.Energy.Current - energyBefore);
            }
            Assert.IsTrue(run.Orders.Progress.AllCompleted);
            Assert.AreEqual(0, run.Completed.Count, "주문을 다 끝내도 마을 완료가 아니다");
            Assert.IsNotEmpty(run.Orders.OpenOrders, "주문은 계속 나온다");

            int savesBefore = run.ProgressStore.SaveCount;
            Assert.IsTrue(run.Restore.CompleteVillage(), "해금 건물(선장집)을 고쳤다");
            Assert.AreEqual(1, run.Completed.Count);
            Assert.AreEqual(50, run.Completed[0].StageGoldGranted);
            Assert.AreEqual(10, run.Completed[0].StageEnergyGranted);
            Assert.AreEqual(1, run.ProgressStore.SaveCount - savesBefore, "완료 기록·다음 마을 해금을 한 번에 저장");
            Assert.AreEqual(orders.Sum(o => o.Gold) + 50, run.Gold.Amount);
            Assert.AreEqual(energyStart + orders.Sum(o => o.Energy) + 10, run.Energy.Current);

            // 같은 완료를 다시 처리해도 보상을 다시 주지 않는다.
            int gold = run.Gold.Amount, energy = run.Energy.Current;
            Assert.IsFalse(run.Restore.CompleteVillage());
            Assert.IsFalse(run.Completion.TryComplete(new VillageCompletedEvent("V01", 50, 10), out _));
            Assert.AreEqual(gold, run.Gold.Amount);
            Assert.AreEqual(energy, run.Energy.Current);
            Assert.AreEqual(1, run.Completed.Count);
        }

        [Test]
        public void AfterRestart_CompletedVillage_IsNotRewardedAgain_AndPendingCleanupRemains()
        {
            var store = new MemoryVillageProgressStore();
            var run = Start("V01", store);
            DeliverAll(run.Orders, run.Board);
            Assert.IsTrue(run.Restore.CompleteVillage(), "해금 건물을 고쳤다");

            // 앱 재시작 (연출 중 꺼짐): 저장본에서 다시 읽는다.
            var progress = new VillageProgressService(_db, store);
            Assert.IsTrue(progress.IsCompleted("V01"));
            Assert.IsTrue(progress.HasPendingCleanup);
            Assert.AreEqual("V01", progress.PendingCleanupVillageId);
            Assert.AreEqual("V02", progress.CurrentVillageId, "다시 켜면 로비(다음 마을) 기준");

            var gold = new GoldWallet(100);
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            var completion = new VillageCompletionService(progress, gold, energy);
            int e0 = energy.Current;
            Assert.IsFalse(completion.TryComplete(new VillageCompletedEvent("V01", 50, 10), out _));
            Assert.AreEqual(100, gold.Amount);
            Assert.AreEqual(e0, energy.Current);

            progress.MarkCleanupDone("V01");
            Assert.IsFalse(new VillageProgressService(_db, store).HasPendingCleanup);
        }

        // ───────── 완료 기준 2·3: 삭제와 유지 ─────────

        [Test]
        public void Cleanup_ClearsAugmentsRerolls_KeepsBoardGeneratorsInventory()
        {
            var run = Start("V01");
            var genStore = new MemoryGeneratorStateStore();
            var gens = new GeneratorService(_db, run.Board, run.Energy, () => _now, "V01", genStore);
            Assert.AreEqual(ProduceResult.Produced, gens.Tap(gens.GeneratorIds[0]));
            Assert.IsTrue(genStore.TryLoad(GeneratorService.StoreKey, out var savedGens) && savedGens.Count > 0);

            var inventory = new VillageInventory(_config, purchasedSlots: 2);
            Assert.AreEqual(InventoryAddResult.Added, inventory.TryAdd(BoardPiece.CreateItem(new ItemRef("A", 1))));
            int capacity = inventory.Capacity;

            var aug = NonProfitAugment();
            Assert.AreEqual(AugmentSelectResult.Selected, run.Augments.Select(aug.AugId));
            Assert.IsTrue(run.Augments.TryUseReroll());
            Assert.IsTrue(run.AugmentStore.TryLoad("V01", out _), "마을 기록 (리롤)");
            Assert.IsTrue(run.AugmentStore.TryLoad(AugmentService.CollectionKey, out var owned));
            Assert.AreEqual(1, owned.selectedIds.Count, "12-06: 얻은 증강은 전체 보관함에");

            DeliverAll(run.Orders, run.Board);
            int pieces = run.Board.Pieces().Count();
            Assert.Greater(pieces, 0, "생산기·생산 아이템이 보드에 있다");
            int energy = run.Energy.Current;
            int gold = run.Gold.Amount;
            Assert.Greater(energy, run.Energy.Max, "상한 초과 에너지");

            VillageDataCleaner.Clear(new VillageDataRefs
            {
                VillageId = "V01",
                Board = run.Board,
                Inventory = inventory,
                Generators = gens,
                Augments = run.Augments,
            });

            // 12-06: 보드는 게임 전체 1개 — 보드·생산기·인벤토리는 다음 마을로 이어진다
            Assert.AreEqual(pieces, run.Board.Pieces().Count(), "보드 유지");
            Assert.IsTrue(genStore.TryLoad(GeneratorService.StoreKey, out _), "생산기 상태 유지");
            Assert.AreEqual(1, inventory.Count, "인벤토리 내용물 유지");
            Assert.AreEqual(capacity, inventory.Capacity, "슬롯 수 유지");
            Assert.AreEqual(2, inventory.PurchasedSlots, "구매 슬롯 유지");
            Assert.IsFalse(run.AugmentStore.TryLoad("V01", out _), "마을별 기록(남은 리롤) 삭제");

            // 12-06: 증강은 영구 보유 — 새로 만들어도 보유·장착은 남고 리롤만 처음 상태.
            var fresh = new AugmentService(_db, "V01", run.AugmentStore);
            CollectionAssert.AreEqual(new[] { aug.AugId }, fresh.SelectedIds.ToArray(), "보유 유지");
            Assert.IsTrue(fresh.IsEquipped(aug.AugId), "장착 유지");
            Assert.AreEqual(_config.rerollPerVillage, fresh.RerollsLeft);

            Assert.AreEqual(energy, run.Energy.Current, "에너지 유지 (상한 초과분 포함)");
            Assert.AreEqual(gold, run.Gold.Amount, "골드 유지");
        }

        // ───────── 완료 기준 2·3·4: 화면 연결 (BoardScreenController) ─────────

        [Test]
        public void Screen_CompleteVillage1_ClearsVillageData_KeepsEnergyGold_UnlocksVillage2_NoReentry()
        {
            var root = new GameObject("SafeAreaRoot", typeof(RectTransform));
            _cleanup.Add(root);
            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(root.transform, false);
            var view = viewGo.AddComponent<BoardView>();
            var generators = viewGo.AddComponent<BoardGeneratorController>();
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            generators.Energy = energy;
            view.StartVillage(_db, "V01");

            var augStore = new MemoryAugmentStateStore();
            var progressStore = new MemoryVillageProgressStore();
            var controller = root.AddComponent<BoardScreenController>();
            controller.Board = view;
            controller.AugmentStore = augStore;
            controller.PlaytestLog = null;
            controller.VillageProgress = new VillageProgressService(_db, progressStore);
            controller.Connect();
            Assert.IsNotNull(controller.Orders);

            VillageCompletionResult? recorded = null;
            string left = null;
            controller.VillageCompletionRecorded += r => recorded = r;
            controller.VillageLeft += id => left = id;

            // 증강 1개 선택 + 리롤 사용 (삭제 대상)
            var aug = NonProfitAugment();
            controller.Augments.Select(aug.AugId);
            controller.Augments.TryUseReroll();
            Assert.IsTrue(augStore.TryLoad("V01", out _));

            DeliverAll(controller.Orders, view.Model);
            Assert.IsFalse(recorded.HasValue, "주문만으로는 끝나지 않는다");
            Assert.IsTrue(controller.CompleteVillageFromHome("V01"), "섬 홈 해금 건물을 고쳤다");
            Assert.IsTrue(recorded.HasValue);
            Assert.AreEqual("V02", recorded.Value.NextVillageId);
            Assert.IsTrue(controller.IsAwaitingLeave);
            int energyAfter = energy.Current;
            int goldAfter = controller.Gold.Amount;
            Assert.Greater(energyAfter, energy.Max);
            Assert.AreEqual(_db.GetOrders("V01").Sum(o => o.Gold) + 50, goldAfter);

            int pieces = view.Model.Pieces().Count();
            Assert.IsTrue(controller.LeaveCompletedVillage());
            Assert.AreEqual("V01", left);
            Assert.IsFalse(controller.IsAwaitingLeave);
            Assert.AreEqual(pieces, view.Model.Pieces().Count(), "12-06: 보드는 그대로 (다음 마을로 이어진다)");
            Assert.IsNull(controller.Orders, "주문 진행 삭제");
            Assert.IsNull(controller.Augments, "증강 서비스 해제");
            Assert.IsFalse(augStore.TryLoad("V01", out _), "마을별 기록(남은 리롤) 삭제");
            Assert.IsTrue(augStore.TryLoad(AugmentService.CollectionKey, out _), "12-06: 보유 증강은 남는다");
            Assert.AreEqual(energyAfter, energy.Current, "에너지 유지 (상한 초과분 포함)");
            Assert.AreEqual(goldAfter, controller.Gold.Amount, "골드 유지");

            var progress = controller.VillageProgress;
            Assert.IsTrue(progress.IsCompleted("V01"));
            Assert.IsFalse(progress.HasPendingCleanup);
            Assert.IsTrue(progress.CanEnter("V02"), "마을 2 해금");
            Assert.IsFalse(progress.CanEnter("V01"), "완료한 마을 1 재입장 불가");
            Assert.IsFalse(progress.TryEnter("V01"));

            // 마을 1을 다시 시작하려 해도 주문·보상이 시작되지 않는다.
            view.StartVillage(_db, "V01");
            Assert.IsNull(controller.Orders, "완료한 마을은 시작되지 않는다");
            Assert.AreEqual(pieces, view.Model.Pieces().Count());
            Assert.AreEqual(goldAfter, controller.Gold.Amount);

            // 마을 2 입장: 에너지·골드·보드는 그대로 이어진다.
            var board1 = view.Model;
            view.StartVillage(_db, "V02");
            Assert.AreSame(board1, view.Model, "12-06: 같은 보드");
            Assert.AreEqual(pieces, view.Model.Pieces().Count());
            Assert.IsNotNull(controller.Orders);
            Assert.AreEqual("V02", controller.Orders.VillageId);
            Assert.AreEqual("V02", progress.CurrentVillageId);
            Assert.AreEqual(energyAfter, energy.Current);
            Assert.AreEqual(goldAfter, controller.Gold.Amount);
            Assert.AreEqual(1, controller.Augments.SelectedIds.Count, "12-06: 마을 1에서 얻은 증강을 그대로 가지고 온다");
            Assert.IsTrue(controller.Augments.IsEquipped(aug.AugId));
            Assert.AreEqual(_config.rerollPerVillage, controller.Augments.RerollsLeft);
        }
    }
}
