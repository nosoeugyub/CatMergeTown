using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Loading
{
    /// <summary>
    /// 로딩 씬 화면 (T-064, T-066): 로고 Image · 진행 바 · 진행 문구 · "화면을 터치하여 시작" 깜빡임 문구 ·
    /// 화면 전체 터치 영역 · 검증 실패/업데이트 필요 안내 팝업 (다시 시도 / 스토어 이동).
    /// 진행 바는 채움 막대(Fill)의 anchorMax.x 를 진행률로 맞춘다 (복구율 막대와 같은 방식, 그림 없이도 동작).
    /// 오브젝트는 에디터 메뉴 CatMergeTown/Setup/Assemble Loading Scene 이 만든다. 시작 버튼은 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingSceneView : MonoBehaviour
    {
        [SerializeField] private Image logo;
        [Tooltip("진행 바 채움 막대. anchorMin.x = 0, anchorMax.x = 진행률")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private TMP_Text progressText;

        [Header("터치하여 시작 (T-066)")]
        [Tooltip("화면 전체 터치 영역 (배경)")]
        [SerializeField] private TapAnywhere tapArea;
        [Tooltip("\"화면을 터치하여 시작\" 문구. 검증이 끝나기 전에는 숨긴다")]
        [SerializeField] private TMP_Text touchPrompt;
        [Tooltip("깜빡임 한 주기(초). 0 이하면 깜빡이지 않는다")]
        [SerializeField] private float touchBlinkPeriodSec = 1.2f;
        [Tooltip("깜빡일 때 가장 흐린 알파")]
        [Range(0f, 1f)] [SerializeField] private float touchBlinkMinAlpha = 0.6f;

        [Header("안내 팝업 (T-066)")]
        [SerializeField] private GameObject popup;
        [SerializeField] private TMP_Text popupMessage;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button storeButton;

        public Image Logo => logo;
        public RectTransform ProgressFill => progressFill;
        public TMP_Text ProgressText => progressText;
        public TapAnywhere TapArea => tapArea;
        public TMP_Text TouchPrompt => touchPrompt;
        public GameObject Popup => popup;
        public TMP_Text PopupMessage => popupMessage;
        public Button RetryButton => retryButton;
        public Button StoreButton => storeButton;

        /// <summary>마지막으로 넣은 진행률 (0~1).</summary>
        public float Progress { get; private set; }

        /// <summary>진행 바 채움 값 (0~1). 채움 막대의 anchorMax.x.</summary>
        public float FillAmount => progressFill != null ? progressFill.anchorMax.x : 0f;

        public bool IsTouchPromptShown => touchPrompt != null && touchPrompt.gameObject.activeSelf;

        /// <summary>진행 바(채움 막대의 부모 트랙)가 보이는가. 12-03: 검증 중에만 보이고 "터치하여 시작" 화면에서는 숨긴다.</summary>
        public bool IsProgressBarShown => ProgressBar != null && ProgressBar.gameObject.activeSelf;

        private Transform ProgressBar => progressFill == null ? null
            : progressFill.parent != null && progressFill.parent != transform ? progressFill.parent : progressFill;
        public bool IsPopupShown => popup != null && popup.activeSelf;
        public bool IsStoreButtonShown => storeButton != null && storeButton.gameObject.activeSelf;

        private float _blinkTime;

        /// <summary>참조를 한 번에 넣는다 (씬 조립용).</summary>
        public void Bind(Image logoImage, RectTransform fill, TMP_Text text)
        {
            logo = logoImage;
            progressFill = fill;
            progressText = text;
            SetProgress(Progress);
        }

        /// <summary>터치 문구·터치 영역·팝업 참조를 넣는다 (씬 조립용). 처음에는 문구·팝업 모두 숨긴다.</summary>
        public void BindTouchAndPopup(TapAnywhere area, TMP_Text prompt, GameObject popupRoot, TMP_Text message,
            Button retry, Button store)
        {
            tapArea = area;
            touchPrompt = prompt;
            popup = popupRoot;
            popupMessage = message;
            retryButton = retry;
            storeButton = store;
            ShowTouchPrompt(false);
            HidePopup();
        }

        /// <summary>진행률 0~1 을 진행 바에 표시한다. 범위를 벗어나면 잘라낸다.</summary>
        public void SetProgress(float progress)
        {
            if (float.IsNaN(progress)) progress = 0f;
            Progress = Mathf.Clamp01(progress);
            if (progressFill == null) return;
            progressFill.anchorMin = new Vector2(0f, progressFill.anchorMin.y);
            progressFill.anchorMax = new Vector2(Progress, progressFill.anchorMax.y);
        }

        /// <summary>진행 바를 켜고 끈다 (12-03: 검증 중에만 보인다).</summary>
        public void ShowProgressBar(bool show)
        {
            var bar = ProgressBar;
            if (bar != null) bar.gameObject.SetActive(show);
        }

        /// <summary>진행 문구(지금 하는 단계)를 표시한다.</summary>
        public void SetStage(string text)
        {
            if (progressText != null) progressText.text = text ?? string.Empty;
        }

        /// <summary>"화면을 터치하여 시작" 문구를 켜고 끈다. 켤 때 깜빡임을 처음부터 시작한다.</summary>
        public void ShowTouchPrompt(bool show)
        {
            if (touchPrompt == null) return;
            touchPrompt.gameObject.SetActive(show);
            _blinkTime = 0f;
            SetPromptAlpha(1f);
        }

        /// <summary>안내 팝업을 띄운다. showStore = 스토어 이동 버튼을 보인다 (업데이트 필요일 때).</summary>
        public void ShowPopup(string message, bool showStore)
        {
            if (popupMessage != null) popupMessage.text = message ?? string.Empty;
            if (storeButton != null) storeButton.gameObject.SetActive(showStore);
            if (popup != null) popup.SetActive(true);
        }

        public void HidePopup()
        {
            if (popup != null) popup.SetActive(false);
        }

        /// <summary>깜빡임 진행 (켜져 있을 때만).</summary>
        public void TickBlink(float deltaTime)
        {
            if (!IsTouchPromptShown || touchBlinkPeriodSec <= 0f) return;
            _blinkTime += Mathf.Max(0f, deltaTime);
            float phase = Mathf.PingPong(_blinkTime * 2f / touchBlinkPeriodSec, 1f); // 1 주기 = 밝음 → 흐림 → 밝음
            SetPromptAlpha(Mathf.Lerp(1f, touchBlinkMinAlpha, phase));
        }

        private void Update() => TickBlink(Time.unscaledDeltaTime);

        private void SetPromptAlpha(float a)
        {
            if (touchPrompt == null) return;
            var c = touchPrompt.color;
            c.a = a;
            touchPrompt.color = c;
        }
    }
}
