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

            _lastSafeArea = safeArea;
            _lastScreenSize = screenSize;
            SafeAreaMath.Apply(_rect, safeArea, screenSize);
        }
    }
}
