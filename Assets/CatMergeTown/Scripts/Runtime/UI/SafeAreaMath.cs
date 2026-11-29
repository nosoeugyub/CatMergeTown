using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 안전 영역(픽셀)을 RectTransform 앵커(0~1)로 바꾸는 순수 계산. 테스트 가능하도록 분리.
    /// </summary>
    public static class SafeAreaMath
    {
        /// <summary>
        /// safeArea 를 화면 크기 기준 정규화 앵커로 변환한다.
        /// safeArea 가 화면 밖으로 나가 있거나 비어 있으면 화면 안으로 잘라낸다.
        /// </summary>
        public static void ComputeAnchors(Rect safeArea, Vector2 screenSize, out Vector2 anchorMin, out Vector2 anchorMax)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                anchorMin = Vector2.zero;
                anchorMax = Vector2.one;
                return;
            }

            float xMin = Mathf.Clamp(safeArea.xMin, 0f, screenSize.x);
            float yMin = Mathf.Clamp(safeArea.yMin, 0f, screenSize.y);
            float xMax = Mathf.Clamp(safeArea.xMax, xMin, screenSize.x);
            float yMax = Mathf.Clamp(safeArea.yMax, yMin, screenSize.y);

            // 잘라낸 결과가 비면 전체 화면을 쓴다 (잘못된 safeArea 값 방어).
            if (xMax - xMin <= 0f || yMax - yMin <= 0f)
            {
                anchorMin = Vector2.zero;
                anchorMax = Vector2.one;
                return;
            }

            anchorMin = new Vector2(xMin / screenSize.x, yMin / screenSize.y);
            anchorMax = new Vector2(xMax / screenSize.x, yMax / screenSize.y);
        }

        /// <summary>
        /// 안전 영역 안쪽 부모(parentRect, 화면 좌표) 아래에서 화면 전체(0,0 ~ screenSize)를 덮는 앵커 (T-049 전체 화면 배경).
        /// 결과는 0~1 밖으로 나갈 수 있다 (노치·홈 바 아래까지 늘린다). 부모가 비어 있으면 (0,0)~(1,1).
        /// </summary>
        public static void ComputeBleedAnchors(Rect parentRect, Vector2 screenSize, out Vector2 anchorMin, out Vector2 anchorMax)
        {
            if (parentRect.width <= 0f || parentRect.height <= 0f || screenSize.x <= 0f || screenSize.y <= 0f)
            {
                anchorMin = Vector2.zero;
                anchorMax = Vector2.one;
                return;
            }
            anchorMin = new Vector2(-parentRect.xMin / parentRect.width, -parentRect.yMin / parentRect.height);
            anchorMax = new Vector2((screenSize.x - parentRect.xMin) / parentRect.width, (screenSize.y - parentRect.yMin) / parentRect.height);
        }

        /// <summary>
        /// t 의 사각형을 조상 ancestor 기준(왼쪽 아래 = 0,0, 크기 = ancestor.rect.size) 좌표로 계산한다.
        /// 앵커·오프셋만으로 계산한다 (회전·확대는 무시) → Canvas 갱신·레이아웃 전(EditMode)에도 같은 값이 나온다.
        /// t 가 ancestor 아래가 아니면 맨 위 RectTransform 을 기준으로 삼는다.
        /// </summary>
        public static Rect RectIn(RectTransform t, RectTransform ancestor)
        {
            if (t == null) return default;
            if (t == ancestor) return new Rect(Vector2.zero, ancestor.rect.size);
            var parent = t.parent as RectTransform;
            if (parent == null) return new Rect(Vector2.zero, t.rect.size);
            var p = RectIn(parent, ancestor);
            var min = new Vector2(Mathf.LerpUnclamped(p.xMin, p.xMax, t.anchorMin.x), Mathf.LerpUnclamped(p.yMin, p.yMax, t.anchorMin.y)) + t.offsetMin;
            var max = new Vector2(Mathf.LerpUnclamped(p.xMin, p.xMax, t.anchorMax.x), Mathf.LerpUnclamped(p.yMin, p.yMax, t.anchorMax.y)) + t.offsetMax;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>t 위쪽의 맨 위 RectTransform (= 화면을 덮는 루트 Canvas).</summary>
        public static RectTransform TopRect(Transform t)
        {
            RectTransform top = t as RectTransform;
            for (var cur = t != null ? t.parent : null; cur != null; cur = cur.parent)
                if (cur is RectTransform rt) top = rt;
            return top;
        }

        /// <summary>두 사각형이 넓이를 가지고 겹치는가 (모서리만 닿으면 겹침 아님).</summary>
        public static bool Overlaps(Rect a, Rect b, float epsilon = 0.01f) =>
            a.xMin < b.xMax - epsilon && b.xMin < a.xMax - epsilon &&
            a.yMin < b.yMax - epsilon && b.yMin < a.yMax - epsilon;

        /// <summary>inner 가 outer 안에 있는가.</summary>
        public static bool Contains(Rect outer, Rect inner, float epsilon = 0.01f) =>
            inner.xMin >= outer.xMin - epsilon && inner.xMax <= outer.xMax + epsilon &&
            inner.yMin >= outer.yMin - epsilon && inner.yMax <= outer.yMax + epsilon;

        /// <summary>앵커를 RectTransform 에 적용하고 오프셋을 0으로 맞춘다.</summary>
        public static void Apply(RectTransform target, Rect safeArea, Vector2 screenSize)
        {
            ComputeAnchors(safeArea, screenSize, out var min, out var max);
            target.anchorMin = min;
            target.anchorMax = max;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
        }
    }
}
