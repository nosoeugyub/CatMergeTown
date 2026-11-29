using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 안전 영역(SafeAreaFitter) 안쪽에 있어도 화면 전체(루트 Canvas)를 덮도록 앵커를 늘린다 (T-049).
    /// 화면 배경·뒤를 어둡게 까는 덮개·전체 화면 탭 영역에 붙인다 → 노치·홈 바 아래까지 빈 여백 없이 채운다.
    /// 버튼·카드·대사 창은 안전 영역 안(부모 기준 앵커)에 그대로 둔다.
    /// anchoredPosition 은 건드리지 않는다 (오프닝 흔들림처럼 위치를 옮기는 연출과 같이 쓸 수 있다).
    /// 안전 영역·해상도가 바뀌면 LateUpdate 에서 다시 맞춘다 (SafeAreaFitter.Update 다음).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class FullBleedRect : MonoBehaviour
    {
        private const float Epsilon = 0.0001f;

        /// <summary>rt 에 붙이고 바로 한 번 맞춘다 (꺼져 있어도 맞춘다).</summary>
        public static FullBleedRect Attach(RectTransform rt)
        {
            if (rt == null) return null;
            var c = rt.GetComponent<FullBleedRect>();
            if (c == null) c = rt.gameObject.AddComponent<FullBleedRect>();
            c.Apply();
            return c;
        }

        /// <summary>root 아래(꺼진 것 포함)의 FullBleedRect 를 모두 다시 맞춘다. 위 → 아래 순서.</summary>
        public static void ApplyAll(Transform root)
        {
            if (root == null) return;
            foreach (var c in root.GetComponentsInChildren<FullBleedRect>(true)) c.Apply();
        }

        private void OnEnable() => Apply();

        private void LateUpdate() => Apply();

        /// <summary>루트 Canvas 전체를 덮도록 앵커를 맞춘다. 바뀐 것이 있으면 true.</summary>
        public bool Apply()
        {
            var rt = transform as RectTransform;
            var parent = rt != null ? rt.parent as RectTransform : null;
            if (parent == null) return false;
            var top = SafeAreaMath.TopRect(parent);
            Rect parentRect = SafeAreaMath.RectIn(parent, top);
            SafeAreaMath.ComputeBleedAnchors(parentRect, top.rect.size, out var min, out var max);

            bool changed = (rt.anchorMin - min).sqrMagnitude > Epsilon * Epsilon
                           || (rt.anchorMax - max).sqrMagnitude > Epsilon * Epsilon
                           || rt.sizeDelta.sqrMagnitude > Epsilon * Epsilon;
            if (!changed) return false;
            var pos = rt.anchoredPosition;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = pos;
            return true;
        }
    }
}
