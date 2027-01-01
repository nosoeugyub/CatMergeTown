using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Auth;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 설정 화면 (볼륨 §2 UI "설정", T-046 완료 기준 "소리 끄기"). 기획서에 설정 항목 목록이 없어 소리 켜기/끄기 1개만 둔다.
    /// 화면 모서리의 [설정] 버튼 → 패널 [소리: 켜짐/꺼짐] [닫기]. 끄면 SoundSettings.Muted → BGM·SFX 모두 꺼진다.
    /// T-056: 로그인 영역 — 상태 줄, 안내 문구, 플랫폼별 로그인 버튼(Android 구글 / iOS Apple·구글 / 에디터 가짜), 로그인 뒤에는 [로그아웃].
    /// 로그인은 선택이다 (안 해도 게스트로 게임 전체를 할 수 있다).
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

        [Header("로그인 문구 (T-056)")]
        [SerializeField] private string authGuestLabel = "로그인 안 함 (게스트)";
        [SerializeField] private string authSigningInLabel = "로그인 중…";
        [SerializeField] private string authSignedInFormat = "{0} 계정으로 로그인됨";
        [Tooltip("T-057: 로그인한 사용자 ID 줄. {0} = 사용자 ID")]
        [SerializeField] private string authUserIdFormat = "ID: {0}";
        [SerializeField] private string fakeProviderName = "테스트";
        [SerializeField] private string googleProviderName = "구글";
        [SerializeField] private string appleProviderName = "Apple";
        [SerializeField] private string signInButtonFormat = "{0} 로그인";
        [SerializeField] private string signOutLabel = "로그아웃";
        [SerializeField] private string noticeSignedIn = "로그인했어요.";
        [SerializeField] private string noticeAutoSignedIn = "자동으로 로그인했어요.";
        [SerializeField] private string noticeFailed = "로그인하지 못했어요. 게스트로 계속할 수 있어요.";
        [SerializeField] private string noticeCancelled = "로그인을 취소했어요.";
        [SerializeField] private string noticeUnavailable = "지금은 이 방법으로 로그인할 수 없어요.";
        [SerializeField] private string noticeSignedOut = "로그아웃했어요. 진행은 이 기기에 남아 있어요.";

        [Header("배치 (화면 비율)")]
        [SerializeField] private Vector2 openButtonMin = new Vector2(0.88f, 0.905f);
        [SerializeField] private Vector2 openButtonMax = new Vector2(0.98f, 0.935f);
        [SerializeField] private int sortingOrder = 80;

        private SoundSettings _settings;
        private SoundSettings _subscribed;
        private RectTransform _root;
        private RectTransform _panel;
        private TMP_Text _soundLabel;
        private TMP_Text _authStatusLabel;
        private TMP_Text _authNoticeLabel;
        private TMP_Text _authUserIdLabel;
        private RectTransform _authRow;
        private RectTransform _box, _title;
        private AuthService _auth;
        private AuthService _authSubscribed;
        private readonly List<Button> _signInButtons = new List<Button>();
        private readonly List<AuthProviderKind> _signInKinds = new List<AuthProviderKind>();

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

        /// <summary>쓸 로그인 서비스 (비우면 AuthService.Current).</summary>
        public AuthService Auth
        {
            get => _auth ?? AuthService.Current;
            set
            {
                _auth = value;
                if (_root != null) RebuildAuthButtons();
            }
        }

        /// <summary>로그인 칸을 보일까: 로그인 기능이 켜졌거나, 로그인 서비스를 직접 넣었을 때(테스트).</summary>
        public bool ShowsLogin => AuthService.LoginEnabled || _auth != null;

        /// <summary>서버 기록 단추를 보일까: 서버 저장을 켠 빌드에서만.</summary>
        public bool ShowsCloud => !ShowsLogin && CatMergeTown.Cloud.CloudBackends.Available;

        private Button _cloudButton, _privacyButton, _supportButton, _adPrivacyButton, _withdrawButton, _languageButton, _discordButton;
        private TMP_Text _languageLabel;

        private RectTransform _languagePicker;
        public bool ShowsLanguage => !ShowsLogin && Loc.GlobalEnabled;
        public Button LanguageButton => _languageButton;
        public Button DiscordButton => _discordButton;

        /// <summary>Explicit platform navigation; replace in UI tests to avoid opening a real browser.</summary>
        public Action<string> DiscordUrlOpener { get; set; } = Application.OpenURL;

        private void OpenDiscord()
        {
            var config = CatMergeTown.Services.ServicesConfig.Current;
            // Revalidate at click time. Only a direct user click launches the official invitation.
            if (config.HasDiscordInvite) DiscordUrlOpener?.Invoke(config.discordInviteUrl);
        }

        private void OnLanguageButton()
        {
            if (_languagePicker != null && _languagePicker.gameObject.activeSelf)
            {
                _languagePicker.gameObject.SetActive(false);
                return;
            }
            if (_languagePicker == null)
            {
                _languagePicker = AdUi.Stretch("LanguagePicker", _panel);
                CmtImage.CreateSolidImage(_languagePicker, new Color(0f, 0f, 0f, .45f)).raycastTarget = true;
                var frame = AdUi.Rect("LanguageFrame", _languagePicker, new Vector2(.07f, .22f), new Vector2(.93f, .78f));
                AdUi.Image(frame, panelSprite, new Color(1f, .96f, .88f));
                AdUi.Text(AdUi.Rect("LanguageTitle", frame, new Vector2(.06f, .87f), new Vector2(.94f, .98f)),
                    Loc.LanguageTitle, 36, new Color(.35f, .25f, .2f));
                var codes = new List<string> { Loc.Auto };
                foreach (var code in Loc.SupportedLanguages)
                    if (Loc.HasTable(code)) codes.Add(code);
                int rows = (codes.Count + 1) / 2;
                float h = .70f / rows;
                for (int i = 0; i < codes.Count; i++)
                {
                    string code = codes[i];
                    float x = .05f + (i % 2) * .46f;
                    float y = .84f - (i / 2) * h;
                    string label = Loc.NativeName(code);
                    var selected = code;
                    AdUi.Button("Locale_" + code, frame, new Vector2(x, y - h * .82f), new Vector2(x + .44f, y),
                        buttonSprite, new Color(.85f, .9f, 1f), label, 30, () =>
                        {
                            Loc.SetLanguage(selected);
                            _languagePicker.gameObject.SetActive(false);
                            RefreshLanguage();
                        }, out var localeLabel);
                    localeLabel.textPreprocessor = null;
                    if (code != Loc.Auto) CmtText.ApplyLocaleFont(localeLabel, code);
                }
                AdUi.Button("LanguageClose", frame, new Vector2(.30f, .025f), new Vector2(.70f, .115f),
                    buttonSprite, new Color(.85f, .85f, .85f), closeLabel, 30,
                    () => _languagePicker.gameObject.SetActive(false), out _);
            }
            _languagePicker.gameObject.SetActive(true);
            _languagePicker.SetAsLastSibling();
        }

        private void RefreshLanguage()
        {
            if (_languageLabel == null) return;
            string code = Loc.SavedLanguage;
            string name = code == Loc.Auto ? Loc.SystemLabel : code.ToUpperInvariant();
            _languageLabel.text = Loc.EffectiveLanguage(Loc.RequestedLanguage) == Loc.Language
                ? Loc.LanguageTitle + ": " + name : Loc.LanguageTitle + ": " + name + "\n" + Loc.RestartLabel;
            CmtText.ApplyLocaleFont(_languageLabel, Loc.Language);
        }
        /// <summary>광고 개인정보 설정 단추 (유럽 등 동의 지역에서만 보인다).</summary>
        public Button AdPrivacyButton => _adPrivacyButton;
        private TMP_Text _cloudLabel;
        private bool _cloudConfirm, _cloudBusy;

        /// <summary>두 번 눌러야 지운다. 지운 뒤에는 같은 단추로 다시 켠다.</summary>
        private async void OnCloudButton()
        {
            if (_cloudBusy) return;
            if (CatMergeTown.Cloud.CloudRunner.TurnedOff)
            {
                CatMergeTown.Cloud.CloudRunner.TurnOn();
                RefreshCloud();
                return;
            }
            if (!_cloudConfirm)
            {
                _cloudConfirm = true;
                _cloudLabel.text = "정말 지울까요? 한 번 더 누르기";
                return;
            }
            _cloudConfirm = false;
            _cloudBusy = true;
            _cloudLabel.text = "지우는 중…";
            bool ok = await CatMergeTown.Cloud.CloudRunner.DeleteAccountAsync();
            _cloudBusy = false;
            if (this == null) return;
            RefreshCloud();
            if (!ok) _cloudLabel.text = "지우지 못했어요. 인터넷을 확인해 주세요";
        }

        private void RefreshCloud()
        {
            _cloudConfirm = false;
            if (_cloudLabel != null && !_cloudBusy)
                _cloudLabel.text = CatMergeTown.Cloud.CloudRunner.TurnedOff ? "서버 저장 다시 켜기" : "서버 기록 지우기";
        }

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;
        public Button OpenButton { get; private set; }
        public Button SoundButton { get; private set; }
        public Button CloseButton { get; private set; }
        public string SoundLabelText => _soundLabel != null ? _soundLabel.text : null;
        public Button SignOutButton { get; private set; }
        public IReadOnlyList<Button> SignInButtons => _signInButtons;
        public string AuthStatusText => _authStatusLabel != null ? _authStatusLabel.text : null;
        public string AuthNoticeText => _authNoticeLabel != null ? _authNoticeLabel.text : null;
        /// <summary>T-057: 로그인한 사용자 ID 줄 (게스트 = 빈 문자열).</summary>
        public string AuthUserIdText => _authUserIdLabel != null ? _authUserIdLabel.text : null;

        /// <summary>해당 제공자의 로그인 버튼 (없으면 null).</summary>
        public Button SignInButtonFor(AuthProviderKind kind)
        {
            int i = _signInKinds.IndexOf(kind);
            return i >= 0 ? _signInButtons[i] : null;
        }

        public event Action<bool> Opened;

        private void Awake() => BuildUi();

        private void OnDestroy()
        {
            if (_subscribed != null) _subscribed.Changed -= OnChanged;
            _subscribed = null;
            if (_authSubscribed != null) _authSubscribed.Changed -= OnAuthChanged;
            _authSubscribed = null;
        }

        public void Open()
        {
            BuildUi();
            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();
            ApplyLoginLayout(); // 광고 동의 지역 여부는 켠 뒤에 알게 되므로 열 때마다 다시 배치
            Refresh();
            RefreshAuth();
            RefreshCloud();
            RefreshLanguage();
            Opened?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            _panel.gameObject.SetActive(false);
            if (_languagePicker != null) _languagePicker.gameObject.SetActive(false);
            if (ShowsLogin) Auth?.ClearNotice();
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

            var gear = CatMergeTown.Board.BoardBadgeIcons.Gear();
            if (gear != null)
            {
                // 12-11 아트 A07: 민트 젤리 + "설정" 글자 → 톱니 원 배지 (배지 화풍). 칸 높이를 너비만큼 키우고 원 비율 유지
                float cy = (openButtonMin.y + openButtonMax.y) * 0.5f, half = (openButtonMax.x - openButtonMin.x) * 0.5f * 1080f / 2400f;
                OpenButton = AdUi.Button("SettingsButton", _root, new Vector2(openButtonMin.x, cy - half), new Vector2(openButtonMax.x, cy + half), gear,
                    Color.white, "", 28, Open, out _);
                ((Image)OpenButton.targetGraphic).preserveAspect = true;
            }
            else
                OpenButton = AdUi.Button("SettingsButton", _root, openButtonMin, openButtonMax, buttonSprite,
                    new Color(1f, 0.85f, 0.5f), openLabel, 28, Open, out _); // 12-10 첫 화면 정리: 작게

            _panel = AdUi.Stretch("SettingsPanel", _root);
            var dim = CmtImage.CreateSolidImage(_panel, new Color(0f, 0f, 0f, 0.5f)); // 뒤 화면 터치 막기
            dim.raycastTarget = true;
            // T-056: 로그인 영역이 들어가 상자를 세로로 키웠다 (소리 · 로그인 상태·안내·버튼 · 닫기)
            var box = _box = AdUi.Rect("Box", _panel, new Vector2(0.10f, 0.28f), new Vector2(0.90f, 0.72f));
            AdUi.Image(box, panelSprite, new Color(1f, 0.96f, 0.88f));
            var textColor = new Color(0.35f, 0.25f, 0.2f);
            AdUi.Text(_title = AdUi.Rect("Title", box, new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.97f)),
                titleLabel, 56, textColor);
            SoundButton = AdUi.Button("SoundButton", box, new Vector2(0.15f, 0.71f), new Vector2(0.85f, 0.83f), buttonSprite,
                new Color(1f, 0.8f, 0.35f), soundOnLabel, 44, () => ToggleSound(), out _soundLabel);

            _authStatusLabel = AdUi.Text(AdUi.Rect("AuthStatus", box, new Vector2(0.05f, 0.61f), new Vector2(0.95f, 0.69f)),
                authGuestLabel, 36, textColor);
            _authNoticeLabel = AdUi.Text(AdUi.Rect("AuthNotice", box, new Vector2(0.05f, 0.51f), new Vector2(0.95f, 0.60f)),
                "", 30, new Color(0.55f, 0.35f, 0.25f));
            _authRow = AdUi.Rect("AuthButtons", box, new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.49f));
            SignOutButton = AdUi.Button("SignOutButton", _authRow, Vector2.zero, Vector2.one, buttonSprite,
                new Color(0.9f, 0.75f, 0.7f), signOutLabel, 40, () => Auth?.SignOut(), out _);
            // T-057: 로그인 버튼과 닫기 버튼 사이 빈 줄에 사용자 ID 를 보여 준다
            _authUserIdLabel = AdUi.Text(AdUi.Rect("AuthUserId", box, new Vector2(0.05f, 0.22f), new Vector2(0.95f, 0.33f)),
                "", 26, new Color(0.55f, 0.45f, 0.4f));

            CloseButton = AdUi.Button("CloseButton", box, new Vector2(0.30f, 0.06f), new Vector2(0.70f, 0.19f), buttonSprite,
                new Color(0.85f, 0.85f, 0.85f), closeLabel, 40, Close, out _);
            _cloudButton = AdUi.Button("CloudButton", box, new Vector2(0.15f, 0.42f), new Vector2(0.85f, 0.56f), buttonSprite,
                new Color(0.9f, 0.75f, 0.7f), "", 34, OnCloudButton, out _cloudLabel);
            _privacyButton = AdUi.Button("PrivacyButton", box, new Vector2(0.15f, 0.25f), new Vector2(0.85f, 0.39f), buttonSprite,
                new Color(0.85f, 0.9f, 1f), "개인정보 처리방침", 34,
                () => OpenContact(false), out _);
            _adPrivacyButton = AdUi.Button("AdPrivacyButton", box, Vector2.zero, Vector2.one, buttonSprite,
                new Color(0.85f, 0.9f, 1f), "광고 개인정보 설정", 32, () => AdPrivacy.TryShow(), out _);
            _withdrawButton = AdUi.Button("OptionalDataWithdrawal", box, Vector2.zero, Vector2.one, buttonSprite,
                new Color(0.85f, 0.9f, 1f), "광고·분석 동의 철회", 32,
                () => OptionalDataConsent.OpenWithdrawal?.Invoke(), out _);
            _languageButton = AdUi.Button("LanguageButton", box, Vector2.zero, Vector2.one, buttonSprite,
                new Color(0.85f, 0.9f, 1f), "", 32, OnLanguageButton, out _languageLabel);
            _supportButton = AdUi.Button("SupportButton", box, Vector2.zero, Vector2.one, buttonSprite,
                new Color(0.85f, 0.9f, 1f), "문의하기", 32, () => OpenContact(true), out _);
            _discordButton = AdUi.Button("DiscordButton", box, Vector2.zero, Vector2.one, buttonSprite,
                new Color(.79f, .83f, 1f), "Discord 커뮤니티", 32, OpenDiscord, out _);
            var version = AdUi.Text(AdUi.Rect("AppVersion", box, new Vector2(.1f, .013f), new Vector2(.9f, .096f)),
                "v" + Application.version, 22, new Color32(109, 71, 46, 255));
            version.raycastTarget = false;
            _panel.gameObject.SetActive(false);

            Subscribe();
            RebuildAuthButtons();
        }

        /// <summary>로그인 서비스의 제공자 수만큼 로그인 버튼을 가로로 나눠 만든다.</summary>
        private void RebuildAuthButtons()
        {
            ApplyLoginLayout();
            foreach (var b in _signInButtons)
                if (b != null) DestroySafe(b.gameObject);
            _signInButtons.Clear();
            _signInKinds.Clear();

            var auth = ShowsLogin ? Auth : null;
            if (!ReferenceEquals(_authSubscribed, auth))
            {
                if (_authSubscribed != null) _authSubscribed.Changed -= OnAuthChanged;
                _authSubscribed = auth;
                if (_authSubscribed != null) _authSubscribed.Changed += OnAuthChanged;
            }

            if (auth != null && _authRow != null)
            {
                int n = auth.Providers.Count;
                const float gap = 0.04f;
                for (int i = 0; i < n; i++)
                {
                    var kind = auth.Providers[i].Kind;
                    float w = (1f - gap * (n - 1)) / n;
                    float x0 = i * (w + gap);
                    var btn = AdUi.Button("SignIn_" + kind, _authRow, new Vector2(x0, 0f), new Vector2(x0 + w, 1f), buttonSprite,
                        new Color(0.75f, 0.88f, 1f), string.Format(signInButtonFormat, ProviderName(kind)), 40,
                        () => Auth?.SignIn(kind), out _);
                    _signInButtons.Add(btn);
                    _signInKinds.Add(kind);
                }
            }
            RefreshAuth();
        }

        /// <summary>로그인을 숨기면 그 칸을 끄고 상자를 소리·닫기만 들어가게 줄인다.</summary>
        private void ApplyLoginLayout()
        {
            bool login = ShowsLogin;
            var config = CatMergeTown.Services.ServicesConfig.Current;
            bool discord = config.HasDiscordInvite;
            _discordButton.gameObject.SetActive(discord);
            _authStatusLabel.gameObject.SetActive(login);
            _authNoticeLabel.gameObject.SetActive(login);
            _authUserIdLabel.gameObject.SetActive(login);
            _authRow.gameObject.SetActive(login);
            Place(_box, 0.10f, login ? (discord ? .23f : .28f) : .37f, .90f,
                login ? (discord ? .77f : .72f) : .63f);
            // The optional login layout has its own row below the ID. Keep the close/version
            // rows disjoint, and restore the original ID bounds if Discord is disabled.
            Place((RectTransform)_authUserIdLabel.transform, .05f,
                login && discord ? .30f : .22f, .95f, login && discord ? .35f : .33f);
            if (login && discord)
                Place((RectTransform)_discordButton.transform, .15f, .215f, .85f, .29f);
            Place(_title, 0.05f, login ? 0.86f : 0.76f, 0.95f, login ? 0.97f : 0.94f);
            Place((RectTransform)SoundButton.transform, 0.15f, login ? 0.71f : 0.45f, 0.85f, login ? 0.83f : 0.66f);
            Place((RectTransform)CloseButton.transform, .30f, login ? .105f : .12f, .70f,
                login ? (discord ? .20f : .22f) : .33f);

            bool cloud = ShowsCloud;
            bool privacy = !login && config.HasPrivacyPage;
            bool support = !login && config.HasSupportEmail;
            bool adPrivacy = !login && AdPrivacy.Required;
            bool withdraw = !login && OptionalDataConsent.OpenWithdrawal != null;
            _cloudButton.gameObject.SetActive(cloud);
            _privacyButton.gameObject.SetActive(privacy);
            _supportButton.gameObject.SetActive(support);
            _adPrivacyButton.gameObject.SetActive(adPrivacy);
            _withdrawButton.gameObject.SetActive(withdraw);
            bool language = ShowsLanguage;
            _languageButton.gameObject.SetActive(language);
            if (login || (!cloud && !privacy && !support && !adPrivacy && !withdraw && !language && !discord)) return;
            int count = (cloud ? 1 : 0) + (privacy ? 1 : 0) + (support ? 1 : 0) + (adPrivacy ? 1 : 0)
                + (withdraw ? 1 : 0) + (language ? 1 : 0) + (discord ? 1 : 0);
            float halfHeight = 0.14f + 0.035f * count;
            Place(_box, .10f, .5f - halfHeight, .90f, .5f + halfHeight);
            Place(_title, .05f, .82f, .95f, .95f);
            float row = .69f / (count + 2);
            float top = .79f;
            void AddRow(Button button, float inset)
            {
                Place((RectTransform)button.transform, inset, top - row * .83f, 1f - inset, top);
                top -= row;
            }
            AddRow(SoundButton, .15f);
            if (language) AddRow(_languageButton, .15f);
            if (cloud) AddRow(_cloudButton, .15f);
            if (privacy) AddRow(_privacyButton, .15f);
            if (adPrivacy) AddRow(_adPrivacyButton, .15f);
            if (withdraw) AddRow(_withdrawButton, .15f);
            if (support) AddRow(_supportButton, .15f);
            if (discord) AddRow(_discordButton, .15f);
            AddRow(CloseButton, .30f);
        }

        private static void OpenContact(bool email)
        {
            var config = CatMergeTown.Services.ServicesConfig.Current;
            if (email && config.HasSupportEmail) Application.OpenURL("mailto:" + config.supportEmail);
            if (!email && config.HasPrivacyPage) Application.OpenURL(config.privacyPolicyUrl);
        }

        private static void Place(RectTransform r, float x0, float y0, float x1, float y1)
        {
            r.anchorMin = new Vector2(x0, y0);
            r.anchorMax = new Vector2(x1, y1);
        }

        private static void DestroySafe(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private void OnAuthChanged() => RefreshAuth();

        private string ProviderName(AuthProviderKind kind)
        {
            switch (kind)
            {
                case AuthProviderKind.Google: return googleProviderName;
                case AuthProviderKind.Apple: return appleProviderName;
                default: return fakeProviderName;
            }
        }

        /// <summary>안내 문구 종류 → 화면 문구.</summary>
        public string NoticeText(AuthNotice notice)
        {
            switch (notice)
            {
                case AuthNotice.SignedIn: return noticeSignedIn;
                case AuthNotice.AutoSignedIn: return noticeAutoSignedIn;
                case AuthNotice.Failed: return noticeFailed;
                case AuthNotice.Cancelled: return noticeCancelled;
                case AuthNotice.Unavailable: return noticeUnavailable;
                case AuthNotice.SignedOut: return noticeSignedOut;
                default: return "";
            }
        }

        private void RefreshAuth()
        {
            if (!ShowsLogin) return;
            var auth = Auth;
            if (_authStatusLabel == null || auth == null) return;
            switch (auth.State)
            {
                case AuthState.SignedIn:
                    _authStatusLabel.text = string.Format(authSignedInFormat,
                        ProviderName(auth.SignedInProvider ?? AuthProviderKind.Fake));
                    break;
                case AuthState.SigningIn: _authStatusLabel.text = authSigningInLabel; break;
                default: _authStatusLabel.text = authGuestLabel; break;
            }
            _authNoticeLabel.text = NoticeText(auth.LastNotice);
            if (_authUserIdLabel != null)
                _authUserIdLabel.text = auth.State == AuthState.SignedIn && !string.IsNullOrEmpty(auth.UserId)
                    ? string.Format(authUserIdFormat, auth.UserId)
                    : "";
            bool signedIn = auth.State == AuthState.SignedIn;
            foreach (var b in _signInButtons)
            {
                b.gameObject.SetActive(!signedIn);
                b.interactable = auth.State == AuthState.Guest;
            }
            SignOutButton.gameObject.SetActive(signedIn);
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
