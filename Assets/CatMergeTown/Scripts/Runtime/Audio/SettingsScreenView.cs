using System;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 설정 화면 (볼륨 §2 UI "설정", T-046 완료 기준 "소리 끄기"). 기획서에 설정 항목 목록이 없어 소리 켜기/끄기 1개만 둔다.
    /// 화면 모서리의 [설정] 버튼 → 패널 [소리: 켜짐/꺼짐] [닫기]. 끄면 SoundSettings.Muted → BGM·SFX 모두 꺼진다.
    /// 화면은 플레이 시 코드가 만든다. 별도 Canvas(sortingOrder)로 로비(50) 위, 타이틀(100) 아래에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettingsScreenView : MonoBehaviour
    {
        [Header("아트 (T-038·T-039 공용 버튼)")]
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite panelSprite;

        [Header("문구")]
        [SerializeField] private string openLabel = "설정";
        [SerializeField] private string titleLabel = "설정";
        [SerializeField] private string soundOnLabel = "소리: 켜짐";
        [SerializeField] private string soundOffLabel = "소리: 꺼짐";
        [SerializeField] private string closeLabel = "닫기";

        [Header("배치 (화면 비율)")]
        [SerializeField] private Vector2 openButtonMin = new Vector2(0.83f, 0.905f);
        [SerializeField] private Vector2 openButtonMax = new Vector2(0.98f, 0.945f);
        [SerializeField] private int sortingOrder = 80;

        private SoundSettings _settings;
        private SoundSettings _subscribed;
        private RectTransform _root;
        private RectTransform _panel;
        private TMP_Text _soundLabel;

        public Sprite ButtonSprite { get => buttonSprite; set => buttonSprite = value; }
        public Sprite PanelSprite { get => panelSprite; set => panelSprite = value; }

        /// <summary>쓸 설정 (비우면 SoundSettings.Current).</summary>
        public SoundSettings Settings
        {
            get => _settings ?? SoundSettings.Current;
            set
            {
                _settings = value;
                if (_root != null) Subscribe();
            }
        }

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;
        public Button OpenButton { get; private set; }
        public Button SoundButton { get; private set; }
        public Button CloseButton { get; private set; }
        public string SoundLabelText => _soundLabel != null ? _soundLabel.text : null;

        public event Action<bool> Opened;

        private void Awake() => BuildUi();

        private void OnDestroy()
        {
            if (_subscribed != null) _subscribed.Changed -= OnChanged;
            _subscribed = null;
        }

        public void Open()
        {
            BuildUi();
            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
            Refresh();
            Opened?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            _panel.gameObject.SetActive(false);
            Opened?.Invoke(false);
        }

        /// <summary>소리 켜기 ↔ 끄기. 바뀐 뒤 꺼짐이면 true.</summary>
        public bool ToggleSound()
        {
            bool muted = Settings.ToggleMuted();
            Refresh();
            return muted;
        }

        public void BuildUi()
        {
            if (_root != null) return;
            _root = AdUi.Stretch("SettingsRoot", transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();

            OpenButton = AdUi.Button("SettingsButton", _root, openButtonMin, openButtonMax, buttonSprite,
                new Color(1f, 0.85f, 0.5f), openLabel, 36, Open, out _);

            _panel = AdUi.Stretch("SettingsPanel", _root);
            var dim = CmtImage.CreateSolidImage(_panel, new Color(0f, 0f, 0f, 0.5f)); // 뒤 화면 터치 막기
            dim.raycastTarget = true;
            var box = AdUi.Rect("Box", _panel, new Vector2(0.15f, 0.38f), new Vector2(0.85f, 0.62f));
            AdUi.Image(box, panelSprite, new Color(1f, 0.96f, 0.88f));
            AdUi.Text(AdUi.Rect("Title", box, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.95f)),
                titleLabel, 56, new Color(0.35f, 0.25f, 0.2f));
            SoundButton = AdUi.Button("SoundButton", box, new Vector2(0.15f, 0.40f), new Vector2(0.85f, 0.65f), buttonSprite,
                new Color(1f, 0.8f, 0.35f), soundOnLabel, 44, () => ToggleSound(), out _soundLabel);
            CloseButton = AdUi.Button("CloseButton", box, new Vector2(0.30f, 0.08f), new Vector2(0.70f, 0.30f), buttonSprite,
                new Color(0.85f, 0.85f, 0.85f), closeLabel, 40, Close, out _);
            _panel.gameObject.SetActive(false);

            Subscribe();
        }

        private void Subscribe()
        {
            var s = Settings;
            if (!ReferenceEquals(_subscribed, s))
            {
                if (_subscribed != null) _subscribed.Changed -= OnChanged;
                _subscribed = s;
                _subscribed.Changed += OnChanged;
            }
            Refresh();
        }

        private void OnChanged(bool muted) => Refresh();

        private void Refresh()
        {
            if (_soundLabel != null) _soundLabel.text = Settings.Muted ? soundOffLabel : soundOnLabel;
        }
    }
}
