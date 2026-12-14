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
    /// T-010 → 12-04 T-105: 복구율·복구 단계는 없다. 주문은 끝나지 않고, 마을 완료는 섬 홈 해금 건물(RestoreService.CompleteVillage) 이 정한다.
    /// 복구 장면 연출(RestorePresentation·RestoreSceneView)의 길이·스킵은 그대로 확인한다.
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

        private GameDatabase Load(string villages)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villages, ReadTable("orders.csv"), ReadTable("start_board.csv"));
            db.Recipes = RecipeTable.FromCsv(db, ReadTable("recipes.csv")); // 12-14 마을 8~10 특제품 (이종머지) 레시피
            return db;
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        /// <summary>마을 1개 진행 묶음 (보드·에너지·골드·주문·복구).</summary>
        private sealed class Run
        {
            public BoardModel Board;
            public OrderService Orders;
            public RestoreService Restore;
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
        }

        private Run Start(string village)
        {
            var board = new BoardModel(_config.BoardSize);
            double now = 1_800_000_000d;
            var energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            var orders = new OrderService(_db, village, board, energy, new GoldWallet());
            orders.StartVillage();
            var run = new Run { Board = board, Orders = orders, Restore = new RestoreService(_db, orders), Db = _db, Village = village };
            run.Restore.VillageCompleted += run.Completed.Add;
            return run;
        }

        // ───────── 12-04 T-105: 복구율 없음 · 마을 완료 = 섬 홈 해금 건물 ─────────

        [Test]
        public void Data_HasNoRestorePctOrStages()
        {
            Assert.IsFalse(ReadTable("orders.csv").Split('\n')[0].Contains("restore_pct"), "orders.csv 복구 기여 열 삭제");
            Assert.IsFalse(ReadTable("villages.csv").Split('\n')[0].Contains("restore_stages"), "villages.csv 복구 단계 열 삭제");
            CollectionAssert.IsEmpty(DataValidator.Validate(_db).Where(i => i.Severity == IssueSeverity.Error), "데이터 오류 없음");
        }

        [TestCase("V01")]
        [TestCase("V02")]
        public void Orders_NeverComplete_TheVillage(string village)
        {
            var run = Start(village);
            for (int n = 0; n < 20; n++)
            {
                var open = run.Orders.Progress.OpenOrderNos;
                Assert.IsNotEmpty(open, $"{village} 납품 {n}번 뒤에도 주문이 열려 있다 (주문은 계속 나온다)");
                run.Deliver(run.Orders.Progress.PreferredOpenOrder.OrderNo);
            }
            Assert.IsTrue(run.Orders.Progress.AllCompleted, "모든 주문을 한 번 이상 납품했다");
            Assert.IsEmpty(run.Completed, "주문으로는 마을이 끝나지 않는다");
            Assert.IsFalse(run.Restore.IsVillageCompleted);
        }

        [Test]
        public void CompleteVillage_RaisesOnce_WithStageReward()
        {
            var run = Start("V01");
            Assert.IsTrue(run.Restore.CompleteVillage(), "해금 건물을 고쳤다");
            Assert.IsFalse(run.Restore.CompleteVillage(), "두 번째는 무시");
            Assert.AreEqual(1, run.Completed.Count);
            Assert.AreEqual("V01", run.Completed[0].VillageId);
            Assert.AreEqual(_db.GetVillage("V01").StageGold, run.Completed[0].StageGold);
            Assert.AreEqual(_db.GetVillage("V01").StageEnergy, run.Completed[0].StageEnergy);
            Assert.AreEqual(0, run.Restore.CurrentStage, "복구 장면은 단계가 없다");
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

            view.Presentation.Enqueue(Middle);
            Assert.IsTrue(view.Presentation.IsPlaying, "중간 전환 연출 시작");
            Assert.IsFalse(view.Presentation.Current.IsFinal);
            Assert.IsFalse(overlayGo.activeSelf, "40% 전환에는 스킵 영역 없음");
            Assert.IsFalse(view.OnSkipTapped());

            view.Presentation.Tick(2f);
            view.Render();
            view.Presentation.Enqueue(Final);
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
            // 마을 1·2 는 보드 배경에 집이 들어 있어 원판 섬을 그리지 않는다 (A27) → 복사본에서만 켜고 색을 본다
            art = Object.Instantiate(art);
            _destroy.Add(art);
            art.villages.Find(v => v.villageId == "V02").hideOnBoard = false;
            var run = Start("V02");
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

        [TestCase("V01")]
        [TestCase("V02")]
        public void View_DoesNotDrawDiorama_A27(string village)
        {
            var art = UnityEditor.AssetDatabase.LoadAssetAtPath<RestoreArtSet>("Assets/CatMergeTown/Data/RestoreArtSet.asset");
            var go = new GameObject("RestoreArea", typeof(RectTransform));
            _destroy.Add(go);
            var view = go.AddComponent<RestoreSceneView>();
            view.ArtSet = art;
            view.Bind(Start(village).Restore, _config);
            Assert.IsNotNull(art.GetStageLayer(village, 0), "그림 자체는 남아 있다");
            Assert.IsFalse(go.transform.Find(RestoreSceneView.LayerFromName).GetComponent<Image>().enabled, "보드 배경 위에 원판 섬을 겹쳐 그리지 않는다");
        }
    }
}
