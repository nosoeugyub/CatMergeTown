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
