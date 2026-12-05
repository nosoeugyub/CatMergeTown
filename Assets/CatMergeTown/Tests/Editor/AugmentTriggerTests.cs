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

        private const string V01Now = "after_order:1;special:1";
        private const string V02Now = "entry;special:1;special:2";

        /// <summary>12-03 이전 데이터 (복구율 50% 증강) — 복구율 기준 엔진 테스트용.</summary>
        private GameDatabase Load(string villagesCsv)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villagesCsv, ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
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

        /// <summary>동시 주문 규칙으로 가능한 모든 한 바퀴 완료 순서 (모든 주문을 한 번씩, 12-04 주문은 다시 나온다).</summary>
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
                if (run.Orders.Progress.AllCompleted)
                {
                    result.Add(prefix.ToArray());
                    return;
                }
                foreach (int no in run.Orders.Progress.OpenOrderNos.Where(n => !prefix.Contains(n)))
                    Explore(new List<int>(prefix) { no });
            }
            Explore(new List<int>());
            return result;
        }

        // ───────── 데이터 ─────────

        [Test]
        public void Data_Thresholds_MatchLevelTable()
        {
            // 12-06: 마을 1 = 튜토리얼(주문 1) + 증강 건물 1개, 마을 2 = 증강 건물 2개. 입장 증강 없음.
            var v1 = _db.GetVillage("V01").AugmentThresholds;
            Assert.AreEqual(2, v1.Count);
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, v1[0].Kind);
            Assert.AreEqual(1, v1[0].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[1].Kind);
            Assert.AreEqual(1, v1[1].Value);

            var v2 = _db.GetVillage("V02").AugmentThresholds;
            Assert.AreEqual(2, v2.Count);
            Assert.IsTrue(v2.All(t => t.Kind == AugmentTriggerKind.SpecialRepair));
            Assert.IsFalse(AugmentThreshold.TryParse("entry", out _), "12-06: 입장 증강 삭제");
            Assert.IsFalse(AugmentThreshold.TryParse("50", out _), "복구율 기준(숫자)은 없다 (12-04 복구율 삭제)");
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
        public void Village2_NoEntryAugment_OpensOnlyAfterAugmentBuilding()
        {
            int specials = 0;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? specials : 0;
            var run = Start("V02", enter: false);
            run.Triggers.EnterVillage();
            CollectionAssert.IsEmpty(run.Opened, "12-06: 마을 2 입장 증강 없음");

            specials = 1; // 섬 홈에서 재봉소(증강 건물) 수리
            run.Triggers.EnterVillage();
            Assert.AreEqual(1, run.Opened.Count);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, run.Opened[0].Threshold.Kind);
            Assert.IsFalse(run.Opened[0].IsEntry);
        }

        [Test]
        public void Village2_BoardScreen_BlocksBoardUntilAugmentChosen()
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
            view.Bind(_db, BoardSetup.CreateStartBoard(_db));
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? 1 : 0; // 12-06: 증강 건물 1개 수리 뒤 입장

            var controller = root.AddComponent<BoardScreenController>();
            controller.Board = view;
            controller.AugmentStore = new MemoryAugmentStateStore();
            var requests = new List<AugmentRequest>();
            controller.AugmentSelectionRequested += requests.Add; // 선택 화면 역할
            controller.Connect();

            Assert.AreEqual(1, requests.Count, "마을 연결(입장) 중에 증강 건물 증강 요청");
            Assert.IsFalse(requests[0].IsEntry);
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

        // ───────── 완료 기준 4: 기준 2개를 한 번에 넘김 ─────────

        [Test]
        public void TwoThresholdsAtOnce_OpenTwiceInOrder_SecondDrawnAfterFirstApplied()
        {
            // 테스트 데이터: V01 기준을 주문 2 뒤 2개로 바꾼다 → 주문 2 납품 한 번에 둘 다 충족.
            string villages = ReadTable("villages.csv").Replace(V01Now, "after_order:2;after_order:2");
            var db = Load(villages);
            Assert.AreEqual(2, db.GetVillage("V01").AugmentThresholds.Count);

            for (int seed = 1; seed <= 30; seed++)
            {
                var run = Start("V01", db, seed: seed);
                run.Deliver(1);
                CollectionAssert.IsEmpty(run.Opened, "주문 1 뒤에는 열리지 않는다");

                run.Deliver(2);
                Assert.AreEqual(1, run.Opened.Count, "한 번에 하나씩 연다");
                Assert.AreEqual(2, run.Triggers.PendingCount, "두 기준 모두 큐에 있다");
                Assert.AreEqual(0, run.Opened[0].ThresholdIndex, "데이터 순서대로");

                var first = run.Triggers.OpenCurrent(run.Random);
                string firstPick = first[0].AugId;
                Assert.AreEqual(AugmentSelectResult.Selected, run.Triggers.Choose(firstPick));

                Assert.AreEqual(2, run.Opened.Count, "첫 선택 직후 두 번째 선택 화면이 이어서 열린다");
                Assert.AreEqual(1, run.Opened[1].ThresholdIndex);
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
        [TestCase("V01")]
        [TestCase("V02")]
        public void EachVillage_OrdersAlone_GiveOnlyFirstSelection_InEveryCompletionOrder(string village)
        {
            // 12-06: 주문으로는 마을 1 튜토리얼 증강 1회뿐. 나머지는 섬 홈 증강 건물.
            int expected = village == "V01" ? 1 : 0;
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
                Assert.AreEqual(expected, run.Opened.Count, $"{village} [{path}] 주문만으로 열리는 증강");
                Assert.AreEqual(expected, run.Augments.SelectedIds.Count, $"{village} [{path}]");
                Assert.AreEqual(_db.GetVillage(village).AugmentThresholds.Count, run.Triggers.TotalRequests);
                Assert.AreEqual(expected, run.Triggers.ResolvedCount);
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

        [Test]
        public void SpecialRepair_V01_OpensAugment_OnNextEntry_Once()
        {
            int specials = 0;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V01" ? specials : 0;
            var run = Start("V01");
            run.Deliver(1);
            run.ChooseAllPending();
            Assert.AreEqual(1, run.Opened.Count, "튜토리얼 증강만");
            run.Deliver(2);
            run.Triggers.EnterVillage();
            Assert.AreEqual(1, run.Opened.Count, "증강 건물을 안 고쳤으면 다시 들어가도 열리지 않는다");

            specials = 1; // 섬 홈에서 마을 회관 수리 → [머지] 로 보드 입장
            run.Triggers.EnterVillage();
            Assert.AreEqual(2, run.Opened.Count, "증강 건물 수리 뒤 입장하면 증강 선택");
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, run.Opened[1].Threshold.Kind);
            run.ChooseAllPending();
            run.Triggers.EnterVillage();
            Assert.AreEqual(2, run.Opened.Count, "같은 건물로 두 번 열리지 않는다");
            Assert.AreEqual(2, run.Augments.SelectedIds.Count);
        }

        [Test]
        public void SpecialRepair_ReturnToSameBoard_CatchUpOpensOnce()
        {
            // 12-06: 섬 홈 → [머지] 로 같은 마을에 돌아오면 보드를 다시 시작하지 않는다 → CatchUpSpecialRepairs 로 따라잡는다
            int specials = 0;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V01" ? specials : 0;
            var run = Start("V01");
            run.Deliver(1);
            run.ChooseAllPending();
            Assert.IsFalse(run.Triggers.CatchUpSpecialRepairs(), "아직 안 고침");
            specials = 1;
            Assert.IsTrue(run.Triggers.CatchUpSpecialRepairs());
            Assert.AreEqual(2, run.Opened.Count);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, run.Opened[1].Threshold.Kind);
            Assert.IsFalse(run.Triggers.CatchUpSpecialRepairs(), "두 번 열리지 않는다");
            Assert.AreEqual(2, run.Opened.Count);
        }

        [Test]
        public void SpecialRepair_V02_TwoBuildings_OpenOnEntryAfterEach()
        {
            int specials = 0;
            AugmentTriggerService.SpecialRepairCounter = v => v == "V02" ? specials : 0;
            var run = Start("V02");
            run.Deliver(1);
            run.Triggers.EnterVillage();
            CollectionAssert.IsEmpty(run.Opened, "주문으로는 열리지 않는다");

            specials = 1;
            run.Triggers.EnterVillage();
            Assert.AreEqual(1, run.Opened.Count, "재봉소 수리 뒤");
            run.ChooseAllPending();

            specials = 2;
            run.Deliver(2);
            Assert.AreEqual(1, run.Opened.Count, "주문 납품으로는 열리지 않는다 (보드 입장 때만)");
            run.Triggers.EnterVillage();
            Assert.AreEqual(2, run.Opened.Count, "우체국 수리 뒤");
            Assert.AreEqual(2, run.Opened[1].Sequence);
            run.ChooseAllPending();
            Assert.AreEqual(2, run.Augments.SelectedIds.Count, "3택1 후보가 끝까지 있다");
        }

        [Test]
        public void SpecialRepair_TwoAtOnce_OpenInOrder()
        {
            AugmentTriggerService.SpecialRepairCounter = v => 2;
            var run = Start("V02");
            Assert.AreEqual(1, run.Opened.Count, "한 번에 하나씩");
            Assert.AreEqual(2, run.Triggers.PendingCount, "증강 건물 2개가 모두 큐에");
            Assert.AreEqual(2, run.ChooseAllPending().Count);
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
            AugmentTriggerService.SpecialRepairCounter = v => 1;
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
