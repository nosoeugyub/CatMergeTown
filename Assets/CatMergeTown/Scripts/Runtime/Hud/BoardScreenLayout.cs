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
    /// 머지 보드 화면 영역 계산 (순수 계산 → 테스트로 16:9·18:9·19.5:9·20:9 겹침 확인).
    /// 영역은 안전 영역 전체 너비를 쓴다. 세로 경계는 BoardScreenLayoutConfig 값(기준 높이 U 에 대한 비율)으로 정한다 (T-048).
    ///   U = min(안전 영역 높이, 안전 영역 너비 × referenceHeightPerWidth)
    ///   보드·인벤토리·주문은 아래에서부터 U 비율로 쌓고, HUD 는 위에서부터 U 비율로 붙인다.
    ///   남는 세로(18:9 이상 긴 화면)는 그 사이의 대표 장소(복구 연출) 영역이 받는다.
    /// → 16:9 이하(또는 안전 영역이 짧을 때)는 예전처럼 전체 비율 배치, 긴 화면에서는 보드·인벤토리·주문·HUD 크기가 그대로다.
    /// referenceHeightPerWidth 가 0 이하이면 U = 안전 영역 높이 (전부 비율 배치, T-020 방식).
    /// </summary>
    public static class BoardScreenLayout
    {
        public static readonly BoardScreenRegion[] AllRegions =
        {
            BoardScreenRegion.Board, BoardScreenRegion.Inventory, BoardScreenRegion.Orders,
            BoardScreenRegion.Restore, BoardScreenRegion.Hud,
        };

        /// <summary>기준 높이 U (캔버스 단위). 너비를 모르면 높이를 그대로 쓴다.</summary>
        public static float ReferenceHeight(BoardScreenLayoutConfig c, Vector2 safeAreaSize)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            float h = safeAreaSize.y;
            if (c.referenceHeightPerWidth <= 0f || safeAreaSize.x <= 0f || h <= 0f) return h;
            return Mathf.Min(h, safeAreaSize.x * c.referenceHeightPerWidth);
        }

        /// <summary>영역의 세로 구간 (안전 영역 아래 기준, 캔버스 단위).</summary>
        private static void GetBand(BoardScreenLayoutConfig c, BoardScreenRegion region, Vector2 safeAreaSize,
            out float bottom, out float top)
        {
            float h = safeAreaSize.y;
            float u = ReferenceHeight(c, safeAreaSize);
            float hudBottom = h - (1f - c.restoreTop) * u;
            switch (region)
            {
                case BoardScreenRegion.Board: bottom = 0f; top = c.boardTop * u; break;
                case BoardScreenRegion.Inventory: bottom = c.boardTop * u; top = c.inventoryTop * u; break;
                case BoardScreenRegion.Orders: bottom = c.inventoryTop * u; top = c.ordersTop * u; break;
                case BoardScreenRegion.Restore: bottom = c.ordersTop * u; top = hudBottom; break;
                default: bottom = hudBottom; top = h; break;
            }
        }

        /// <summary>
        /// 영역의 앵커 (안전 영역 기준 0~1). safeAreaSize = 영역들의 부모(SafeAreaRoot) 크기 (캔버스 단위).
        /// 크기를 모르면(0) 비율 배치(U = 높이)로 계산한다.
        /// </summary>
        public static void GetAnchors(BoardScreenLayoutConfig c, BoardScreenRegion region, Vector2 safeAreaSize,
            out Vector2 min, out Vector2 max)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (safeAreaSize.x <= 0f || safeAreaSize.y <= 0f) safeAreaSize = new Vector2(0f, 1f);
            GetBand(c, region, safeAreaSize, out float bottom, out float top);
            min = new Vector2(0f, bottom / safeAreaSize.y);
            max = new Vector2(1f, top / safeAreaSize.y);
        }

        /// <summary>크기를 모를 때의 앵커 (비율 배치 = 1080×1920 전체 화면에서와 같은 값).</summary>
        public static void GetAnchors(BoardScreenLayoutConfig c, BoardScreenRegion region, out Vector2 min, out Vector2 max) =>
            GetAnchors(c, region, Vector2.zero, out min, out max);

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
        /// HUD 띠 안에서 위아래 hudVerticalPadding(띠 높이 비율) 만큼 띄운다.
        /// </summary>
        public static void GetHudItemAnchors(BoardScreenLayoutConfig c, Vector2 xRange, Vector2 safeAreaSize,
            out Vector2 min, out Vector2 max)
        {
            GetAnchors(c, BoardScreenRegion.Hud, safeAreaSize, out var bandMin, out var bandMax);
            float pad = c.hudVerticalPadding * (bandMax.y - bandMin.y);
            min = new Vector2(xRange.x, bandMin.y + pad);
            max = new Vector2(xRange.y, bandMax.y - pad);
        }

        public static void GetHudItemAnchors(BoardScreenLayoutConfig c, Vector2 xRange, out Vector2 min, out Vector2 max) =>
            GetHudItemAnchors(c, xRange, Vector2.zero, out min, out max);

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
