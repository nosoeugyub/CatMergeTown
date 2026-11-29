using System.Collections.Generic;
using CatMergeTown.UI;
using UnityEngine;

namespace CatMergeTown.Tutorial
{
    /// <summary>
    /// 튜토리얼 안내 상자 위치 계산 (T-049, 순수 계산 → 16:9~20:9 테스트).
    /// 좌표는 안전 영역(튜토리얼 화면 루트) 왼쪽 아래 = (0,0), 캔버스 단위.
    /// 후보 위치(TutorialScript.boxYBoardSteps 등)를 앞에서부터 보고, 상자(이름표 포함)가 강조 대상·손가락과 겹치지 않고
    /// 안전 영역 안에 들어가는 첫 후보를 고른다. 모두 겹치면 첫 후보.
    /// </summary>
    public static class TutorialBoxLayout
    {
        /// <summary>손가락(▼) 크기 (캔버스 px).</summary>
        public static readonly Vector2 FingerSize = new Vector2(110f, 110f);

        /// <summary>손가락이 대상 위쪽 가장자리에서 떨어진 거리 (위아래로 흔들리는 폭 포함 최대값).</summary>
        public const float FingerGap = 60f;
        public const float FingerBob = 12f;

        /// <summary>강조 테두리가 대상보다 커지는 폭 (맥박 + 테두리 여백).</summary>
        public const float HighlightPulse = 0.06f;
        public static readonly Vector2 HighlightPadding = new Vector2(16f, 16f);

        /// <summary>상자 본체 앵커 (안전 영역 비율).</summary>
        public static void BoxAnchors(TutorialScript s, float yMin, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(s.boxX.x, yMin);
            max = new Vector2(s.boxX.y, yMin + s.boxHeight);
        }

        /// <summary>상자 + 위로 튀어나온 이름표까지 포함한 사각형.</summary>
        public static Rect BoxBounds(TutorialScript s, float yMin, Vector2 safeSize)
        {
            BoxAnchors(s, yMin, out var min, out var max);
            float top = max.y + s.boxHeight * s.namePlateOverhang;
            return Rect.MinMaxRect(min.x * safeSize.x, min.y * safeSize.y, max.x * safeSize.x, top * safeSize.y);
        }

        /// <summary>강조 대상 주변에서 상자가 피해야 할 영역: 강조 테두리(최대 크기) + 손가락(있으면, 흔들림 최대 위치까지).</summary>
        public static Rect AvoidRect(Rect target, bool withFinger)
        {
            var size = target.size * (1f + HighlightPulse) + HighlightPadding;
            var highlight = new Rect(target.center - size * 0.5f, size);
            if (!withFinger) return highlight;
            float fingerTop = target.yMax + FingerGap + FingerBob + FingerSize.y * 0.5f;
            float xMin = Mathf.Min(highlight.xMin, target.center.x - FingerSize.x * 0.5f);
            float xMax = Mathf.Max(highlight.xMax, target.center.x + FingerSize.x * 0.5f);
            return Rect.MinMaxRect(xMin, highlight.yMin, xMax, Mathf.Max(highlight.yMax, fingerTop));
        }

        /// <summary>후보 중 쓸 위치(yMin, 안전 영역 비율). avoid 가 없으면 첫 후보.</summary>
        public static float ChooseY(TutorialScript s, IReadOnlyList<float> candidates, Vector2 safeSize, Rect? avoid)
        {
            if (candidates == null || candidates.Count == 0) return 0.42f;
            if (avoid == null) return candidates[0];
            var safe = new Rect(Vector2.zero, safeSize);
            foreach (float y in candidates)
            {
                var box = BoxBounds(s, y, safeSize);
                if (!SafeAreaMath.Contains(safe, box)) continue;
                if (SafeAreaMath.Overlaps(box, avoid.Value)) continue;
                return y;
            }
            return candidates[0];
        }
    }
}
