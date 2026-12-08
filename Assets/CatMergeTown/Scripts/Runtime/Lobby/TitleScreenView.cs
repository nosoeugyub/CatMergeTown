using System;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 타이틀 화면 (T-021, 볼륨 §2 UI 화면 "타이틀").
    /// 앱을 켜면 가장 위에 뜨고, 화면 아무 곳을 터치하면 닫혀 저장된 위치(마을 보드 또는 로비)가 보인다.
    /// T-066 (성엽님 결정 11-29): [시작] 버튼은 없앴다 — 터치 뒤 분기(첫 실행 → 오프닝, 아니면 저장 위치)는 그대로.
    /// 시작 위치 판단·복원은 GameSaveBootstrap(T-019) 이 이미 해 둔다 — 타이틀은 그 위를 덮을 뿐이다.
    /// 화면은 플레이 시 코드가 만든다. 별도 Canvas(sortingOrder)로 로비보다 위에 그린다.
    /// T-094: 로딩 씬을 거쳐 들어오면 터치는 로딩 화면에서 이미 받았으므로 타이틀을 띄우지 않는다 (메인 씬을 바로 재생할 때만 뜬다).
    /// </summary>
    [DisallowMultipleComponent]
    public class TitleScreenView : MonoBehaviour
    {
        public const string RootName = "TitleRoot";
        public const string BackgroundName = "Background";

        [SerializeField] private LobbyLayout layout;

        [Tooltip("앱을 켜면 타이틀을 보여 준다")]
        [SerializeField] private bool showOnLaunch = true;

        [Tooltip("로비(50) 보다 위")]
        [SerializeField] private int sortingOrder = 100;

        /// <summary>"화면을 터치하여 시작" 안내 문구 오브젝트 이름.</summary>
        public const string TapHintName = "TapToStart";

        private RectTransform _root;
        private TapAnywhere _tapArea;

        /// <summary>화면 전체 터치 영역 (BuildUi 뒤에 있다).</summary>
        public TapAnywhere TapArea => _tapArea;

        /// <summary>화면 루트 (BuildUi 뒤에 있다).</summary>
        public RectTransform Root => _root;

        public LobbyLayout Layout
        {
            get => layout;
            set => layout = value;
        }

        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        /// <summary>화면을 터치해 타이틀을 닫았다.</summary>
        public event Action Started;

        private void Awake() => ShowOnLaunch();

        /// <summary>
        /// 앱 시작 시 타이틀을 띄울지 정한다. 로딩 화면에서 이미 "화면을 터치하여 시작" 을 눌렀으면(T-094 StartTouchHandoff)
        /// 다시 띄우지 않는다 → 타이틀이 닫힌 상태이므로 첫 실행은 오프닝이 바로, 이후는 저장 위치가 바로 보인다.
        /// 띄웠으면 true.
        /// </summary>
        public bool ShowOnLaunch()
        {
            if (!showOnLaunch) return false;
            if (CatMergeTown.Loading.StartTouchHandoff.Consume()) return false;
            Show();
            return true;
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
            _root = AdUi.Stretch(RootName, transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            // 타이틀 배경: 그림이 있으면 비율을 지키며 화면을 꽉 채우고(Envelope, 자식 "Art"), 없으면 바탕색 단색
            // (ImageSettingsTests 단색 예외 "TitleRoot/Background"). 노치·홈 바 아래까지 덮는다 (T-049 FullBleedRect).
            // 글자는 안전 영역 안(_root 기준)에 둔다.
            var bgSprite = layout != null ? layout.titleBackground : null;
            // T-087 (M7 피드백 2): 그림이 없으면 크림색 판으로 덮지 않고 살짝 어둡게만 → 뒤의 마을 배경이 보인다
            var bgColor = new Color(0.12f, 0.08f, 0.05f, 0.35f);
            // 바탕은 T-087 반투명 색(그림 없으면 뒤 마을 배경이 비친다), 그림이 있으면 그 위를 비율 유지로 덮는다.
            var bgRt = AdUi.Stretch(BackgroundName, _root);
            FullBleedRect.Attach(bgRt);
            var bg = CmtImage.CreateSolidImage(bgRt, bgColor);
            Image art = null;
            if (bgSprite != null) { art = CmtImage.CreateCoverImage(bgRt, bgSprite); art.raycastTarget = false; }
            // 12-08: 굳어 있지 않게 — 그림 숨쉬기·구름·햇살·빛 알갱이
            bgRt.gameObject.AddComponent<TitleAmbience>().Build(bgRt, art != null ? art.rectTransform : null);
            // 화면 아무 곳이나 눌러 시작 (T-066: [시작] 버튼 없음, Button 컴포넌트도 쓰지 않는다). 터치 영역 = 화면 전체 배경.
            bg.raycastTarget = true;
            _tapArea = bgRt.gameObject.AddComponent<TapAnywhere>();
            _tapArea.Tapped += () => StartGame();

            var title = AdUi.Text(AdUi.Rect("Title", _root, new Vector2(0.05f, 0.60f), new Vector2(0.95f, 0.78f)),
                layout != null ? layout.titleText : "CatMergeTown", 110, Color.white);
            CmtText.SetOutline(title, new Color(0.35f, 0.2f, 0.1f), 0.18f);
            title.raycastTarget = false;

            var hint = AdUi.Text(AdUi.Rect(TapHintName, _root, new Vector2(0.1f, 0.22f), new Vector2(0.9f, 0.30f)),
                layout != null ? layout.tapToStartText : "화면을 터치하여 시작", 56, Color.white);
            CmtText.SetOutline(hint, new Color(0.35f, 0.2f, 0.1f), 0.18f);
            hint.raycastTarget = false;
            // 숨쉬기 (건틀렛 Chage_Alpha_Loop 참고: 크기 1→0.95, 투명도 1→0.35 반복)
            hint.gameObject.AddComponent<BreathingGraphic>();

            _root.gameObject.SetActive(false);
        }
    }
}
