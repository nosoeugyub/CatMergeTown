using System;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 타이틀 화면 (T-021, 볼륨 §2 UI 화면 "타이틀").
    /// 앱을 켜면 가장 위에 뜨고, [시작](또는 화면 아무 곳) 을 누르면 닫혀 저장된 위치(마을 보드 또는 로비)가 보인다.
    /// 시작 위치 판단·복원은 GameSaveBootstrap(T-019) 이 이미 해 둔다 — 타이틀은 그 위를 덮을 뿐이다.
    /// 화면은 플레이 시 코드가 만든다. 별도 Canvas(sortingOrder)로 로비보다 위에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public class TitleScreenView : MonoBehaviour
    {
        [SerializeField] private LobbyLayout layout;

        [Tooltip("앱을 켜면 타이틀을 보여 준다")]
        [SerializeField] private bool showOnLaunch = true;

        [Tooltip("로비(50) 보다 위")]
        [SerializeField] private int sortingOrder = 100;

        private RectTransform _root;

        public LobbyLayout Layout
        {
            get => layout;
            set => layout = value;
        }

        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        /// <summary>[시작] 을 눌러 타이틀을 닫았다.</summary>
        public event Action Started;

        private void Awake()
        {
            if (showOnLaunch) Show();
        }

        public void Show()
        {
            BuildUi();
            _root.gameObject.SetActive(true);
        }

        /// <summary>게임 시작: 타이틀을 닫는다. 이미 닫혀 있으면 false.</summary>
        public bool StartGame()
        {
            if (!IsShown) return false;
            _root.gameObject.SetActive(false);
            Started?.Invoke();
            return true;
        }

        public void BuildUi()
        {
            if (_root != null) return;
            _root = AdUi.Stretch("TitleRoot", transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            // 타이틀 배경: 그림이 있으면 Simple 로 늘려 채우고, 없으면 바탕색 단색 (ImageSettingsTests 단색 예외 "TitleRoot")
            var bgSprite = layout != null ? layout.titleBackground : null;
            var bgColor = new Color(0.99f, 0.93f, 0.80f);
            var bg = bgSprite != null ? CmtImage.CreateBackgroundImage(_root, bgSprite, bgColor) : CmtImage.CreateSolidImage(_root, bgColor);
            // 화면 아무 곳이나 눌러도 시작
            var tapAnywhere = _root.gameObject.AddComponent<Button>();
            tapAnywhere.transition = Selectable.Transition.None;
            tapAnywhere.targetGraphic = bg;
            tapAnywhere.onClick.AddListener(() => StartGame());

            AdUi.Text(AdUi.Rect("Title", _root, new Vector2(0.05f, 0.60f), new Vector2(0.95f, 0.78f)),
                layout != null ? layout.titleText : "CatMergeTown", 110, new Color(0.35f, 0.25f, 0.2f));

            AdUi.Button("StartButton", _root, new Vector2(0.25f, 0.22f), new Vector2(0.75f, 0.30f),
                layout != null ? layout.buttonSprite : null, new Color(1f, 0.8f, 0.35f),
                layout != null ? layout.startLabel : "시작", 64, () => StartGame(), out _);

            _root.gameObject.SetActive(false);
        }
    }
}
