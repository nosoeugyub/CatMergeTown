using System.Collections.Generic;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Hud;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-048 완료 기준: 1080×1920(16:9)·1080×2160(18:9)·1080×2340(19.5:9)·1080×2400(20:9) 세로 화면에서
    ///  1) HUD·주문 패널·보드·인벤토리의 화면 사각형이 서로 겹치지 않고 safeArea 안에 있다
    ///  2) 보드 칸 하나가 정사각형이고 보드 전체가 화면 가로 안에 들어간다
    /// 실제 씬과 같은 구조(Canvas 크기 루트 → SafeAreaRoot(SafeAreaMath) → BoardScreenLayoutApplier 영역)를 만들고
    /// 실제 배치 에셋(BoardScreenLayoutConfig·ScreenLayoutConfig·GameConfig, 없으면 기본값)으로 확인한다.
    /// safeArea 는 전체 화면과 노치·홈 바가 있는 경우(위 아래를 잘라낸 값)를 함께 본다.
    /// 배치는 main 의 T-088 비율 배치(인벤토리 맨 아래 0~9%, 보드 9~58.5%, 주문 58.5~73%)를 그대로 쓴다.
    /// 화면 캡처 없이 RectTransform 계산만 하므로 -batchmode -nographics 에서도 돈다.
    /// </summary>
    public class BoardScreenAspectLayoutTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 화면 경우 ─────────

        public static IEnumerable<TestCaseData> Cases()
        {
            var screens = new[]
            {
                new Vector2(1080f, 1920f), // 16:9
                new Vector2(1080f, 2160f), // 18:9
                new Vector2(1080f, 2340f), // 19.5:9
                new Vector2(1080f, 2400f), // 20:9
            };
            foreach (var s in screens)
            {
                string n = $"{s.x}x{s.y}";
                yield return new TestCaseData(s, new Rect(0f, 0f, s.x, s.y)).SetName($"{n}_Full");
                // 노치(위 상태 표시줄)·홈 바(아래) 로 잘린 안전 영역
                float top = s.y >= 2160f ? 110f : 72f;
                float bottom = s.y >= 2160f ? 66f : 0f;
                yield return new TestCaseData(s, new Rect(0f, bottom, s.x, s.y - top - bottom)).SetName($"{n}_Notch");
            }
        }

        // ───────── 준비 ─────────

        private T Load<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            var c = ScriptableObject.CreateInstance<T>();
            _cleanup.Add(c);
            return c;
        }

        private BoardScreenLayoutConfig Layout => Load<BoardScreenLayoutConfig>(CatMergeTownBoardScreenSetup.LayoutConfigPath);
        private ScreenLayoutConfig ScreenCfg => Load<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
        private GameConfig Game => Load<GameConfig>(CatMergeTownSceneBuilder.Root + "/Data/GameConfig.asset");

        private RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _cleanup.Add(go);
            return (RectTransform)go.transform;
        }

        private sealed class BuiltScreen
        {
            public RectTransform Canvas;
            public RectTransform SafeRoot;
            public BoardScreenLayoutApplier Applier;
            public RectTransform Board, Inventory, Orders, Restore, Hud, Energy, Gold, RestoreBar;
            public Rect CanvasRect;   // 화면 전체 (캔버스 단위, 월드 좌표)
            public Rect SafeRect;     // safeArea (캔버스 단위, 월드 좌표)
        }

        /// <summary>메인 씬 구조를 흉내 낸다: Canvas(CanvasScaler 크기) → SafeAreaRoot(safeArea 앵커) → 영역.</summary>
        private BuiltScreen Build(Vector2 screen, Rect safeAreaPx, BoardView boardView = null)
        {
            var scr = ScreenCfg;
            var canvasSize = BoardScreenLayout.CanvasSize(screen, scr.referenceResolution, scr.matchWidthOrHeight);

            var b = new BuiltScreen();
            b.Canvas = NewRect("Canvas", null);
            b.Canvas.anchorMin = b.Canvas.anchorMax = b.Canvas.pivot = new Vector2(0.5f, 0.5f);
            b.Canvas.sizeDelta = canvasSize;
            b.Canvas.position = Vector3.zero;

            b.SafeRoot = NewRect(CatMergeTownSceneBuilder.SafeAreaRootName, b.Canvas);
            SafeAreaMath.Apply(b.SafeRoot, safeAreaPx, screen);

            b.Board = boardView != null ? (RectTransform)boardView.transform : NewRect("MergeBoard", b.SafeRoot);
            if (boardView != null) b.Board.SetParent(b.SafeRoot, false);
            b.Inventory = NewRect("VillageInventory", b.SafeRoot);
            b.Orders = NewRect("OrderPanel", b.SafeRoot);
            b.Restore = NewRect("RestoreScene", b.SafeRoot);
            b.Hud = NewRect("TopHud", b.SafeRoot);
            b.Energy = NewRect("EnergyBar", b.SafeRoot);
            b.Gold = NewRect("HudGold", b.SafeRoot);
            b.RestoreBar = NewRect("HudRestore", b.SafeRoot);

            b.Applier = b.SafeRoot.gameObject.AddComponent<BoardScreenLayoutApplier>();
            b.Applier.Config = Layout;
            b.Applier.SetRegions(b.Board, b.Inventory, b.Orders, b.Restore, b.Hud);
            b.Applier.SetHudItems(b.Energy, b.Gold, b.RestoreBar);
            Assert.IsTrue(b.Applier.Apply(), "배치 적용");

            b.CanvasRect = new Rect(-canvasSize * 0.5f, canvasSize);
            var k = new Vector2(canvasSize.x / screen.x, canvasSize.y / screen.y);
            b.SafeRect = Rect.MinMaxRect(
                b.CanvasRect.xMin + safeAreaPx.xMin * k.x, b.CanvasRect.yMin + safeAreaPx.yMin * k.y,
                b.CanvasRect.xMin + safeAreaPx.xMax * k.x, b.CanvasRect.yMin + safeAreaPx.yMax * k.y);
            return b;
        }

        private static Rect World(RectTransform rt)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        // ───────── 완료 기준 1: 겹치지 않고 safeArea 안 ─────────

        [TestCaseSource(nameof(Cases))]
        public void Regions_DoNotOverlap_AndStayInsideSafeArea(Vector2 screen, Rect safeAreaPx)
        {
            Assert.IsTrue(Layout.IsValid, "배치 경계가 아래 → 위 순서");
            var b = Build(screen, safeAreaPx);

            var named = new (string name, RectTransform rt)[]
            {
                ("HUD", b.Hud), ("주문 패널", b.Orders), ("보드", b.Board), ("인벤토리", b.Inventory), ("대표 장소", b.Restore),
            };
            foreach (var (name, rt) in named)
            {
                var r = World(rt);
                Assert.Greater(r.width, 1f, $"{name} 너비");
                Assert.Greater(r.height, 1f, $"{name} 높이");
                Assert.IsTrue(BoardScreenLayout.Contains(b.SafeRect, r), $"{name} {r} 가 safeArea {b.SafeRect} 밖으로 나간다");
            }
            for (int i = 0; i < named.Length; i++)
            for (int j = i + 1; j < named.Length; j++)
                Assert.IsFalse(BoardScreenLayout.Overlaps(World(named[i].rt), World(named[j].rt)),
                    $"{named[i].name} 와 {named[j].name} 가 겹친다");

            // HUD 항목(에너지·골드·복구율): HUD 띠 안, 서로·다른 영역과 겹치지 않음
            var hud = World(b.Hud);
            var items = new[] { b.Energy, b.Gold, b.RestoreBar };
            for (int i = 0; i < items.Length; i++)
            {
                var r = World(items[i]);
                Assert.IsTrue(BoardScreenLayout.Contains(hud, r), $"{items[i].name} 가 HUD 띠 안");
                Assert.IsTrue(BoardScreenLayout.Contains(b.SafeRect, r), $"{items[i].name} 가 safeArea 안");
                foreach (var other in new[] { b.Orders, b.Board, b.Inventory })
                    Assert.IsFalse(BoardScreenLayout.Overlaps(r, World(other)), $"{items[i].name} 와 {other.name} 겹침");
                for (int j = i + 1; j < items.Length; j++)
                    Assert.IsFalse(BoardScreenLayout.Overlaps(r, World(items[j])), $"{items[i].name}·{items[j].name} 겹침");
            }

            // 위 → 아래 순서 (T-088): HUD > 대표 장소 > 주문 > 보드 > 인벤토리(맨 아래, 하단 바 [인벤토리]·[홈] 자리)
            Assert.GreaterOrEqual(World(b.Hud).yMin, World(b.Restore).yMax - 0.01f);
            Assert.GreaterOrEqual(World(b.Restore).yMin, World(b.Orders).yMax - 0.01f);
            Assert.GreaterOrEqual(World(b.Orders).yMin, World(b.Board).yMax - 0.01f);
            Assert.GreaterOrEqual(World(b.Board).yMin, World(b.Inventory).yMax - 0.01f);
            Assert.AreEqual(b.SafeRect.yMin, World(b.Inventory).yMin, 0.05f, "인벤토리(하단 바)는 안전 영역 맨 아래");
            Assert.AreEqual(b.SafeRect.yMax, World(b.Hud).yMax, 0.05f, "HUD 는 안전 영역 맨 위");
        }

        // ───────── 완료 기준 2: 정사각형 칸, 보드가 화면 가로 안 ─────────

        [TestCaseSource(nameof(Cases))]
        public void BoardCells_AreSquare_AndBoardFitsScreenWidth(Vector2 screen, Rect safeAreaPx)
        {
            var size = Game.BoardSize;
            var view = NewRect("MergeBoard", null).gameObject.AddComponent<BoardView>();
            var b = Build(screen, safeAreaPx, view);
            view.Bind(null, new BoardModel(size)); // 실제 BoardView 가 칸을 배치한다

            Assert.AreEqual(size.x * size.y, view.CellImages.Count, "칸 수");
            var boardArea = World(b.Board);
            Rect grid = default;
            bool first = true;
            float cell = -1f;
            foreach (var img in view.CellImages)
            {
                var r = World(img.rectTransform);
                Assert.Greater(r.width, 1f, "칸 크기");
                Assert.AreEqual(r.width, r.height, 0.01f, $"{img.name} 가 정사각형이 아니다 ({r.width}×{r.height})");
                if (cell < 0f) cell = r.width;
                Assert.AreEqual(cell, r.width, 0.01f, "칸 크기가 모두 같다");
                grid = first ? r : Rect.MinMaxRect(Mathf.Min(grid.xMin, r.xMin), Mathf.Min(grid.yMin, r.yMin),
                    Mathf.Max(grid.xMax, r.xMax), Mathf.Max(grid.yMax, r.yMax));
                first = false;
            }

            // 12-11 아트 A22: 칸 사이에 얇은 여백(나무 바탕 줄)을 둔다 → 칸 간격이 가로·세로 같고, 여백은 칸의 6% 미만
            float pitchX = (grid.width - cell) / Mathf.Max(1, size.x - 1);
            float pitchY = (grid.height - cell) / Mathf.Max(1, size.y - 1);
            Assert.AreEqual(pitchX, pitchY, 0.05f, "가로·세로 칸 간격이 같다");
            Assert.GreaterOrEqual(pitchX, cell - 0.01f, "칸이 겹치지 않는다");
            Assert.Less(pitchX - cell, cell * 0.06f, "칸 사이 여백은 얇은 줄");
            Assert.GreaterOrEqual(grid.xMin, b.CanvasRect.xMin - 0.01f, "보드가 화면 왼쪽 밖으로 나간다");
            Assert.LessOrEqual(grid.xMax, b.CanvasRect.xMax + 0.01f, "보드가 화면 오른쪽 밖으로 나간다");
            Assert.IsTrue(BoardScreenLayout.Contains(b.SafeRect, grid), "보드 그리드가 safeArea 안");
            Assert.IsTrue(BoardScreenLayout.Contains(boardArea, grid), "보드 그리드가 보드 영역 안");
            Assert.IsFalse(BoardScreenLayout.Overlaps(grid, World(b.Inventory)), "보드 그리드와 인벤토리 겹침");
        }

        [TestCaseSource(nameof(Cases))]
        public void Board7x9_AlsoFits(Vector2 screen, Rect safeAreaPx)
        {
            // 작업 설명의 7×9 (메커닉 §3 [제안] 값). 지금 데이터는 7×7 이지만 7×9 로 돌아가도 같은 영역에 들어가는지 본다.
            var b = Build(screen, safeAreaPx);
            var area = World(b.Board);
            var layout = new BoardGridLayout(area.size, 7, 9);
            var grid = new Rect(area.center - layout.GridSize * 0.5f, layout.GridSize);
            Assert.Greater(layout.CellSize, 0f);
            Assert.LessOrEqual(grid.width, b.CanvasRect.width + 0.01f);
            Assert.IsTrue(BoardScreenLayout.Contains(b.SafeRect, grid), "7×9 그리드가 safeArea 안");
            Assert.IsTrue(BoardScreenLayout.Contains(area, grid), "7×9 그리드가 보드 영역 안");
        }

        // ───────── 완료 기준 3: main 의 T-088 배치 유지 ─────────

        [Test]
        public void T088Layout_IsKept_InAsset()
        {
            // T-091 A안(성엽님 선택 11-30) + 해상도 대응: 하단 바·주문·HUD 고정 높이, 7×7 보드는 화면 폭에 꽉,
            // 남는 세로 공간은 마을 대표 장소가 가진다 (T-088 의 인벤토리 맨 아래 배치는 그대로)
            var c = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(CatMergeTownBoardScreenSetup.LayoutConfigPath);
            Assert.IsNotNull(c, "BoardScreenLayoutConfig.asset 이 있어야 한다");
            Assert.IsTrue(c.inventoryAtBottom, "inventoryAtBottom 켜짐");
            Assert.IsTrue(c.fixedBands, "고정 높이 배치 켜짐");
            Assert.AreEqual(134f, c.bottomBarHeight, 1e-3f, "하단 바 134");
            Assert.AreEqual(300f, c.ordersHeight, 1e-3f, "주문 300");
            Assert.AreEqual(92f, c.hudHeight, 1e-3f, "HUD 92");
            Assert.AreEqual(1f, c.boardAspect, 1e-4f, "7×7 정사각 보드");
            Assert.IsTrue(c.IsValid);
        }

        [TestCaseSource(nameof(Cases))]
        public void T091FixedBands_SameSizesOnEveryAspect_RestoreTakesTheRest(Vector2 screen, Rect safeAreaPx)
        {
            // 16:9~20:9, 노치 유무와 관계없이 하단 바·보드·주문·HUD 는 같은 크기(캔버스 단위)이고 마을 장소만 늘어난다
            var c = Layout;
            var b = Build(screen, safeAreaPx);
            var safe = b.SafeRect;
            Rect bar = World(b.Inventory), board = World(b.Board), orders = World(b.Orders), restore = World(b.Restore), hud = World(b.Hud);
            foreach (var r in new[] { bar, board, orders, restore, hud })
                Assert.AreEqual(safe.width, r.width, 0.05f, "안전 영역 전체 너비");

            Assert.AreEqual(c.bottomBarHeight, bar.height, 0.1f, "하단 바 고정 높이");
            Assert.AreEqual(c.ordersHeight, orders.height, 0.1f, "주문 고정 높이");
            Assert.AreEqual(c.hudHeight, hud.height, 0.1f, "HUD 고정 높이");
            Assert.AreEqual(safe.width * c.boardAspect, board.height, 0.1f, "보드 = 안전 영역 너비 (7×7 칸이 폭에 꽉)");
            Assert.GreaterOrEqual(restore.height, c.restoreMinHeight - 0.1f, "마을 장소 최소 높이");
            Assert.AreEqual(safe.height, bar.height + board.height + orders.height + restore.height + hud.height, 0.2f, "세로를 빈틈없이 채운다");

            // 아래 → 위 순서, 안전 영역 아래·위 끝에 붙는다
            Assert.AreEqual(safe.yMin, bar.yMin, 0.1f);
            Assert.AreEqual(bar.yMax, board.yMin, 0.1f);
            Assert.AreEqual(board.yMax, orders.yMin, 0.1f);
            Assert.AreEqual(orders.yMax, restore.yMin, 0.1f);
            Assert.AreEqual(restore.yMax, hud.yMin, 0.1f);
            Assert.AreEqual(safe.yMax, hud.yMax, 0.1f);
        }

        [Test]
        public void T091FixedBands_ShortScreen_ShrinksRestoreThenBoard()
        {
            var c = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            _cleanup.Add(c);
            c.fixedBands = true;
            // 1080×1600 (태블릿·가로로 짧은 화면): 134+1080+300+92 = 1606 > 1600 → 마을 장소 최소, 보드 축소
            var bands = BoardScreenLayout.GetBands(c, new Vector2(1080f, 1600f));
            float restore = (bands.RestoreTop - bands.OrdersTop) * 1600f;
            float board = (bands.BoardTop - bands.BarTop) * 1600f;
            Assert.AreEqual(c.restoreMinHeight, restore, 0.5f, "마을 장소는 최소 높이");
            Assert.Less(board, 1080f, "보드가 줄어든다");
            Assert.AreEqual(1f, bands.RestoreTop + c.hudHeight / 1600f, 1e-3f, "HUD 까지 화면을 넘지 않는다");
        }
    }
}
