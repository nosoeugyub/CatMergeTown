using System;
using System.Collections.Generic;
using CatMergeTown.Board;
using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>머지 보드 화면의 영역.</summary>
    public enum BoardScreenRegion
    {
        Board,
        Inventory,
        Orders,
        Restore,
        Hud,
    }

    /// <summary>
    /// 머지 보드 화면 영역 계산 (순수 계산 → 테스트로 1080×1920·1080×2400 겹침 확인).
    /// 영역은 안전 영역 전체 너비를 쓰고, 세로는 BoardScreenLayoutConfig 경계로 나눈다.
    /// </summary>
    public static class BoardScreenLayout
    {
        public static readonly BoardScreenRegion[] AllRegions =
        {
            BoardScreenRegion.Board, BoardScreenRegion.Inventory, BoardScreenRegion.Orders,
            BoardScreenRegion.Restore, BoardScreenRegion.Hud,
        };

        /// <summary>
        /// 고정 높이 배치(T-091)의 세로 경계 (안전 영역 높이 비율, 아래 → 위).
        /// 하단 바·주문·HUD 는 고정 높이, 보드는 너비 × boardAspect, 나머지는 마을 대표 장소.
        /// 화면이 짧으면 마을 장소를 restoreMinHeight 까지 줄이고, 그래도 모자라면 보드를 줄인다.
        /// </summary>
        public struct Bands
        {
            public float BarTop, BoardTop, OrdersTop, RestoreTop;
        }

        public static Bands GetBands(BoardScreenLayoutConfig c, Vector2 safeAreaSize)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (!c.fixedBands)
                return new Bands
                {
                    BarTop = c.inventoryAtBottom ? c.inventoryHeight : 0f, BoardTop = c.boardTop,
                    OrdersTop = c.ordersTop, RestoreTop = c.restoreTop,
                };
            float h = Mathf.Max(1f, safeAreaSize.y);
            float w = Mathf.Max(1f, safeAreaSize.x);
            float fixedSum = c.bottomBarHeight + c.ordersHeight + c.hudHeight;
            float board = w * c.boardAspect;
            float restore = h - fixedSum - board;
            if (restore < c.restoreMinHeight)
            {
                // 짧은 화면: 마을 장소를 최소 높이까지, 모자라면 보드를 줄인다 (보드는 최소 너비의 절반)
                restore = Mathf.Min(c.restoreMinHeight, Mathf.Max(0f, h - fixedSum - board * 0.5f));
                board = Mathf.Max(0f, h - fixedSum - restore);
            }
            float y0 = c.bottomBarHeight, y1 = y0 + board, y2 = y1 + c.ordersHeight, y3 = y2 + restore;
            return new Bands { BarTop = y0 / h, BoardTop = y1 / h, OrdersTop = y2 / h, RestoreTop = Mathf.Min(y3 / h, 1f) };
        }

        /// <summary>영역의 앵커 (안전 영역 기준 0~1). 고정 높이 배치면 기준 안전 영역(1080×1920)으로 계산한다.</summary>
        public static void GetAnchors(BoardScreenLayoutConfig c, BoardScreenRegion region, out Vector2 min, out Vector2 max) =>
            GetAnchors(c, region, BoardScreenLayoutConfig.ReferenceSafeArea, out min, out max);

        /// <summary>영역의 앵커 (안전 영역 기준 0~1). safeAreaSize = 캔버스 단위 안전 영역 크기.</summary>
        public static void GetAnchors(BoardScreenLayoutConfig c, BoardScreenRegion region, Vector2 safeAreaSize, out Vector2 min, out Vector2 max)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (c.fixedBands)
            {
                var b = GetBands(c, safeAreaSize);
                float lo, hi;
                switch (region)
                {
                    case BoardScreenRegion.Board: lo = b.BarTop; hi = b.BoardTop; break;
                    case BoardScreenRegion.Inventory: lo = 0f; hi = b.BarTop; break;
                    case BoardScreenRegion.Orders: lo = b.BoardTop; hi = b.OrdersTop; break;
                    case BoardScreenRegion.Restore: lo = b.OrdersTop; hi = b.RestoreTop; break;
                    default: lo = b.RestoreTop; hi = 1f; break;
                }
                min = new Vector2(0f, lo);
                max = new Vector2(1f, hi);
                return;
            }
            float bottom, top;
            switch (region)
            {
                case BoardScreenRegion.Board: bottom = c.inventoryAtBottom ? c.inventoryHeight : 0f; top = c.boardTop; break;
                case BoardScreenRegion.Inventory:
                    bottom = c.inventoryAtBottom ? 0f : c.boardTop;
                    top = c.inventoryAtBottom ? c.inventoryHeight : c.inventoryTop;
                    break;
                case BoardScreenRegion.Orders: bottom = c.OrdersBottom; top = c.ordersTop; break;
                case BoardScreenRegion.Restore: bottom = c.ordersTop; top = c.restoreTop; break;
                default: bottom = c.restoreTop; top = 1f; break;
            }
            min = new Vector2(0f, bottom);
            max = new Vector2(1f, top);
        }

        /// <summary>영역 사각형 (안전 영역 왼쪽 아래 원점, 캔버스 단위).</summary>
        public static Rect GetRect(BoardScreenLayoutConfig c, BoardScreenRegion region, Vector2 safeAreaSize)
        {
            GetAnchors(c, region, safeAreaSize, out var min, out var max);
            return Rect.MinMaxRect(min.x * safeAreaSize.x, min.y * safeAreaSize.y, max.x * safeAreaSize.x, max.y * safeAreaSize.y);
        }

        public static Dictionary<BoardScreenRegion, Rect> GetRects(BoardScreenLayoutConfig c, Vector2 safeAreaSize)
        {
            var map = new Dictionary<BoardScreenRegion, Rect>();
            foreach (var r in AllRegions) map[r] = GetRect(c, r, safeAreaSize);
            return map;
        }

        /// <summary>보드 영역 안에 실제로 그려지는 칸 그리드 사각형 (BoardView 와 같은 규칙: 영역 가운데 정사각형 칸).</summary>
        public static Rect GetBoardGridRect(BoardScreenLayoutConfig c, Vector2 safeAreaSize, int columns, int rows)
        {
            var area = GetRect(c, BoardScreenRegion.Board, safeAreaSize);
            var grid = new BoardGridLayout(area.size, columns, rows).GridSize;
            return new Rect(area.center - grid * 0.5f, grid);
        }

        /// <summary>
        /// HUD 항목(에너지·골드·복구율)의 앵커 (안전 영역 기준 0~1). xRange = config.hudEnergyX 등.
        /// HUD 띠 안에서 위아래 hudVerticalPadding 만큼 띄운다.
        /// </summary>
        public static void GetHudItemAnchors(BoardScreenLayoutConfig c, Vector2 xRange, out Vector2 min, out Vector2 max) =>
            GetHudItemAnchors(c, xRange, BoardScreenLayoutConfig.ReferenceSafeArea, out min, out max);

        public static void GetHudItemAnchors(BoardScreenLayoutConfig c, Vector2 xRange, Vector2 safeAreaSize, out Vector2 min, out Vector2 max)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            float bandBottom = GetBands(c, safeAreaSize).RestoreTop;
            float band = 1f - bandBottom;
            float pad = c.hudVerticalPadding * band;
            min = new Vector2(xRange.x, bandBottom + pad);
            max = new Vector2(xRange.y, 1f - pad);
        }

        public static Rect GetHudItemRect(BoardScreenLayoutConfig c, Vector2 xRange, Vector2 safeAreaSize)
        {
            GetHudItemAnchors(c, xRange, safeAreaSize, out var min, out var max);
            return Rect.MinMaxRect(min.x * safeAreaSize.x, min.y * safeAreaSize.y, max.x * safeAreaSize.x, max.y * safeAreaSize.y);
        }

        /// <summary>CanvasScaler(Scale With Screen Size, Match Width Or Height) 가 만드는 캔버스 크기.</summary>
        public static Vector2 CanvasSize(Vector2 screen, Vector2 reference, float matchWidthOrHeight)
        {
            if (screen.x <= 0f || screen.y <= 0f || reference.x <= 0f || reference.y <= 0f) return screen;
            float logW = Mathf.Log(screen.x / reference.x, 2f);
            float logH = Mathf.Log(screen.y / reference.y, 2f);
            float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, Mathf.Clamp01(matchWidthOrHeight)));
            return screen / scale;
        }

        /// <summary>두 사각형이 넓이를 가지고 겹치는가 (모서리만 닿으면 겹침 아님).</summary>
        public static bool Overlaps(Rect a, Rect b, float epsilon = 0.01f) =>
            a.xMin < b.xMax - epsilon && b.xMin < a.xMax - epsilon &&
            a.yMin < b.yMax - epsilon && b.yMin < a.yMax - epsilon;

        /// <summary>inner 가 outer 안에 있는가.</summary>
        public static bool Contains(Rect outer, Rect inner, float epsilon = 0.01f) =>
            inner.xMin >= outer.xMin - epsilon && inner.xMax <= outer.xMax + epsilon &&
            inner.yMin >= outer.yMin - epsilon && inner.yMax <= outer.yMax + epsilon;
    }
}
