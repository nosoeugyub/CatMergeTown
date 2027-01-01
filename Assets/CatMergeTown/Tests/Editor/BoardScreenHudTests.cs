using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Orders;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-020 완료 기준: 머지 보드 화면 HUD(에너지·골드·복구율), 주문 패널(최대 2개·"보드에 있음" 체크),
    /// 생산기 상태(남은 생산량·쿨타임 시계), 1080×1920·1080×2400 에서 7×7 보드와 HUD 가 겹치지 않음.
    /// 실제 데이터 테이블(마을 1)과 실제 배치 에셋(없으면 기본값)을 쓴다.
    /// </summary>
    public class BoardScreenHudTests
    {
        private static readonly ItemRef Wheat = new ItemRef("A", 1);
        private static readonly ItemRef Flour = new ItemRef("A", 2);
        private const string WheatBasket = "wheat_basket";

        private GameConfig _config;
        private GameDatabase _db;
        private BoardModel _board;
        private EnergyService _energy;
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
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _board = TestBoards.Ready(_db);
            _energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore()); // 첫 마을 20
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private T NewUi<T>(string name, Transform parent = null) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _cleanup.Add(go);
            var existing = go.GetComponent<T>(); // RectTransform 은 이미 있다
            return existing != null ? existing : go.AddComponent<T>();
        }

        private void Put(ItemRef item)
        {
            Assert.IsTrue(_board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
            Assert.IsTrue(_board.TryPlace(BoardPiece.CreateItem(item), cell));
        }

        private static BoardScreenLayoutConfig LayoutConfig(List<Object> cleanup)
        {
            var asset = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(CatMergeTownBoardScreenSetup.LayoutConfigPath);
            if (asset != null) return asset;
            var c = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            cleanup.Add(c);
            return c;
        }

        /// <summary>메인 씬 셋업이 만든 보드 화면 (BoardView + 생산기 + HUD + 주문 패널 + 연결) 을 EditMode 로 흉내 낸다.</summary>
        private BoardScreenController NewScreen(out BoardView view, out TopHudView hud, out OrderPanelView panel)
        {
            var root = NewUi<RectTransform>("SafeAreaRoot");
            view = NewUi<BoardView>("MergeBoard", root);
            var generators = view.gameObject.AddComponent<BoardGeneratorController>();
            generators.Energy = _energy; // 기기 저장 대신 메모리 에너지
            view.Bind(_db, _board);

            hud = NewUi<TopHudView>("TopHud", root);
            panel = NewUi<OrderPanelView>("OrderPanel", root);
            var controller = root.gameObject.AddComponent<BoardScreenController>();
            controller.Board = view;
            controller.Hud = hud;
            controller.OrderPanel = panel;
            controller.Connect(); // EditMode 에서는 OnEnable 이 돌지 않는다
            return controller;
        }

        // ───────── 상단 HUD ─────────

        [Test]
        public void OrderCards_KeepTheirSlot_NewOrderTakesDeliveredSlot()
        {
            // 12-06: 납품한 카드 자리에 새 주문이 들어가고 나머지 카드는 움직이지 않는다
            List<OrderCardView> Cards(params int[] nos) => nos.Select(n => new OrderCardView { OrderNo = n }).ToList();
            var slots = new int[3];
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, OrderPanelModel.KeepSlots(Cards(1, 2, 3), slots).Select(c => c.OrderNo));
            // 가운데(2) 납품 → 4 열림 (번호 순이면 1,3,4 로 밀리지만 자리 고정이면 1,4,3)
            CollectionAssert.AreEqual(new[] { 1, 4, 3 }, OrderPanelModel.KeepSlots(Cards(1, 3, 4), slots).Select(c => c.OrderNo));
            // 첫 칸(1) 납품 → 다시 열린 이야기 주문 2 (번호가 더 작아도 빈자리로)
            CollectionAssert.AreEqual(new[] { 2, 4, 3 }, OrderPanelModel.KeepSlots(Cards(2, 3, 4), slots).Select(c => c.OrderNo));
            CollectionAssert.AreEqual(new[] { 2, 4, 3 }, slots);
        }

        [Test]
        public void OrderQueue_DeliveredLeaves_OthersMoveUp_NewCustomerJoinsAtEnd()
        {
            // 12-14 성엽님 손님 줄 (가십하버식): 빠진 자리는 뒤 손님들이 당겨 채우고, 새 손님은 맨 끝
            List<OrderCardView> Cards(params int[] nos) => nos.Select(n => new OrderCardView { OrderNo = n }).ToList();
            var slots = new int[5];
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4 }, OrderPanelModel.QueueSlots(Cards(1, 2, 3, 4), slots).Select(c => c.OrderNo));
            // 2 납품 → 5 열림: 1,3,4 가 앞으로, 5 는 끝
            CollectionAssert.AreEqual(new[] { 1, 3, 4, 5 }, OrderPanelModel.QueueSlots(Cards(1, 3, 4, 5), slots).Select(c => c.OrderNo));
            // 번호가 작은 주문이 다시 열려도 줄 끝에 선다
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 2 }, OrderPanelModel.QueueSlots(Cards(2, 3, 4, 5), slots).Select(c => c.OrderNo));
            CollectionAssert.AreEqual(new[] { 3, 4, 5, 2, 0 }, slots);
        }

        [Test]
        public void EnergyTimer_HiddenAtOrAboveMax_ShownBelowMax()
        {
            Assert.GreaterOrEqual(_energy.Current, _energy.Max, "첫 마을 시작 에너지는 상한 이상");
            Assert.AreEqual("", HudFormat.EnergyTimer(_energy), "상한 이상이면 남은 시간 표시 정지");

            while (_energy.Current >= _energy.Max) Assert.IsTrue(_energy.TrySpend());
            Assert.AreEqual(HudFormat.Time(_config.energyRegenSec), HudFormat.EnergyTimer(_energy));

            _now += 30;
            Assert.AreEqual(HudFormat.Time(_config.energyRegenSec - 30), HudFormat.EnergyTimer(_energy), "시간이 흐르면 바로 줄어든다");
        }

        [Test]
        public void Hud_Gold_UpdatesImmediately_NoRestoreBar()
        {
            var controller = NewScreen(out _, out var hud, out _);
            Assert.AreEqual("0", hud.GoldText.text);
            Assert.IsNull(hud.transform.Find("RestoreBar/Track"), "12-04: 복구율 바 없음");

            controller.Gold.Add(7);
            Assert.AreEqual("7", hud.GoldText.text, "골드 변경 즉시 갱신");

            Put(Flour); // 주문 1: 밀가루 ×1
            Assert.AreEqual(DeliverResult.Delivered, controller.Orders.TryDeliver(1));
            var order1 = _db.GetOrder("V01", 1);
            Assert.AreEqual((7 + order1.Gold).ToString(), hud.GoldText.text, "주문 보상 골드 즉시 반영");
        }

        // ───────── 주문 패널 ─────────

        [Test]
        public void OrderPanel_ShowsOpenOrders_AtMostMax_WithOnBoardCheck()
        {
            var controller = NewScreen(out _, out _, out var panel);
            Assert.AreEqual(1, panel.Cards.Count, "12-10 가십하버식: 마을 1 시작은 손님 칸 1개 (납품하면 2·3개로)");
            Assert.AreEqual(1, panel.Cards.Count(c => c.Root.activeSelf), "마을 1 시작은 주문 1만");
            Assert.AreEqual(0, panel.SlotAddedCount, "처음 그릴 때는 '손님 한 명 더' 알림 없음");

            var card = panel.Cards[0];
            Assert.IsFalse(card.DeliverButton.interactable);

            Put(Flour); // 보드 변경 → 즉시 갱신
            Assert.IsNull(card.Slots[0].Root.transform.Find("Check"), "12-05: 재료 그림 위 초록 체크 없음");
            Assert.IsTrue(card.DeliverButton.interactable, "납품 버튼 켜짐");

            Assert.AreEqual(DeliverResult.Delivered, panel.Deliver(0));
            var shown = panel.Shown.Select(c => c.OrderNo).ToArray();
            CollectionAssert.AreEqual(controller.Orders.OpenOrders.Select(o => o.OrderNo).ToArray(), shown);
            Assert.AreEqual(controller.Orders.Progress.OpenOrdersMax, panel.Cards.Count(c => c.Root.activeSelf), "주문 1 완료 후 동시 최대 (12-10 가십하버식: 첫 납품 뒤 2명, 더 내면 3명)");
            Assert.AreEqual(1, panel.SlotAddedCount, "12-10 4-7b: 칸이 1→2 로 늘면 알림 1번");
            Assert.AreEqual(2, panel.LastSlotAddedMax);

            // 모든 경로에서 최대 2개를 넘지 않는다
            for (int n = 0; n < 12; n++) // 주문은 계속 나온다 (12-04) → 두 바퀴
            {
                Assert.LessOrEqual(panel.Cards.Count(c => c.Root.activeSelf), _config.openOrdersMax);
                var next = controller.Orders.OpenOrders.First();
                foreach (var r in next.Req)
                    for (int i = 0; i < r.Count; i++) Put(r.Item);
                Assert.AreEqual(DeliverResult.Delivered, controller.Orders.TryDeliver(next.OrderNo));
                if (_board.Pieces().Count(p => p.Value.IsItem) > 40) // 보드가 차지 않게 정리
                    foreach (var cell in _board.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList()) _board.Remove(cell);
            }
            int max = controller.Orders.Progress.OpenOrdersMax; // 12-14 손님 줄: 납품할수록 칸이 는다 (최대 10)
            Assert.Greater(max, 3, "13번 납품하면 손님이 3명을 넘는다");
            int active = panel.Cards.Count(c => c.Root.activeSelf);
            Assert.AreEqual(controller.Orders.OpenOrders.Count, active, "다 끝내도 다시 주문이 나온다 (열린 주문마다 카드 하나)");
            Assert.LessOrEqual(active, max);
            Assert.AreEqual(max - 1, panel.SlotAddedCount, "칸이 늘 때마다 한 번씩만 알린다 (1→2, 2→3, …)");
            Assert.AreEqual(max, panel.LastSlotAddedMax);
            Assert.IsTrue(panel.Scroll != null && panel.Scroll.enabled && panel.Scroll.horizontal, "3명이 넘으면 손님 줄을 가로로 민다");
            StringAssert.Contains("손님", OrderPanelView.SlotAddedNotice);
        }

        [Test]
        public void OrderPanelModel_CheckRequiresFullCount_AndMergesDuplicateReqs()
        {
            var energy = _energy;
            var gold = new CatMergeTown.Economy.GoldWallet();
            var orders = new OrderService(_db, "V01", _board, energy, gold);
            orders.StartVillage();
            // 주문 4 (판자 ×2 + 반죽 ×1) 를 열 때까지 앞 주문을 끝낸다
            while (orders.OpenOrders.All(o => o.OrderNo != 4))
            {
                var next = orders.OpenOrders.First();
                foreach (var r in next.Req)
                    for (int i = 0; i < r.Count; i++) Put(r.Item);
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(next.OrderNo));
            }
            var plank = new ItemRef("B", 2);
            Put(plank);
            var card = OrderPanelModel.Build(orders).First(c => c.OrderNo == 4);
            var req = card.Reqs.First(r => r.Item.Equals(plank));
            Assert.AreEqual(2, req.Required);
            Assert.AreEqual(1, req.OnBoard);
            Assert.IsFalse(req.HasOnBoard, "요구 수량보다 적으면 체크 없음");
            Assert.AreEqual("1/2", HudFormat.ReqCount(req.OnBoard, req.Required));

            Put(plank);
            req = OrderPanelModel.Build(orders).First(c => c.OrderNo == 4).Reqs.First(r => r.Item.Equals(plank));
            Assert.IsTrue(req.HasOnBoard);
        }

        // ───────── 생산기 표시 ─────────

        [Test]
        public void GeneratorBadge_ShowsRemaining_ThenClockAndTimeDuringCooldown()
        {
            var gen = new GeneratorService(_db, _board, _energy, () => _now, "V01", new MemoryGeneratorStateStore());
            var view = NewUi<BoardView>("MergeBoard");
            view.gameObject.AddComponent<BoardGeneratorController>();
            var overlay = view.gameObject.AddComponent<GeneratorStatusOverlay>();
            view.Bind(_db, _board);
            overlay.Service = gen;
            overlay.Refresh();

            var genPiece = _board.Pieces().First(p => p.Value.IsGenerator && p.Value.GenId == WheatBasket).Value;
            Assert.IsTrue(overlay.Badges.TryGetValue(genPiece.Id, out var badge), "생산기 조각에 상태 띠");
            var chip = (RectTransform)badge.LevelChip.transform;
            Assert.GreaterOrEqual(chip.anchorMin.x, .69f);
            Assert.GreaterOrEqual(chip.anchorMin.y, .69f);
            Assert.AreEqual(Vector2.one, chip.anchorMax);
            Assert.IsFalse(badge.UpgradeDot.raycastTarget);
            Assert.IsFalse(badge.LevelLabel.raycastTarget);
            int capacity = gen.GetCapacity(WheatBasket);
            Assert.AreEqual($"{capacity}/{capacity}", badge.Label.text, "남은 생산량/최대 (12-05)");
            Assert.IsFalse(badge.Clock.gameObject.activeSelf);
            Assert.AreEqual(_board.Pieces().Count(p => p.Value.IsGenerator), overlay.Badges.Count, "아이템 조각에는 붙지 않는다 (12-05: 잠긴 공구 상자도 생산기)");

            Assert.AreEqual(ProduceResult.Produced, gen.Tap(WheatBasket));
            overlay.Refresh();
            Assert.AreEqual($"{capacity - 1}/{capacity}", badge.Label.text, "생산하면 바로 줄어든다");

            while (!gen.IsCoolingDown(WheatBasket)) Assert.AreEqual(ProduceResult.Produced, gen.Tap(WheatBasket));
            overlay.Refresh();
            int cooldown = _db.GetCooldownSec(_db.GetGenerator(WheatBasket));
            Assert.IsTrue(badge.Clock.gameObject.activeSelf, "쿨타임 중 시계");
            Assert.AreEqual(HudFormat.Time(cooldown), badge.Label.text, "쿨타임 남은 시간");

            _now += 61;
            overlay.Refresh();
            Assert.AreEqual(HudFormat.Time(cooldown - 61), badge.Label.text);

            _now += cooldown;
            overlay.Refresh();
            Assert.IsFalse(badge.Clock.gameObject.activeSelf, "쿨타임이 끝나면 시계 사라짐");
            Assert.AreEqual($"{capacity}/{capacity}", badge.Label.text);
        }

        // ───────── 화면 배치 ─────────

        private static IEnumerable<Vector2> Screens => new[] { new Vector2(1080f, 1920f), new Vector2(1080f, 2400f) };

        [Test]
        public void Layout_BoardAndHud_DoNotOverlap_At1080x1920And1080x2400()
        {
            var cleanup = new List<Object>();
            try
            {
                var layout = LayoutConfig(cleanup);
                Assert.IsTrue(layout.IsValid, "배치 경계가 아래 → 위 순서");
                var screenCfg = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.Root + "/Data/ScreenLayoutConfig.asset");
                var reference = screenCfg != null ? screenCfg.referenceResolution : new Vector2(1080f, 1920f);
                float match = screenCfg != null ? screenCfg.matchWidthOrHeight : 0f;

                foreach (var screen in Screens)
                foreach (float safeRatio in new[] { 1f, 0.94f }) // 전체 화면 / 노치·홈 바로 안전 영역이 줄어든 경우
                {
                    var canvas = BoardScreenLayout.CanvasSize(screen, reference, match);
                    var safe = new Vector2(canvas.x, canvas.y * safeRatio);
                    string at = $"{screen.x}×{screen.y} (안전 영역 {safeRatio:P0})";

                    var rects = BoardScreenLayout.GetRects(layout, safe);
                    var regions = BoardScreenLayout.AllRegions;
                    for (int i = 0; i < regions.Length; i++)
                    for (int j = i + 1; j < regions.Length; j++)
                        Assert.IsFalse(BoardScreenLayout.Overlaps(rects[regions[i]], rects[regions[j]]),
                            $"{at}: {regions[i]} 와 {regions[j]} 가 겹친다");

                    var grid = BoardScreenLayout.GetBoardGridRect(layout, safe, _config.boardWidth, _config.boardHeight);
                    Assert.AreEqual(7, _config.boardWidth);
                    Assert.AreEqual(7, _config.boardHeight);
                    Assert.Greater(grid.width, 0f);
                    Assert.IsTrue(BoardScreenLayout.Contains(rects[BoardScreenRegion.Board], grid), $"{at}: 7×7 그리드가 보드 영역 안");

                    var hudItems = new[]
                    {
                        BoardScreenLayout.GetHudItemRect(layout, layout.hudEnergyX, safe),
                        BoardScreenLayout.GetHudItemRect(layout, layout.hudGoldX, safe),
                        BoardScreenLayout.GetHudItemRect(layout, layout.hudRestoreX, safe),
                    };
                    for (int i = 0; i < hudItems.Length; i++)
                    {
                        Assert.IsTrue(BoardScreenLayout.Contains(rects[BoardScreenRegion.Hud], hudItems[i]), $"{at}: HUD 항목 {i} 가 HUD 띠 안");
                        Assert.IsFalse(BoardScreenLayout.Overlaps(hudItems[i], grid), $"{at}: HUD 항목 {i} 와 보드가 겹친다");
                        for (int j = i + 1; j < hudItems.Length; j++)
                            Assert.IsFalse(BoardScreenLayout.Overlaps(hudItems[i], hudItems[j]), $"{at}: HUD 항목 {i}·{j} 겹침");
                    }
                }
            }
            finally
            {
                foreach (var o in cleanup) Object.DestroyImmediate(o);
            }
        }

        [Test]
        public void LayoutApplier_SetsRectTransforms_WithoutOverlap()
        {
            var layout = LayoutConfig(_cleanup);
            foreach (var screen in Screens)
            {
                var root = NewUi<RectTransform>("SafeAreaRoot");
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.sizeDelta = BoardScreenLayout.CanvasSize(screen, new Vector2(1080f, 1920f), 0f);

                RectTransform Child(string n) => NewUi<RectTransform>(n, root);
                var board = Child("Board");
                var energy = Child("EnergyBar");
                var gold = Child("HudGold");
                var restoreBar = Child("HudRestore");
                var applier = root.gameObject.AddComponent<BoardScreenLayoutApplier>();
                applier.Config = layout;
                applier.SetRegions(board, Child("Inventory"), Child("Orders"), Child("Restore"), Child("Hud"));
                applier.SetHudItems(energy, gold, restoreBar);
                Assert.IsTrue(applier.Apply());

                Rect Local(RectTransform rt)
                {
                    var c = new Vector3[4];
                    rt.GetWorldCorners(c);
                    return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
                }

                var boardRect = Local(board);
                var grid = new BoardGridLayout(boardRect.size, _config.boardWidth, _config.boardHeight).GridSize;
                var gridRect = new Rect(boardRect.center - grid * 0.5f, grid);
                foreach (var item in new[] { energy, gold, restoreBar })
                    Assert.IsFalse(BoardScreenLayout.Overlaps(Local(item), gridRect), $"{screen}: {item.name} 와 보드 겹침");
                for (int i = 0; i < BoardScreenLayout.AllRegions.Length; i++)
                for (int j = i + 1; j < BoardScreenLayout.AllRegions.Length; j++)
                    Assert.IsFalse(BoardScreenLayout.Overlaps(Local(applier.Get(BoardScreenLayout.AllRegions[i])),
                        Local(applier.Get(BoardScreenLayout.AllRegions[j]))), $"{screen}: 영역 {i}·{j} 겹침");
            }
        }

        [Test]
        public void LayoutApplier_InvalidConfig_ChangesNothing()
        {
            var bad = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            _cleanup.Add(bad);
            bad.boardTop = 0.8f;
            bad.inventoryTop = 0.7f;
            Assert.IsFalse(bad.IsValid);

            var root = NewUi<RectTransform>("SafeAreaRoot");
            var board = NewUi<RectTransform>("Board", root);
            board.anchorMin = new Vector2(0.1f, 0.1f);
            var applier = root.gameObject.AddComponent<BoardScreenLayoutApplier>();
            applier.Config = bad;
            applier.SetRegions(board, null, null, null, null);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("BoardScreenLayoutConfig"));
            Assert.IsFalse(applier.Apply());
            Assert.AreEqual(new Vector2(0.1f, 0.1f), board.anchorMin);
        }
    }
}
