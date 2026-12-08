using CatMergeTown.UI;
using UnityEngine;

namespace CatMergeTown.Tutorial
{
    /// <summary>
    /// 튜토리얼 안내 상자·강조 테두리·손가락 배치 계산 (T-049, 순수 계산 → 16:9~20:9 테스트).
    /// 상자 위치 규칙은 T-090 그대로다:
    ///  - 주문 소개: 주문 카드 바로 아래 (TutorialScript.boxUnderOrdersY)
    ///  - 보드 단계: 보드 맨 아래(하단 바 바로 위, boxBottomY). 강조 칸 아래쪽이 그 상자 높이에 걸리면 주문 카드 바로 아래로
    ///  - 복구율 단계: 위쪽 대표 장소 아래 (boxRestoreY)
    /// 좌표는 안전 영역(튜토리얼 화면 루트) 비율 0~1 또는 왼쪽 아래 원점 캔버스 단위.
    /// </summary>
    public static class TutorialBoxLayout
    {
        /// <summary>손가락(▼) 크기 (캔버스 px).</summary>
        public static readonly Vector2 FingerSize = new Vector2(110f, 110f);

        /// <summary>손가락이 대상 위쪽 가장자리에서 떨어진 거리와 위아래로 흔들리는 폭.</summary>
        public const float FingerGap = 60f;
        public const float FingerBob = 12f;

        /// <summary>강조 테두리가 대상보다 커지는 폭 (맥박 + 테두리 여백).</summary>
        public const float HighlightPulse = 0.06f;
        public static readonly Vector2 HighlightPadding = new Vector2(16f, 16f);

        /// <summary>이름표 앵커 (안내 상자 기준, 위로 튀어나온다).</summary>
        public static readonly Vector2 NamePlateMin = DialogueBoxSpec.NamePlateMin; // 12-08: 모든 대사 상자 같은 규격
        public static readonly Vector2 NamePlateMax = DialogueBoxSpec.NamePlateMax;

        /// <summary>
        /// 안내 상자 아래쪽 위치 (안전 영역 높이 비율). highlightBottom01 = 강조 테두리 아래쪽(안전 영역 높이 비율), 없으면 null.
        /// </summary>
        public static float ChooseY(TutorialScript s, TutorialStep step, float? highlightBottom01, float? ordersBottom01 = null)
        {
            // T-091: 보드 화면이 고정 높이 배치가 되면서 주문 카드 아래 경계가 화면 비율마다 달라졌다.
            // 주문 카드 아래 경계를 알면 그 바로 아래(이름표까지 카드와 안 겹치게)에 두고, 모르면 TutorialScript 값.
            float underOrders = ordersBottom01.HasValue ? UnderOrdersY(s, ordersBottom01.Value) : s.boxUnderOrdersY;
            if (step == TutorialStep.RestoreFx) return s.boxRestoreY;
            if (step == TutorialStep.OrderIntro) return underOrders;
            if (highlightBottom01.HasValue && highlightBottom01.Value < s.boxBottomY + s.boxHeight + s.boxBottomClearance)
                return underOrders;
            return s.boxBottomY;
        }

        /// <summary>주문 카드 아래 경계와 상자 이름표 사이 여백 (안전 영역 높이 비율). 강조 테두리 맥박·여백보다 크게.</summary>
        public const float UnderOrdersGap01 = 0.02f;

        /// <summary>주문 카드 바로 아래 상자 위치: 이름표 위쪽(상자 높이 × NamePlateMax.y)이 카드 아래 경계보다 여백만큼 아래.</summary>
        public static float UnderOrdersY(TutorialScript s, float ordersBottom01) =>
            Mathf.Max(s.boxBottomY, ordersBottom01 - s.boxHeight * NamePlateMax.y - UnderOrdersGap01);

        /// <summary>상자 본체 앵커 (안전 영역 비율).</summary>
        public static void BoxAnchors(TutorialScript s, float yMin, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(s.boxX.x, yMin);
            max = new Vector2(s.boxX.y, yMin + s.boxHeight);
        }

        /// <summary>상자 본체 사각형 (캔버스 단위).</summary>
        public static Rect BoxRect(TutorialScript s, float yMin, Vector2 safeSize)
        {
            BoxAnchors(s, yMin, out var min, out var max);
            return Rect.MinMaxRect(min.x * safeSize.x, min.y * safeSize.y, max.x * safeSize.x, max.y * safeSize.y);
        }

        /// <summary>이름표 사각형 (캔버스 단위). 이름표는 말하는 사람이 있을 때(주문 소개)만 보인다.</summary>
        public static Rect NamePlateRect(TutorialScript s, float yMin, Vector2 safeSize)
        {
            var box = BoxRect(s, yMin, safeSize);
            return Rect.MinMaxRect(
                Mathf.LerpUnclamped(box.xMin, box.xMax, NamePlateMin.x), Mathf.LerpUnclamped(box.yMin, box.yMax, NamePlateMin.y),
                Mathf.LerpUnclamped(box.xMin, box.xMax, NamePlateMax.x), Mathf.LerpUnclamped(box.yMin, box.yMax, NamePlateMax.y));
        }

        /// <summary>강조 테두리 가장 클 때 사각형 (대상 + 맥박 + 여백).</summary>
        public static Rect HighlightRect(Rect target)
        {
            var size = target.size * (1f + HighlightPulse) + HighlightPadding;
            return new Rect(target.center - size * 0.5f, size);
        }

        /// <summary>손가락이 흔들리며 차지하는 가장 넓은 사각형 (대상 위쪽).</summary>
        public static Rect FingerRect(Rect target)
        {
            float cy = target.yMax + FingerGap;
            return Rect.MinMaxRect(target.center.x - FingerSize.x * 0.5f, cy - FingerBob - FingerSize.y * 0.5f,
                target.center.x + FingerSize.x * 0.5f, cy + FingerBob + FingerSize.y * 0.5f);
        }
    }
}
