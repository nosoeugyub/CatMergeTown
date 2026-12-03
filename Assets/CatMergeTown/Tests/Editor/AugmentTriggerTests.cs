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
    /// T-015 완료 기준: 증강 등장 시점 (M7) — 첫 마을 주문 1 직후, 2번째 마을 입장 직후,
    /// 12-03: 스페셜 가구·특이 건물 수리마다 (special:n, 다음 보드 입장 때 따라잡기),
    /// 기준을 한 번에 여러 개 넘기면 순서대로 연속 표시(다음 후보는 앞 선택 적용 뒤 추첨).
    /// 실제 데이터 테이블(villages.csv augment_thresholds = after_order:1;special:1;special:2 / entry;special:1;special:2)을 읽는다.
    /// 복구율 기준(n%) 엔진 테스트는 예전 데이터(after_order:1;50 / entry;50)를 넣어 확인한다.
    /// </summary>
    public class AugmentTriggerTests
    {
        private static readonly string[] Villages = { "V01", "V02" };

        private GameConfig _config;
        private GameDatabase _db;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _db = Load(ReadTable("villages.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            AugmentTriggerService.SpecialRepairCounter = null;
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private const string V01Now = "after_order:1;special:1;special:2";
        private const string V02Now = "entry;special:1;special:2";

        /// <summary>12-03 이전 데이터 (복구율 50% 증강) — 복구율 기준 엔진 테스트용.</summary>
        private GameDatabase LegacyPctDb() =>
            Load(ReadTable("villages.csv").Replace(V01Now, "after_order:1;50").Replace(V02Now, "entry;50"));

        private GameDatabase Load(string villagesCsv)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villagesCsv, ReadTable("orders.csv"), ReadTable("augments.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            return db;
        }

        /// <summary>마을 1개 진행 묶음 (보드·주문·증강·트리거).</summary>
        private sealed class Run
        {
            public GameDatabase Db;
            public string Village;
            public BoardModel Board;
            public OrderService Orders;
            public AugmentService Augments;
            public AugmentTriggerService Triggers;
            public IRandomSource Random;
            public readonly List<AugmentRequest> Opened = new List<AugmentRequest>();

            /// <summary>RequestOpened 를 받은 순간의 상태 (다음 후보가 앞 선택 뒤 뽑히는지 확인용).</summary>
            public readonly List<(int selected, int pendingCandidates)> OpenedState = new List<(int, int)>();

            public void Deliver(int orderNo)
            {
                var order = Db.GetOrder(Village, orderNo);
                foreach (var r in order.Req)
                    for (int i = 0; i < r.Count; i++)
                    {
                        Assert.IsTrue(Board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                        Assert.IsTrue(Board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                    }
                Assert.AreEqual(DeliverResult.Delivered, Orders.TryDeliver(orderNo), $"{Village} 주문 {orderNo} 납품");
            }

            /// <summary>대기 중 요청을 모두 첫 후보로 고른다. 고른 ID 를 돌려준다.</summary>
            public List<string> ChooseAllPending()
            {
                var picked = new List<string>();
                int guard = 0;
                while (Triggers.HasPendingRequest && guard++ < 10)
                {
                    var c = Triggers.OpenCurrent(Random);
                    Assert.IsNotEmpty(c, "후보가 있어야 한다 (대체 풀)");
                    Assert.AreEqual(AugmentSelectResult.Selected, Triggers.Choose(c[0].AugId));
                    picked.Add(c[0].AugId);
                }
                return picked;
            }
        }

        private Run Start(string village, GameDatabase db = null, IAugmentStateStore store = null, int seed = 7,
            bool enter = true, IEnumerable<int> restoreCompleted = null)
        {
            db = db ?? _db;
            var board = new BoardModel(_config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            var augments = new AugmentService(db, village, store ?? new MemoryAugmentStateStore());
            var orders = new OrderService(db, village, board, energy, new GoldWallet())
            {
                RewardModifiers = augments,
                RequirementModifiers = augments,
                ReturnModifiers = augments,
            };
            orders.StartVillage();
            if (restoreCompleted != null)
            {
                var done = restoreCompleted.ToList();
                var open = db.GetOrders(village).Select(o => o.OrderNo).Where(n => !done.Contains(n)).Take(2).ToList();
                orders.Progress.Restore(done, open);
            }
            var run = new Run
            {
                Db = db, Village = village, Board = board, Orders = orders, Augments = augments,
                Triggers = new AugmentTriggerService(db, orders, augments),
                Random = new SeededRandom(seed),
            };
            run.Triggers.RequestOpened += r =>
            {
                run.Opened.Add(r);
                run.OpenedState.Add((run.Augments.SelectedIds.Count, run.Augments.PendingCandidateIds.Count));
            };
            if (enter) run.Triggers.EnterVillage();
            return run;
        }

        /// <summary>동시 주문 규칙으로 가능한 모든 완료 순서.</summary>
        private List<int[]> AllCompletionOrders(string village)
        {
            var result = new List<int[]>();
            void Explore(List<int> prefix)
            {
                var run = Start(village);
                foreach (int no in prefix)
                {
                    run.Deliver(no);
                    run.ChooseAllPending();
                }
                var open = run.Orders.Progress.OpenOrderNos;
                if (open.Count == 0)
                {
                    result.Add(prefix.ToArray());
                    return;
                }
                foreach (int no in open) Explore(new List<int>(prefix) { no });
            }
            Explore(new List<int>());
            return result;
        }

        // ───────── 데이터 ─────────

        [Test]
        public void Data_Thresholds_MatchLevelTable()
        {
            var v1 = _db.GetVillage("V01").AugmentThresholds;
            Assert.AreEqual(3, v1.Count);
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, v1[0].Kind);
            Assert.AreEqual(1, v1[0].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[1].Kind);
            Assert.AreEqual(1, v1[1].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[2].Kind);
            Assert.AreEqual(2, v1[2].Value);

            var v2 = _db.GetVillage("V02").AugmentThresholds;
            Assert.AreEqual(3, v2.Count);
            Assert.AreEqual(AugmentTriggerKind.Entry, v2[0].Kind);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[1].Kind);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[2].Kind);
            CollectionAssert.IsEmpty(v1.Concat(v2).Where(t => t.Kind == AugmentTriggerKind.RestorePct), "복구율 증강은 없다 (12-03)");
        }

        // ───────── 완료 기준 1: 마을 1 주문 1 납품 직후 첫 증강 ─────────

        [Test]
        public void Village1_FirstAugmentOpens_RightAfterOrder1Delivered()
        {
            var run = Start("V01");
            Assert.IsFalse(run.Triggers.HasPendingRequest, "첫 마을은 입장 증강이 없다 (튜토리얼 후)");
            CollectionAssert.IsEmpty(run.Opened);

            int openedDuringDeliver = -1;
            run.Orders.OrderCompleted += _ => openedDuringDeliver = run.Opened.Count; // 같은 납품 처리 안에서 열린다
            run.Deliver(1);

            Assert.AreEqual(1, run.Opened.Count, "주문 1 납품 직후 증강 선택 1회");
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, run.Opened[0].Threshold.Kind);
            Assert.AreEqual(1, run.Opened[0].Sequence);
            Assert.IsFalse(run.Opened[0].IsEntry);
            Assert.IsTrue(run.Triggers.HasPendingRequest);
            Assert.AreEqual(1, openedDuringDeliver, "납품 이벤트 처리 중(직후)에 요청이 열린다");

            var c = run.Triggers.OpenCurrent(run.Random);
            Assert.AreEqual(_config.augmentCandidateCount, c.Count);
        }

        // ───────── 완료 기준 2: 마을 2 입장 직후 보드 조작 전 ─────────

        [Test]
        public void Village2_EntryAugmentOpens_OnEnter_BeforeAnyBoardAction()
        {
            var run = Start("V02", enter: false);
            Assert.IsFalse(run.Triggers.HasPendingRequest);
            run.Triggers.EnterVillage();

            Assert.AreEqual(1, run.Opened.Count, "입장 직후 증강 선택");
            Assert.IsTrue(run.Opened[0].IsEntry);
            Assert.AreEqual(1, run.Opened[0].Sequence);
            Assert.AreEqual(0, run.Orders.Progress.CompletedCount, "아직 아무 조작도 하지 않았다");
            Assert.IsTrue(run.Triggers.HasPendingRequest);

            run.ChooseAllPending();
            Assert.IsFalse(run.Triggers.HasPendingRequest);
            Assert.AreEqual(1, run.Augments.SelectedIds.Count);

            run.Triggers.EnterVillage(); // 다시 불러도 입장 증강은 1회
            Assert.AreEqual(1, run.Opened.Count);
        }

        [Test]
        public void Village2_BoardScreen_BlocksBoardUntilEntryAugmentChosen()
        {
            var root = new GameObject("SafeAreaRoot", typeof(RectTransform));
            _cleanup.Add(root);
            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(root.transform, false);
            var view = viewGo.AddComponent<BoardView>();
            var generators = viewGo.AddComponent<BoardGeneratorController>();
            double now = 1_800_000_000d;
            generators.Energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            view.VillageId = "V02";
            view.Bind(_db, BoardSetup.CreateForVillage(_db, "V02"));

            var controller = root.AddComponent<BoardScreenController>();
            controller.Board = view;
            controller.AugmentStore = new MemoryAugmentStateStore();
            var requests = new List<AugmentRequest>();
            controller.AugmentSelectionRequested += requests.Add; // 선택 화면 역할
            controller.Connect();

            Assert.AreEqual(1, requests.Count, "마을 연결(입장) 중에 입장 증강 요청");
            Assert.IsTrue(requests[0].IsEntry);
            Assert.IsTrue(controller.IsBoardBlockedByAugment, "선택 전에는 보드 조작을 막는다");
            var group = viewGo.GetComponent<CanvasGroup>();
            Assert.IsNotNull(group);
            Assert.IsFalse(group.blocksRaycasts);

            var c = controller.AugmentTriggers.OpenCurrent(new SeededRandom(3));
            Assert.AreEqual(AugmentSelectResult.Selected, controller.AugmentTriggers.Choose(c[0].AugId));
            Assert.IsFalse(controller.IsBoardBlockedByAugment);
            Assert.IsTrue(group.blocksRaycasts);
            Assert.IsTrue(controller.Augments.IsSelected(c[0].AugId));
        }

        // ───────── 완료 기준 3: 복구율 50% 이상이 되는 순간 1회 ─────────

        [TestCase("V01")]
        [TestCase("V02")]
        public void RestorePct50_OpensSecondAugmentOnce(string village)
        {
            var run = Start(village, LegacyPctDb()); // V02: 입장 증강
            run.Deliver(1); // V01: 튜토리얼 후 증강
            Assert.AreEqual(1, run.Opened.Count);
            run.ChooseAllPending();

            foreach (int no in new[] { 2, 3 })
            {
                run.Deliver(no);
                Assert.Less(run.Orders.Progress.RestorePct, 50);
                Assert.AreEqual(1, run.Opened.Count, "50% 전에는 열리지 않는다");
            }

            run.Deliver(4); // 40% → 55%
            Assert.GreaterOrEqual(run.Orders.Progress.RestorePct, 50);
            Assert.AreEqual(2, run.Opened.Count, "50% 를 넘는 순간 두 번째 증강");
            Assert.AreEqual(AugmentTriggerKind.RestorePct, run.Opened[1].Threshold.Kind);
            Assert.AreEqual(2, run.Opened[1].Sequence);
            run.ChooseAllPending();

            run.Deliver(5);
            run.Deliver(6);
            Assert.AreEqual(2, run.Opened.Count, "50% 이후에는 다시 열리지 않는다");
            Assert.IsFalse(run.Triggers.HasPendingRequest);
        }

        // ───────── 완료 기준 4: 기준 2개를 한 번에 넘김 ─────────

        [Test]
        public void TwoThresholdsAtOnce_OpenTwiceInOrder_SecondDrawnAfterFirstApplied()
        {
            // 테스트 데이터: V01 기준을 20%·25% 로 바꾼다 → 주문 2(10%→25%) 납품 한 번에 둘 다 넘는다.
            string villages = ReadTable("villages.csv").Replace(V01Now, "20;25");
            var db = Load(villages);
            Assert.AreEqual(2, db.GetVillage("V01").AugmentThresholds.Count);

            for (int seed = 1; seed <= 30; seed++)
            {
                var run = Start("V01", db, seed: seed);
                run.Deliver(1);
                CollectionAssert.IsEmpty(run.Opened, "10% 에서는 열리지 않는다");

                run.Deliver(2);
                Assert.AreEqual(1, run.Opened.Count, "한 번에 하나씩 연다");
                Assert.AreEqual(2, run.Triggers.PendingCount, "두 기준 모두 큐에 있다");
                Assert.AreEqual(20, run.Opened[0].Threshold.Value, "데이터 순서대로");

                var first = run.Triggers.OpenCurrent(run.Random);
                string firstPick = first[0].AugId;
                Assert.AreEqual(AugmentSelectResult.Selected, run.Triggers.Choose(firstPick));

                Assert.AreEqual(2, run.Opened.Count, "첫 선택 직후 두 번째 선택 화면이 이어서 열린다");
                Assert.AreEqual(25, run.Opened[1].Threshold.Value);
                Assert.AreEqual(2, run.Opened[1].Sequence);
                Assert.AreEqual(1, run.OpenedState[1].selected, "두 번째가 열릴 때 첫 선택은 이미 적용됐다");
                Assert.AreEqual(0, run.OpenedState[1].pendingCandidates, "두 번째 후보는 아직 뽑지 않았다 (적용 뒤 추첨)");

                var second = run.Triggers.OpenCurrent(run.Random);
                Assert.IsNotEmpty(second);
                CollectionAssert.DoesNotContain(second.Select(a => a.AugId).ToList(), firstPick,
                    "두 번째 후보는 첫 선택을 적용한 상태(이미 고른 증강 제외)로 뽑힌다");
                Assert.AreEqual(AugmentSelectResult.Selected, run.Triggers.Choose(second[0].AugId));
                Assert.IsFalse(run.Triggers.HasPendingRequest);
                Assert.AreEqual(2, run.Augments.SelectedIds.Count);
            }
        }

        // ───────── 완료 기준 5: 주문만으로는 마을당 1회 (나머지는 스페셜 수리) ─────────

        [TestCase("V01")]
        [TestCase("V02")]
        public void EachVillage_OrdersAlone_GiveOnlyFirstSelection_InEveryCompletionOrder(string village)
        {
            var orders = AllCompletionOrders(village);
            Assert.Greater(orders.Count, 1, "동시 주문 2개라 완료 순서가 여러 가지");
            foreach (var seq in orders)
            {
                var run = Start(village);
                run.ChooseAllPending();
                foreach (int no in seq)
                {
                    run.Deliver(no);
                    run.ChooseAllPending();
                }
                string path = string.Join(",", seq);
                Assert.AreEqual(1, run.Opened.Count, $"{village} [{path}] 주문만으로는 첫 증강 1회 (복구율 증강 없음)");
                Assert.AreEqual(1, run.Augments.SelectedIds.Count, $"{village} [{path}]");
                Assert.AreEqual(3, run.Triggers.TotalRequests, "첫 증강 1 + 스페셜 2");
                Assert.AreEqual(1, run.Triggers.ResolvedCount);
            }
        }

        // ───────── 12-03: 스페셜 가구·특이 건물 수리마다 증강 ─────────

        [Test]
        public void Threshold_ParsesSpecial()
        {
            Assert.IsTrue(AugmentThreshold.TryParse("special:2", out var th));
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, th.Kind);
            Assert.AreEqual(2, th.Value);
            Assert.IsFalse(AugmentThreshold.TryParse("special:x", out _));
        }

        [TestCase("V01")]
        [TestCase("V02")]
        public void SpecialRepair_OpensAugment_OnNextEntry_OncePerSpecial(string village)
        {
            int specials = 0;
            AugmentTriggerService.SpecialRepairCounter = v => v == village ? specials : 0;
            var run = Start(village);
            run.Deliver(1);
            run.ChooseAllPending();
            Assert.AreEqual(1, run.Opened.Count, "첫 증강만");
            run.Deliver(2);
            run.Triggers.EnterVillage();
            Assert.AreEqual(1, run.Opened.Count, "스페셜을 안 고쳤으면 다시 들어가도 열리지 않는다");

            specials = 1; // 섬 홈에서 스페셜 1개 수리 → [머지] 로 보드 입장
            run.Triggers.EnterVillage();
            Assert.AreEqual(2, run.Opened.Count, "스페셜 수리 뒤 입장하면 증강 선택");
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, run.Opened[1].Threshold.Kind);
            Assert.AreEqual(1, run.Opened[1].Threshold.Value);
            run.ChooseAllPending();
            run.Triggers.EnterVillage();
            Assert.AreEqual(2, run.Opened.Count, "같은 스페셜로 두 번 열리지 않는다");

            specials = 2;
            run.Deliver(3);
            Assert.AreEqual(2, run.Opened.Count, "주문 납품으로는 열리지 않는다 (보드 입장 때만)");
            run.Triggers.EnterVillage();
            Assert.AreEqual(3, run.Opened.Count, "두 번째 스페셜");
            Assert.AreEqual(3, run.Opened[2].Sequence);
            run.ChooseAllPending();
            Assert.AreEqual(3, run.Augments.SelectedIds.Count, "3택1 후보가 끝까지 있다");
        }

        [Test]
        public void SpecialRepair_TwoAtOnce_OpenInOrder()
        {
            AugmentTriggerService.SpecialRepairCounter = v => 2;
            var run = Start("V02");
            Assert.AreEqual(1, run.Opened.Count, "한 번에 하나씩");
            Assert.AreEqual(3, run.Triggers.PendingCount, "입장 + 스페셜 2 가 모두 큐에");
            Assert.AreEqual(3, run.ChooseAllPending().Count);
        }

        [Test]
        public void SpecialRepair_NoCounter_CountsZero()
        {
            AugmentTriggerService.SpecialRepairCounter = null;
            Assert.AreEqual(0, AugmentTriggerService.SpecialRepairsDone("V01"));
        }

        // ───────── 저장 복원·예외 ─────────

        [Test]
        public void Restore_PendingRequestAndCandidates_ReopenWithoutRedraw()
        {
            var store = new MemoryAugmentStateStore();
            var run = Start("V01", store: store);
            run.Deliver(1);
            var shown = run.Triggers.OpenCurrent(run.Random).Select(a => a.AugId).ToList();

            // 앱 재시작: 주문 1 완료 상태로 복원
            var again = Start("V01", store: store, seed: 999, restoreCompleted: new[] { 1 });
            Assert.AreEqual(1, again.Opened.Count, "대기 중이던 증강 화면을 다시 연다");
            Assert.AreEqual(1, again.Opened[0].Sequence);
            Assert.AreEqual(1, again.Triggers.PendingCount, "같은 기준을 두 번 넣지 않는다");
            CollectionAssert.AreEqual(shown, again.Triggers.OpenCurrent(again.Random).Select(a => a.AugId).ToList(),
                "같은 후보 (다시 뽑지 않음)");
        }

        [Test]
        public void Choose_RejectsWithoutRequestOrOutsideCandidates()
        {
            var run = Start("V01");
            Assert.AreEqual(AugmentSelectResult.NoRequest, run.Triggers.Choose("A1"));
            run.Deliver(1);
            var c = run.Triggers.OpenCurrent(run.Random).Select(a => a.AugId).ToList();
            string outside = _db.Augments.Select(a => a.AugId).First(id => !c.Contains(id) && _db.GetAugment(id).Pool == "V01");
            Assert.AreEqual(AugmentSelectResult.NotCandidate, run.Triggers.Choose(outside));
            Assert.IsTrue(run.Triggers.HasPendingRequest);
            Assert.AreEqual(0, run.Augments.SelectedIds.Count);
        }

        [Test]
        public void Reroll_KeepsSameRequest()
        {
            var run = Start("V02");
            run.Triggers.OpenCurrent(run.Random);
            Assert.IsTrue(run.Triggers.TryReroll(run.Random, out var rerolled));
            Assert.IsNotEmpty(rerolled);
            Assert.AreEqual(1, run.Triggers.PendingCount);
            Assert.AreEqual(1, run.Opened.Count, "리롤은 요청을 새로 만들지 않는다");
            Assert.IsFalse(run.Triggers.TryReroll(run.Random, out _), "리롤은 마을당 1회");
        }
    }
}
