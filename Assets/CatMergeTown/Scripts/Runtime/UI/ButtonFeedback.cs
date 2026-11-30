using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 버튼 눌림 손맛 (T-087): 누르면 살짝 줄고, 떼면 튕기며 돌아온다 + 약한 진동.
    /// 비활성(interactable=false) 버튼은 반응하지 않는다.
    /// 씬에 저장된 버튼과 코드로 만든 버튼 모두에 자동으로 붙는다 (AttachAll, AdUi.Button).
    /// 화면 전체 터치 영역(전체 화면 크기)은 줄어들면 어색하므로 붙이지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public const float PressedScale = 0.92f;
        public const float PressDuration = 0.07f;
        public const float ReleaseDuration = 0.22f;

        private Selectable _selectable;
        private bool _pressed;
        private float _baseScale = 1f;

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            _baseScale = transform.localScale.x;
            if (_baseScale <= 0.01f) _baseScale = 1f;
        }

        private bool CanReact => _selectable == null || _selectable.IsInteractable();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!CanReact || UiTween.IsLooping(transform)) return;
            _pressed = true;
            UiTween.ScaleTo(transform, _baseScale * PressedScale, PressDuration, UiTween.OutQuad);
            Haptics.Light();
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnPointerExit(PointerEventData eventData) => Release();

        private void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            if (UiTween.IsLooping(transform)) return;
            UiTween.ScaleTo(transform, _baseScale, ReleaseDuration, UiTween.OutBack);
        }

        private void OnDisable()
        {
            _pressed = false;
            if (!UiTween.IsLooping(transform)) transform.localScale = new Vector3(_baseScale, _baseScale, 1f);
        }

        /// <summary>버튼에 붙인다 (이미 있거나 전체 화면 터치 영역이면 건너뜀).</summary>
        public static void Attach(Selectable s)
        {
            if (s == null || s.GetComponent<ButtonFeedback>() != null) return;
            if (IsFullScreen(s.transform as RectTransform)) return;
            // 투명한 터치 영역(튜토리얼 탭 받기·건너뛰기 덮개 등)은 줄어드는 게 보이지 않거나 어색하다
            if (s.targetGraphic != null && s.targetGraphic.color.a < 0.05f) return;
            s.gameObject.AddComponent<ButtonFeedback>();
        }

        private static bool IsFullScreen(RectTransform rt)
        {
            if (rt == null) return false;
            var canvas = rt.GetComponentInParent<Canvas>();
            if (canvas == null) return false;
            var root = canvas.rootCanvas.transform as RectTransform;
            if (root == null) return false;
            var size = rt.rect.size;
            var full = root.rect.size;
            return size.x >= full.x * 0.9f && size.y >= full.y * 0.6f;
        }

        /// <summary>열린 씬의 모든 버튼에 붙인다.</summary>
        public static void AttachAll()
        {
            foreach (var b in Object.FindObjectsOfType<Button>(true)) Attach(b);
        }

        /// <summary>화면들이 버튼을 처음 필요할 때 코드로 만들므로, 0.5초마다 새 버튼을 찾아 붙인다 (버튼 수십 개라 부담 없음).</summary>
        private sealed class Scanner : MonoBehaviour
        {
            private float _next;

            private void Update()
            {
                if (Time.unscaledTime < _next) return;
                _next = Time.unscaledTime + 0.5f;
                AttachAll();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("[ButtonFeedback]") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Scanner>();
            AttachAll();
        }
    }
}
