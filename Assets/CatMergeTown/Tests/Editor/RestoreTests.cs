using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-010 완료 기준: 복구율(M6)·복구 단계 전환(0%·40%·100%)·마을 완료 이벤트·연출 길이와 스킵.
    /// 실제 villages.csv·orders.csv (레벨 §2·§4) 를 읽어 확인한다.
    /// </summary>
    public class RestoreTests
    {
        private static readonly string[] Villages = { "V01", "V02" };

        private GameConfig _config;
        private GameDatabase _db;
        private readonly List<Object> _destroy = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = Load(ReadTable("villages.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _destroy) if (o != null) Object.DestroyImmediate(o);
            _destroy.Clear();
            Object.DestroyImmediate(_config);
        }

        private GameDatabase Load(string villages) =>
            GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villages, ReadTable("orders.csv"), ReadTable("augments.csv"));

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        /// <summary>마을 1개 진행 묶음 (보드·에너지·골드·주문·복구).</summary>
        private sealed class Run
        {
            public BoardModel Board;
            public OrderService Orders;
            public RestoreService Restore;
            public readonly List<RestoreStageChange> Changes = new List<RestoreStageChange>();
            public readonly List<VillageCompletedEvent> Completed = new List<VillageCompletedEvent>();
            public GameDatabase Db;
            public string Village;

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

            public int CompletedContributionSum =>
                Orders.Progress.CompletedOrderNos.Sum(no => Db.GetOrder(Village, no).RestorePct);
        }

        private Run Start(string village)
        {
            var board = new BoardModel(_config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            var orders = new OrderService(_db, village, board, energy, new GoldWallet());
            orders.StartVillage();
            var run = new Run { Board = board, Orders = orders, Restore = new RestoreService(_db, orders), Db = _db, Village = village };
            run.Restore.StageChanged += run.Changes.Add;
            run.Restore.VillageCompleted += run.Completed.Add;
            return run;
        }

        /// <summary>동시 주문 규칙으로 가능한 모든 완료 순서.</summary>
        private List<int[]> AllCompletionOrders(string village)
        {
            var result = new List<int[]>();
            void Explore(List<int> prefix)
            {
                var run = Start(village);
                foreach (int no in prefix) run.Deliver(no);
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
        public void Villages_HaveRestoreStages_0_40_100()
        {
            foreach (var v in Villages)
                CollectionAssert.AreEqual(new[] { 0, 40, 100 }, _db.GetVillage(v).RestoreStages, $"{v} restore_stages (레벨 §4)");
            Assert.IsFalse(DataValidator.Validate(_db).Any(i => i.Column == "restore_stages"));
        }

        [TestCase("0;40;100", "0;100;40")]
        [TestCase("0;40;100", "10;40;100")]
        [TestCase("0;40;100", "0;40;90")]
        [TestCase("0;40;100", "")]
        [TestCase("0;40;100", "0;abc;100")]
        public void Validator_ReportsBadRestoreStages(string from, string to)
        {
            var villages = ReadTable("villages.csv").Replace("10," + from, "10," + to);
            var issues = DataValidator.Validate(Load(villages));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.VillagesTable && i.Column == "restore_stages"),
                string.Join("\n", issues));
        }

        [Test]
        public void StageFor_PicksLastThresholdAtOrBelowPct()
        {
            var th = new[] { 0, 40, 100 };
            Assert.AreEqual(0, RestoreService.StageFor(th, 0));
            Assert.AreEqual(0, RestoreService.StageFor(th, 39));
            Assert.AreEqual(1, RestoreService.StageFor(th, 40));
            Assert.AreEqual(1, RestoreService.StageFor(th, 99));
            Assert.AreEqual(2, RestoreService.StageFor(th, 100));
        }

        // ───────── 완료 기준 1: 복구율 = 완료 필수 주문 기여도 합 ─────────

        [Test]
        public void RestorePct_AlwaysEqualsCompletedContributionSum_InEveryOrder()
        {
            foreach (var v in Villages)
            foreach (var seq in AllCompletionOrders(v))
            {
                var run = Start(v);
                Assert.AreEqual(0, run.Restore.RestorePct);
                foreach (int no in seq)
                {
                    run.Deliver(no);
                    Assert.AreEqual(run.CompletedContributionSum, run.Restore.RestorePct,
                        $"{v} 순서 {string.Join(",", seq)} / 주문 {no} 뒤");
                }
            }
        }

        // ───────── 완료 기준 2: 40% 를 넘는 순간 중간 단계 ─────────

        [Test]
        public void Stage_BecomesMiddle_TheMomentRestoreReaches40_InEveryOrder()
        {
            foreach (var v in Villages)
            {
                var sequences = AllCompletionOrders(v);
                Assert.Greater(sequences.Count, 1, $"{v} 완료 순서가 여러 개여야 한다");
                foreach (var seq in sequences)
                {
                    var run = Start(v);
                    Assert.AreEqual(0, run.Restore.CurrentStage, "시작 = 복구 전");
                    bool middleSeen = false;
                    foreach (int no in seq)
                    {
                        int before = run.Restore.RestorePct;
                        int changes = run.Changes.Count;
                        run.Deliver(no);
                        int after = run.Restore.RestorePct;
                        string at = $"{v} 순서 {string.Join(",", seq)} / 주문 {no} ({before}%→{after}%)";

                        int expected = after >= 100 ? 2 : after >= 40 ? 1 : 0;
                        Assert.AreEqual(expected, run.Restore.CurrentStage, at);

                        if (before < 40 && after >= 40 && after < 100)
                        {
                            Assert.AreEqual(changes + 1, run.Changes.Count, "40% 도달 순간 단계 변경 1회 " + at);
                            var c = run.Changes.Last();
                            Assert.AreEqual(0, c.FromStage);
                            Assert.AreEqual(1, c.ToStage);
                            Assert.IsFalse(c.IsFinal);
                            middleSeen = true;
                        }
                        else if (after < 100)
                            Assert.AreEqual(changes, run.Changes.Count, "단계가 그대로면 이벤트 없음 " + at);
                    }
                    Assert.IsTrue(middleSeen, $"{v} 순서 {string.Join(",", seq)}: 중간 단계 전환");
                }
            }
        }

        // ───────── 완료 기준 3: 100% → 복구 후 단계 + 마을 완료 1회 ─────────

        [Test]
        public void AllOrders_Reach100_FinalStage_AndVillageCompletedOnce()
        {
            foreach (var v in Villages)
            foreach (var seq in AllCompletionOrders(v))
            {
                var run = Start(v);
                for (int i = 0; i < seq.Length; i++)
                {
                    run.Deliver(seq[i]);
                    if (i < seq.Length - 1) Assert.AreEqual(0, run.Completed.Count, "마지막 주문 전에는 완료 이벤트 없음");
                }

                Assert.AreEqual(100, run.Restore.RestorePct);
                Assert.AreEqual(2, run.Restore.CurrentStage, "복구 후 단계");
                Assert.IsTrue(run.Changes.Last().IsFinal);
                Assert.AreEqual(1, run.Changes.Last().FromStage);
                Assert.AreEqual(1, run.Completed.Count, $"{v} 마을 완료 이벤트 1회");
                Assert.AreEqual(v, run.Completed[0].VillageId);
                Assert.AreEqual(_db.GetVillage(v).StageGold, run.Completed[0].StageGold);
                Assert.AreEqual(_db.GetVillage(v).StageEnergy, run.Completed[0].StageEnergy);

                // 다시 납품을 시도해도 (열린 주문 없음) 이벤트가 또 나지 않는다
                Assert.AreEqual(DeliverResult.NotOpen, run.Orders.TryDeliver(seq.Last()));
                run.Restore.SyncSilently();
                Assert.AreEqual(1, run.Completed.Count);
            }
        }

        [Test]
        public void RestoredCompletedVillage_DoesNotRaiseCompletionAgain()
        {
            var run = Start("V01");
            run.Orders.Progress.Restore(new[] { 1, 2, 3, 4, 5, 6 }, new int[0]);
            var restored = new RestoreService(_db, run.Orders);
            int raised = 0;
            restored.VillageCompleted += _ => raised++;
            Assert.AreEqual(2, restored.CurrentStage);
            Assert.IsTrue(restored.CompletionRaised);
            Assert.AreEqual(0, raised);
        }

        [Test]
        public void RestoredMidVillage_StartsAtMatchingStage_WithoutEvent()
        {
            var run = Start("V01");
            run.Orders.Progress.Restore(new[] { 1, 2, 3 }, new[] { 4, 5 });
            var restored = new RestoreService(_db, run.Orders);
            Assert.AreEqual(40, restored.RestorePct);
            Assert.AreEqual(1, restored.CurrentStage);
            Assert.IsFalse(restored.CompletionRaised);
        }

        // ───────── 완료 기준 4: 연출 길이·스킵 ─────────

        private static RestoreStageChange Middle => new RestoreStageChange("V01", 0, 1, 40, false);
        private static RestoreStageChange Final => new RestoreStageChange("V01", 1, 2, 100, true);

        [Test]
        public void MiddleTransition_Lasts2s_AndCannotBeSkipped()
        {
            var p = new RestorePresentation(_config, 0);
            var finished = new List<RestoreTransition>();
            p.Finished += finished.Add;

            p.Enqueue(Middle);
            Assert.IsTrue(p.IsPlaying);
            Assert.AreEqual(2f, p.Current.Duration, 1e-4f, "콘텐츠 §2-5: 2초");
            Assert.IsFalse(p.CanSkip, "40% 전환은 스킵 버튼 없음");
            Assert.IsFalse(p.TrySkip());
            Assert.IsTrue(p.IsPlaying, "탭해도 계속 재생");

            p.Tick(1.9f);
            Assert.IsTrue(p.IsPlaying);
            Assert.AreEqual(0, p.DisplayedStage);
            p.Tick(0.2f);
            Assert.IsFalse(p.IsPlaying);
            Assert.AreEqual(1, p.DisplayedStage, "중간 단계 레이어");
            Assert.AreEqual(1, finished.Count);
            Assert.IsFalse(finished[0].Skipped);
        }

        [Test]
        public void CompleteTransition_Lasts4s_AndTapSkips()
        {
            var p = new RestorePresentation(_config, 1);
            var finished = new List<RestoreTransition>();
            p.Finished += finished.Add;

            p.Enqueue(Final);
            Assert.AreEqual(4f, p.Current.Duration, 1e-4f, "콘텐츠 §2-5: 4초");
            Assert.IsTrue(p.CanSkip);
            p.Tick(1f);
            Assert.IsTrue(p.TrySkip(), "탭 스킵");
            Assert.IsFalse(p.IsPlaying);
            Assert.AreEqual(2, p.DisplayedStage, "복구 후 레이어");
            Assert.AreEqual(1, finished.Count);
            Assert.IsTrue(finished[0].Skipped);
            Assert.IsFalse(p.TrySkip(), "끝난 뒤 탭은 무시");
        }

        [Test]
        public void CompleteTransition_WithoutSkip_EndsAfter4s()
        {
            var p = new RestorePresentation(_config, 1);
            p.Enqueue(Final);
            p.Tick(3.9f);
            Assert.IsTrue(p.IsPlaying);
            p.Tick(0.2f);
            Assert.IsFalse(p.IsPlaying);
            Assert.AreEqual(2, p.DisplayedStage);
        }

        [Test]
        public void Transitions_Queue_InOrder()
        {
            var p = new RestorePresentation(_config, 0);
            p.Enqueue(Middle);
            p.Enqueue(Final);
            Assert.IsFalse(p.TrySkip(), "앞의 중간 전환은 스킵 불가");
            p.Tick(2f);
            Assert.IsTrue(p.IsPlaying);
            Assert.IsTrue(p.Current.IsFinal);
            Assert.IsTrue(p.TrySkip());
            Assert.AreEqual(2, p.DisplayedStage);
        }

        [Test]
        public void Durations_AndSkip_ReadFromConfig()
        {
            _config.restoreStageTransitionSec = 3f;
            _config.restoreCompleteSec = 6f;
            var p = new RestorePresentation(_config, 0);
            p.Enqueue(Middle);
            Assert.AreEqual(3f, p.Current.Duration, 1e-4f);
            p.Tick(3f);
            p.Enqueue(Final);
            Assert.AreEqual(6f, p.Current.Duration, 1e-4f);
        }

        // ───────── 화면: 스킵 탭 영역 ─────────

        [Test]
        public void View_SkipOverlay_OnlyDuringCompleteTransition()
        {
            var run = Start("V01");
            var go = new GameObject("RestoreArea", typeof(RectTransform));
            _destroy.Add(go);
            var view = go.AddComponent<RestoreSceneView>();
            var overlayGo = new GameObject("Overlay", typeof(RectTransform), typeof(Image), typeof(Button));
            _destroy.Add(overlayGo);
            view.SkipOverlay = overlayGo.GetComponent<Button>();
            view.Bind(run.Restore, _config);

            foreach (int no in new[] { 1, 2, 3 }) run.Deliver(no); // 40%
            Assert.IsTrue(view.Presentation.IsPlaying, "40% 전환 연출 시작");
            Assert.IsFalse(view.Presentation.Current.IsFinal);
            Assert.IsFalse(overlayGo.activeSelf, "40% 전환에는 스킵 영역 없음");
            Assert.IsFalse(view.OnSkipTapped());

            view.Presentation.Tick(2f);
            view.Render();
            foreach (int no in new[] { 4, 5, 6 }) run.Deliver(no); // 100%
            Assert.IsTrue(view.Presentation.Current.IsFinal);
            Assert.IsTrue(overlayGo.activeSelf, "복구 완료 연출 중 스킵 영역");
            Assert.IsTrue(view.OnSkipTapped());
            Assert.IsFalse(overlayGo.activeSelf);
            Assert.AreEqual(2, view.Presentation.DisplayedStage);
        }

        [Test]
        public void View_StageLayer_IsDrawnWithWhiteTint_NotBlack()
        {
            // T-091: 처음 만들 때 ApplyIcon(null) 이 넣은 Color.clear 의 검정이 남아 복구 그림이 검은 덩어리로 보이던 버그
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<RestoreArtSet>("Assets/CatMergeTown/Data/RestoreArtSet.asset");
            Assert.IsNotNull(art, "RestoreArtSet.asset");
            var run = Start("V01");
            var go = new GameObject("RestoreArea", typeof(RectTransform));
            _destroy.Add(go);
            var view = go.AddComponent<RestoreSceneView>();
            view.ArtSet = art;
            view.Bind(run.Restore, _config);
            var layer = go.transform.Find(RestoreSceneView.LayerFromName).GetComponent<Image>();
            Assert.IsNotNull(layer.sprite, "0단계 그림이 들어가야 한다");
            Assert.IsTrue(layer.enabled);
            Assert.AreEqual(Color.white, layer.color, "흰색(원래 색) 으로 그려야 한다");
        }
    }
}
