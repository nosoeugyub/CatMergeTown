using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// UI 루트 RectTransform 을 Screen.safeArea 에 맞춘다.
    /// 해상도·방향·안전 영역이 바뀌면 다시 맞춘다 (Game 뷰 해상도 변경, Device Simulator, 회전 대응).
    /// 부모는 화면 전체를 덮는 Canvas(Screen Space) 여야 한다.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;

        public Rect LastAppliedSafeArea => _lastSafeArea;

        private void OnEnable()
        {
            _rect = GetComponent<RectTransform>();
            Refresh(force: true);
        }

        private void Update()
        {
            Refresh(force: false);
        }

        public void Refresh(bool force)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();

            Rect safeArea = Screen.safeArea;
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            if (!force && safeArea == _lastSafeArea && screenSize == _lastScreenSize) return;

            _lastScreenSize = screenSize;
            ApplySafeArea(safeArea, screenSize);
        }

        /// <summary>
        /// 주어진 안전 영역(픽셀)·화면 크기로 앵커를 맞춘다. Refresh 가 Screen 값으로 부른다.
        /// 테스트·Device Simulator 없이 특정 기기 값을 넣어 볼 때도 쓴다.
        /// </summary>
        public void ApplySafeArea(Rect safeArea, Vector2 screenSize)
        {
            if (_rect == null) _rect = GetComponent<RectTransform>();
            _lastSafeArea = safeArea;
            SafeAreaMath.Apply(_rect, safeArea, screenSize);
        }
    }
}
