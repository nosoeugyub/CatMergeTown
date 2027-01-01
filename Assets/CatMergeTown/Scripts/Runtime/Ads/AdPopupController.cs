using System;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.UI;
using CatMergeTown.Generators;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Ads
{
    /// <summary>
    /// 메커닉 M8 광고 화면 흐름 (볼륨 §2 UI: 광고 확인 팝업·에너지 부족 팝업).
    /// - 에너지 부족 팝업: 에너지 0 에서 생산기 탭 → [기다리기] [광고 보기 +5]. 상점 버튼은 없다 (첫 테스트 제외, M4).
    /// - 광고 확인 팝업: 에너지 바 [+] 또는 쿨타임 생산기의 광고 버튼 → 보상·오늘 남은 횟수 안내 후 [광고 보기] [닫기].
    /// - 가짜 광고 화면: 전체 화면 대기(fakeAdSeconds) + 닫기 버튼. 시간 전에 닫으면 보상·횟수 변화 없음.
    /// - 오늘 횟수를 다 쓴 종류의 광고 버튼은 비활성(ui_btn_disabled).
    /// 캔버스 바로 아래(전체 화면)에 붙인다. UI 는 처음 필요할 때 코드로 만든다 (씬에는 빈 오브젝트만 저장).
    /// 수치는 GameConfig(adDailyLimit, adEnergyReward, fakeAdSeconds)에서 읽는다.
    /// </summary>
    [DisallowMultipleComponent]
    public class AdPopupController : MonoBehaviour
    {
        public const string FakeAdObjectName = "FakeAdScreen";
        public const string ConfirmPopupName = "AdConfirmPopup";
        public const string EnergyShortagePopupName = "EnergyShortagePopup";
        public const string DimObjectName = "AdPopupDim";
        public const string BackdropObjectName = "Backdrop";

        [Tooltip("생산기 탭 처리 (에너지 부족·쿨타임 광고 버튼 이벤트, 에너지 서비스)")]
        [SerializeField] private BoardGeneratorController generatorController;

        [Tooltip("M8 수치 (GameDataSource 의 GameConfig)")]
        [SerializeField] private GameConfig config;

        [Tooltip("가짜 광고 화면 그리는 순서 (로비 50·마을 완료 60 보다 위, 타이틀 100 보다 아래)")]
        [SerializeField] private int fakeAdSortingOrder = 90;

        [Header("UI 아트 (T-038/T-039) — 비어 있으면 단색")]
        [SerializeField] private Sprite popupSprite;
        [SerializeField] private Sprite primaryButtonSprite;
        [SerializeField] private Sprite secondaryButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;
        [SerializeField] private Sprite closeButtonSprite;

        private static readonly Color PrimaryFallback = new Color(1f, 0.8f, 0.3f);
        private static readonly Color SecondaryFallback = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color PopupFallback = new Color(1f, 0.97f, 0.9f);

        private EnergyService _energy;

        public const int DefaultGoldRefillPrice = 50, DefaultGoldRefillEnergy = 10;

        // ───────── 골드로 에너지 충전 (플레이테스트 2026-12-01: 골드가 쌓이기만 하고 쓸 곳이 없었다) ─────────
        [Tooltip("에너지 0 팝업 [골드로 충전] 의 오늘 첫 가격 (하루 안에서 살수록 두 배)")]
        [Min(1)] [SerializeField] private int goldRefillPrice = DefaultGoldRefillPrice;
        [Tooltip("[골드로 충전] 으로 받는 에너지")]
        [Min(1)] [SerializeField] private int goldRefillEnergy = DefaultGoldRefillEnergy;

        /// <summary>골드 지갑 (GameSaveBootstrap 이 넣는다). 없으면 [골드로 충전] 버튼은 꺼진다.</summary>
        public CatMergeTown.Economy.GoldWallet Gold { get; set; }
        /// <summary>지금 마을 (GameSaveBootstrap 이 넣는다). 충전 가격도 마을 골드 크기를 따라간다 — 안 그러면 뒤 마을에서 충전이 버는 골드보다 싸져 무한 반복이 된다.</summary>
        public Func<CatMergeTown.Data.VillageRow> CurrentVillage { get; set; }
        /// <summary>지금 가격. 12-14: 하루 안에서 살수록 두 배 (늘 같은 값이면 골드로 끝없이 사서 10마을이 33일 → 27일로 줄었다).</summary>
        public int GoldRefillPrice => AdDailyLimits.DoubledPrice(
            CurrentVillage?.Invoke()?.ScaleGold(goldRefillPrice) ?? goldRefillPrice, BoughtToday(DailyPurchase.GoldEnergy));

        private int BoughtToday(DailyPurchase p) => EnsureRewards() ? Rewards.Limits.GetBought(p) : 0;
        public int GoldRefillEnergy => goldRefillEnergy;
        private Button _shortageGold;
        public Button ShortageGoldButton => _shortageGold;

        // ───────── 다이아 소모처 (12-08 로드맵 3차) ─────────
        private Button _shortageDiamond;
        private Button _confirmDiamond;
        public Button ShortageDiamondButton => _shortageDiamond;
        public Button ConfirmDiamondButton => _confirmDiamond;
        /// <summary>지금 다이아 가격 (하루 안에서 살수록 두 배, 상점의 작은 에너지와 횟수를 같이 센다).</summary>
        public int DiamondEnergyCost => AdDailyLimits.DoubledPrice(Config != null ? Config.diamondEnergyCost : 5, BoughtToday(DailyPurchase.DiamondEnergy));
        public int DiamondEnergyAmount => Config != null ? Config.diamondEnergyAmount : 35;
        public int DiamondCooldownSkipCost => Config != null ? Config.diamondCooldownSkip : 3;
        private GeneratorService _generators;
        private bool _connected;

        // UI
        private RectTransform _dim;
        private GameObject _confirm;
        private TMP_Text _confirmTitle, _confirmBody, _confirmRemaining;
        private TMP_Text _shortageTitle;
        private Button _confirmWatch;
        private GameObject _shortage;
        private TMP_Text _shortageTimer, _shortageRemaining;
        private Button _shortageWait, _shortageAd;
        private GameObject _fakeAd;
        private TMP_Text _fakeAdText;
        private Button _fakeAdClose;

        private AdType _confirmType;
        private string _confirmGenId;

        // ───────── 연결 ─────────

        public BoardGeneratorController GeneratorController
        {
            get => generatorController;
            set => generatorController = value;
        }

        public GameConfig Config
        {
            get
            {
                if (config != null) return config;
                var view = generatorController != null ? generatorController.GetComponent<BoardView>() : null;
                return view != null && view.Database != null ? view.Database.Config : null;
            }
            set => config = value;
        }

        /// <summary>에너지 서비스 (지정하지 않으면 생산기 컨트롤러의 것 = HUD·생산과 같은 인스턴스).</summary>
        public EnergyService Energy
        {
            get => _energy ?? (generatorController != null ? generatorController.Energy : null);
            set => _energy = value;
        }

        /// <summary>생산기 서비스 (지정하지 않으면 생산기 컨트롤러의 현재 마을 서비스).</summary>
        public GeneratorService Generators
        {
            get => _generators ?? (generatorController != null ? generatorController.Service : null);
            set => _generators = value;
        }

        public AdRewardService Rewards { get; private set; }

        /// <summary>광고 일일 횟수 저장소 (T-019 기기 저장 파일). null 이면 PlayerPrefs. 기본 흐름을 만들기 전에 넣는다.</summary>
        public IAdDailyStore DailyStore { get; set; }

        /// <summary>가짜 광고 (Rewards 를 기본으로 만들었을 때). SDK 로 바꾸면 null.</summary>
        public FakeAdService FakeAds { get; private set; }

        /// <summary>광고 보상 흐름을 끼운다 (테스트·실제 SDK). fakeAds 가 있으면 가짜 광고 화면을 그 상태로 그린다.</summary>
        public void Initialize(AdRewardService rewards, FakeAdService fakeAds)
        {
            if (FakeAds != null)
            {
                FakeAds.Started -= OnFakeAdStarted;
                FakeAds.Finished -= OnFakeAdFinished;
            }
            Rewards = rewards;
            FakeAds = fakeAds;
            if (FakeAds != null)
            {
                FakeAds.Started += OnFakeAdStarted;
                FakeAds.Finished += OnFakeAdFinished;
            }
        }

        /// <summary>기본 흐름(가짜 광고 + 기기 저장 일일 횟수)을 만든다. 설정이 없으면 false.</summary>
        public bool EnsureRewards()
        {
            if (Rewards != null) return true;
            var cfg = Config;
            if (cfg == null) return false;
            var limits = DailyStore != null
                ? new AdDailyLimits(cfg, () => DateTime.Now, DailyStore)
                : AdDailyLimits.CreateDefault(cfg);
            var real = Application.isPlaying ? AdServices.Factory?.Invoke() : null;
            var fake = real == null ? new FakeAdService(() => cfg.fakeAdSeconds) :
                (real as OptionalAdService)?.AlphaPreview;
            Initialize(new AdRewardService(cfg, real ?? fake, limits), fake);
            Rewards.Unavailable += _ => { if (generatorController != null) generatorController.ShowNotice("지금은 볼 광고가 없어요. 조금 뒤에 다시 해 주세요"); };
            return true;
        }

        /// <summary>이 종류 광고 버튼을 켤지 (오늘 남은 횟수, 재생 중 아님).</summary>
        public bool CanWatch(AdType type) => EnsureRewards() && Rewards.CanWatch(type);

        private void OnEnable() => ConnectToGenerators();

        private void OnDisable()
        {
            if (!_connected || generatorController == null) return;
            generatorController.EnergyShortageTapped -= HandleEnergyShortage;
            generatorController.AdRequested -= HandleCooldownAdRequested;
            generatorController.CooldownAdAvailable = null;
            _connected = false;
        }

        /// <summary>생산기 컨트롤러 이벤트에 연결한다 (EditMode 테스트에서는 직접 부른다).</summary>
        public void ConnectToGenerators()
        {
            if (_connected || generatorController == null) return;
            generatorController.EnergyShortageTapped += HandleEnergyShortage;
            generatorController.AdRequested += HandleCooldownAdRequested;
            generatorController.CooldownAdAvailable = () => CanWatch(AdType.CooldownReset);
            _connected = true;
        }

        private void Update()
        {
            if (FakeAds != null && FakeAds.IsShowing) FakeAds.Tick(Time.unscaledDeltaTime);
            RefreshUi();
        }

        // ───────── 진입점 ─────────

        /// <summary>에너지가 모자라 생산 못 함 → 에너지 부족 팝업.</summary>
        public void HandleEnergyShortage(string genId) => OpenEnergyShortage();

        /// <summary>쿨타임 생산기의 광고 버튼 → 광고 확인 팝업 (쿨타임 초기화).</summary>
        public void HandleCooldownAdRequested(string genId) => OpenAdConfirm(AdType.CooldownReset, genId);

        public bool IsEnergyShortageOpen => _shortage != null && _shortage.activeSelf;
        public bool IsConfirmOpen => _confirm != null && _confirm.activeSelf;
        public bool IsFakeAdOpen => _fakeAd != null && _fakeAd.activeSelf;

        // 상점(같은 오브젝트)이 같은 틀·버튼 그림을 쓴다 (12-12 A30)
        public Sprite PopupSprite => popupSprite;
        public Sprite PrimaryButtonSprite => primaryButtonSprite;
        public Sprite DisabledButtonSprite => disabledButtonSprite;
        public Sprite SecondaryButtonSprite => secondaryButtonSprite;

        public GameObject EnergyShortagePopup => _shortage;
        public GameObject ConfirmPopup => _confirm;
        public GameObject FakeAdScreen => _fakeAd;
        public Button ShortageWaitButton => _shortageWait;
        public Button ShortageAdButton => _shortageAd;
        public Button ConfirmWatchButton => _confirmWatch;
        public Button FakeAdCloseButton => _fakeAdClose;
        public AdType ConfirmType => _confirmType;

        public void OpenEnergyRefill()
        {
            if (generatorController != null && generatorController.TryClaimFirstVillageRescue()) return;
            OpenEnergyShortage();
        }

        public void OpenEnergyShortage()
        {
            BuildUi();
            HideAll();
            _shortageTitle.text = Energy != null && Energy.Current > 0 ? "에너지 충전" : "에너지가 없어요";
            PopupSkin.RibbonTitle((RectTransform)_shortage.transform, _shortageTitle);
            _shortage.SetActive(true);
            ShowDim(true);
            RefreshUi();
        }

        public void OpenAdConfirm(AdType type, string genId = null)
        {
            BuildUi();
            HideAll();
            _confirmType = type;
            _confirmGenId = genId;
            _confirmTitle.text = "광고 보기";
            PopupSkin.RibbonTitle((RectTransform)_confirm.transform, _confirmTitle);
            _confirm.SetActive(true);
            ShowDim(true);
            RefreshUi();
        }

        public void CloseAll()
        {
            if (_dim == null) return;
            HideAll();
            ShowDim(false);
        }

        // ───────── 버튼 ─────────

        private void OnShortageWait()
        {
            CloseAll();
            if (Energy != null && Energy.Current == 0) generatorController?.ShowEnergyAlternatives();
        }

        /// <summary>[골드로 충전]: GoldRefillPrice 골드로 goldRefillEnergy 에너지. 골드가 모자라면 아무 일도 없다.</summary>
        public bool BuyEnergyWithGold()
        {
            var energy = Energy;
            if (energy == null || Gold == null || !Gold.TrySpend(GoldRefillPrice)) return false;
            Rewards?.Limits.RecordBought(DailyPurchase.GoldEnergy);
            energy.Grant(goldRefillEnergy);
            CloseAll();
            return true;
        }

        private void OnShortageGold() => BuyEnergyWithGold();

        /// <summary>[다이아로 충전]: 다이아 diamondEnergyCost 로 에너지 diamondEnergyAmount. 다이아가 모자라면 아무 일도 없다.</summary>
        public bool BuyEnergyWithDiamonds()
        {
            var energy = Energy;
            if (energy == null || !CatMergeTown.Economy.Diamonds.TrySpend(DiamondEnergyCost)) return false;
            Rewards?.Limits.RecordBought(DailyPurchase.DiamondEnergy);
            energy.Grant(DiamondEnergyAmount);
            CloseAll();
            return true;
        }

        /// <summary>쿨타임 생산기를 다이아 diamondCooldownSkip 으로 바로 가득 채운다 (광고 확인 팝업의 다이아 버튼).</summary>
        public bool SkipCooldownWithDiamonds()
        {
            var gen = Generators;
            if (_confirmType != AdType.CooldownReset || gen == null || !gen.IsCoolingDown(_confirmGenId)) return false;
            if (!CatMergeTown.Economy.Diamonds.CanAfford(DiamondCooldownSkipCost)) return false;
            if (!gen.RefillNow(_confirmGenId)) return false;
            CatMergeTown.Economy.Diamonds.TrySpend(DiamondCooldownSkipCost);
            CloseAll();
            return true;
        }

        private void OnShortageAd()
        {
            if (!CanWatch(AdType.EnergyRefill)) return;
            var energy = Energy;
            if (energy == null) return;
            CloseAll();
            Rewards.WatchEnergy(energy, outcome =>
            {
                // 중간에 닫았는데 여전히 에너지가 없으면 팝업으로 돌아간다.
                if (outcome == AdWatchOutcome.Cancelled && energy.Current <= 0) OpenEnergyShortage();
                LogOutcome(AdType.EnergyRefill, outcome);
            });
        }

        private void OnConfirmWatch()
        {
            var type = _confirmType;
            if (!CanWatch(type)) return;
            CloseAll();
            switch (type)
            {
                case AdType.EnergyRefill:
                    if (Energy != null) Rewards.WatchEnergy(Energy, o => LogOutcome(type, o));
                    break;
                case AdType.CooldownReset:
                    if (Generators != null) Rewards.WatchCooldownReset(Generators, _confirmGenId, o => LogOutcome(type, o));
                    break;
                default:
                    // 보상 2배는 마을 완료 보상 화면이 Rewards.WatchDoubleStageReward 를 직접 부른다.
                    Debug.Log("[CatMergeTown] 보상 2배 광고는 마을 완료 화면에서 연결한다");
                    break;
            }
        }

        private void OnConfirmClose() => CloseAll();

        private void OnFakeAdClose() => FakeAds?.Close();

        private static void LogOutcome(AdType type, AdWatchOutcome outcome) =>
            Debug.Log($"[CatMergeTown] 광고 {type}: {outcome}");

        private void OnFakeAdStarted(AdType type)
        {
            BuildUi();
            _fakeAd.SetActive(true);
            _fakeAd.transform.SetAsLastSibling();
            RefreshUi();
        }

        private void OnFakeAdFinished(AdType type, AdResult result)
        {
            if (_fakeAd != null) _fakeAd.SetActive(false);
        }

        // ───────── 표시 갱신 ─────────

        /// <summary>남은 시간·남은 횟수·버튼 활성을 다시 그린다 (매 프레임, 테스트에서는 직접).</summary>
        public void RefreshUi()
        {
            if (_dim == null) return;
            bool hasRewards = EnsureRewards();
            int limit = hasRewards ? Rewards.Limits.Limit : 0;

            if (_shortage.activeSelf)
            {
                var energy = Energy;
                _shortageTimer.text = energy == null ? "" :
                    energy.IsRegenPaused ? "에너지가 가득 찼어요" : "다음 에너지까지 " + AdUi.FormatTime(energy.SecondsUntilNextRegen);
                int remain = hasRewards ? Rewards.GetRemaining(AdType.EnergyRefill) : 0;
                _shortageRemaining.text = $"오늘 남은 광고 {remain}/{limit}" + (BoughtToday(DailyPurchase.GoldEnergy) + BoughtToday(DailyPurchase.DiamondEnergy) > 0 ? " · 충전 값은 내일 다시 싸져요" : "");
                AdUi.SetEnabled(_shortageAd, hasRewards && Rewards.CanWatch(AdType.EnergyRefill) && energy != null,
                    primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
                SetLabel(_shortageAd, hasRewards ? $"{CatMergeTown.Economy.DevOffers.AdLabel} (+{Rewards.EnergyReward})" : "광고 보기");
                bool canBuy = Gold != null && energy != null && Gold.Amount >= GoldRefillPrice;
                AdUi.SetEnabled(_shortageGold, canBuy, primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
                SetLabel(_shortageGold, $"{CatMergeTown.Hud.CurrencyIcons.CoinAmount(GoldRefillPrice)} → +{goldRefillEnergy}");
                AdUi.SetEnabled(_shortageDiamond, energy != null && CatMergeTown.Economy.Diamonds.CanAfford(DiamondEnergyCost),
                    primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
                SetLabel(_shortageDiamond, $"{CatMergeTown.Hud.CurrencyIcons.DiamondAmount(DiamondEnergyCost)} → +{DiamondEnergyAmount}");
            }

            if (_confirm.activeSelf)
            {
                SetLabel(_confirmWatch, CatMergeTown.Economy.DevOffers.AdLabel);
                _confirmTitle.text = CatMergeTown.Economy.DevOffers.AdLabel;
                _confirmBody.text = ConfirmBody().Replace("광고를 끝까지 보면",CatMergeTown.Economy.DevOffers.Skip ? "광고 없이 바로" : "광고를 끝까지 보면");
                int remain = hasRewards ? Rewards.GetRemaining(_confirmType) : 0;
                _confirmRemaining.text = $"오늘 남은 횟수 {remain}/{limit}";
                bool targetOk = _confirmType != AdType.CooldownReset ||
                                (Generators != null && Generators.IsCoolingDown(_confirmGenId));
                AdUi.SetEnabled(_confirmWatch, hasRewards && Rewards.CanWatch(_confirmType) && targetOk,
                    primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
                bool cooldown = _confirmType == AdType.CooldownReset;
                _confirmDiamond.gameObject.SetActive(cooldown);
                if (cooldown)
                {
                    AdUi.SetEnabled(_confirmDiamond, targetOk && CatMergeTown.Economy.Diamonds.CanAfford(DiamondCooldownSkipCost),
                        primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
                    SetLabel(_confirmDiamond, $"{CatMergeTown.Hud.CurrencyIcons.DiamondAmount(DiamondCooldownSkipCost)}로 바로 채우기");
                }
            }

            if (_fakeAd.activeSelf && FakeAds != null)
                _fakeAdText.text = CatMergeTown.Timing.BuildFlavor.HasAlphaDemoAds
                    ? $"\uD14C\uC2A4\uD2B8 \uAD11\uACE0 \uC2DC\uBBAC\uB808\uC774\uC158\n\uC2E4\uC81C \uAD11\uACE0 \uC544\uB2D8\n\n{Mathf.CeilToInt(FakeAds.RemainingSec)}\uCD08"
                    : $"\uAD11\uACE0 (\uD14C\uC2A4\uD2B8)\n\n{Mathf.CeilToInt(FakeAds.RemainingSec)}\uCD08";
        }

        private string ConfirmBody()
        {
            bool has = Rewards != null;
            switch (_confirmType)
            {
                case AdType.EnergyRefill:
                    return $"광고를 끝까지 보면\n에너지 +{(has ? Rewards.EnergyReward : 0)}";
                case AdType.CooldownReset:
                    var gen = Generators;
                    double left = gen != null ? gen.GetCooldownRemainingSec(_confirmGenId) : 0d;
                    return left > 0d
                        ? $"광고를 끝까지 보면\n생산기가 바로 가득 차요\n(충전까지 {AdUi.FormatTime(left)})"
                        : "생산기가 이미 충전됐어요";
                default:
                    return $"광고를 끝까지 보면\n마을 완료 보상 {(has ? Rewards.StageRewardMultiplier : 2)}배";
            }
        }

        private static void SetLabel(Button b, string text)
        {
            var t = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            if (t != null) t.text = text;
        }

        private void HideAll()
        {
            _confirm.SetActive(false);
            _shortage.SetActive(false);
        }

        private void ShowDim(bool on)
        {
            _dim.gameObject.SetActive(on);
            if (on) _dim.SetAsLastSibling();
            // 팝업 층 전체를 캔버스 맨 앞으로: 이 오브젝트가 보드보다 앞 순서면 생산기 배지·충전 숫자가 덮개 위로 비친다 (플레이테스트)
            if (on && _dim.parent == transform) transform.SetAsLastSibling();
            if (_fakeAd.activeSelf) _fakeAd.transform.SetAsLastSibling();
        }

        // ───────── UI 만들기 ─────────

        /// <summary>팝업·가짜 광고 화면을 만든다 (한 번만).</summary>
        /// <summary>팝업(에너지·광고·상점·출석) 캔버스 순서: 섬 지도(50)·지도 위 HUD(55)·완료 화면(60) 위, 설정(80) 아래 (12-08).</summary>
        public const int PopupSortingOrder = 70;

        public void BuildUi()
        {
            if (_dim != null) return;
            var root = transform;
            // 12-08: 지도에서 상단 바의 [+]·다이아를 눌러도 팝업이 지도 뒤에 숨지 않도록 자체 캔버스로 위에 그린다
            if (GetComponent<Canvas>() == null && transform.parent != null)
            {
                var cv = gameObject.AddComponent<Canvas>();
                cv.overrideSorting = true;
                cv.sortingOrder = PopupSortingOrder;
                var parentCanvas = transform.parent.GetComponentInParent<Canvas>();
                if (parentCanvas != null) cv.additionalShaderChannels = parentCanvas.rootCanvas.additionalShaderChannels;
                if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();
            }

            _dim = AdUi.Stretch(DimObjectName, root);
            FullBleedRect.Attach(_dim); // 노치·홈 바 아래까지 덮는다 (T-049). 팝업은 가운데 고정 크기라 안전 영역 안에 남는다.
            CmtImage.CreateSolidImage(_dim, new Color(0f, 0f, 0f, 0.55f)); // 뒤쪽 탭을 막는다

            // 에너지 부족 팝업: 기다리기 · 광고 (상점 없음)
            _shortage = NewPopup(EnergyShortagePopupName, _dim, "에너지가 없어요", out _shortageTitle);
            _shortageTimer = AdUi.Text(AdUi.Rect("Timer", _shortage.transform, new Vector2(0.05f, 0.52f), new Vector2(0.95f, 0.72f)),
                "", 40, Color.black);
            _shortageRemaining = AdUi.Text(AdUi.Rect("Remaining", _shortage.transform, new Vector2(0.05f, 0.36f), new Vector2(0.95f, 0.5f)),
                "", 32, new Color(0.3f, 0.3f, 0.3f));
            _shortageWait = AdUi.Button("WaitButton", _shortage.transform, new Vector2(0.06f, 0.08f), new Vector2(0.47f, 0.3f),
                secondaryButtonSprite, SecondaryFallback, "계속하기", 36, OnShortageWait, out _);
            _shortageAd = AdUi.Button("AdButton", _shortage.transform, new Vector2(0.53f, 0.08f), new Vector2(0.94f, 0.3f),
                primaryButtonSprite, PrimaryFallback, "광고 보기", 36, OnShortageAd, out _);
            // [골드로 충전]: 남은 광고 줄 자리에 가로로 (광고를 다 써도 골드로 이어 간다)
            _shortageGold = AdUi.Button("GoldButton", _shortage.transform, new Vector2(0.06f, 0.32f), new Vector2(0.49f, 0.48f),
                primaryButtonSprite, PrimaryFallback, "골드로 충전", 30, OnShortageGold, out _);
            // 12-08: [다이아로 충전] 을 골드 버튼 옆에
            _shortageDiamond = AdUi.Button("DiamondButton", _shortage.transform, new Vector2(0.51f, 0.32f), new Vector2(0.94f, 0.48f),
                primaryButtonSprite, PrimaryFallback, "다이아로 충전", 30, () => BuyEnergyWithDiamonds(), out _);
            _shortageRemaining.rectTransform.anchorMin = new Vector2(0.05f, 0.49f);
            _shortageRemaining.rectTransform.anchorMax = new Vector2(0.95f, 0.58f);
            _shortageTimer.rectTransform.anchorMin = new Vector2(0.05f, 0.58f);

            // 광고 확인 팝업
            _confirm = NewPopup(ConfirmPopupName, _dim, "광고 보기", out _confirmTitle);
            _confirmBody = AdUi.Text(AdUi.Rect("Body", _confirm.transform, new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.78f)),
                "", 38, Color.black);
            _confirmRemaining = AdUi.Text(AdUi.Rect("Remaining", _confirm.transform, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.46f)),
                "", 32, new Color(0.3f, 0.3f, 0.3f));
            AdUi.Button("CloseButton", _confirm.transform, new Vector2(0.06f, 0.08f), new Vector2(0.47f, 0.3f),
                secondaryButtonSprite, SecondaryFallback, "닫기", 36, OnConfirmClose, out _);
            _confirmWatch = AdUi.Button("WatchButton", _confirm.transform, new Vector2(0.53f, 0.08f), new Vector2(0.94f, 0.3f),
                primaryButtonSprite, PrimaryFallback, "광고 보기", 36, OnConfirmWatch, out _);
            // 12-08: 쿨타임 생산기는 다이아로도 바로 채운다 (남은 횟수 줄 자리, 쿨타임일 때만 보인다)
            _confirmDiamond = AdUi.Button("DiamondButton", _confirm.transform, new Vector2(0.12f, 0.32f), new Vector2(0.88f, 0.46f),
                primaryButtonSprite, PrimaryFallback, "다이아로 바로 채우기", 30, () => SkipCooldownWithDiamonds(), out _);
            _confirmRemaining.rectTransform.anchorMin = new Vector2(0.05f, 0.46f);
            _confirmRemaining.rectTransform.anchorMax = new Vector2(0.95f, 0.54f);
            _confirmBody.rectTransform.anchorMin = new Vector2(0.05f, 0.54f);

            // 가짜 광고 화면 (전체 화면)
            var ad = AdUi.Stretch(FakeAdObjectName, root);
            // 별도 Canvas 로 로비·마을 완료 화면(T-022, 보상 2배 광고) 위에 그린다.
            var adCanvas = ad.gameObject.AddComponent<Canvas>();
            adCanvas.overrideSorting = true;
            adCanvas.sortingOrder = fakeAdSortingOrder;
            ad.gameObject.AddComponent<GraphicRaycaster>();
            var adBackdrop = AdUi.Stretch(BackdropObjectName, ad);
            FullBleedRect.Attach(adBackdrop); // 바탕은 화면 전체, 닫기 버튼은 안전 영역 안 (T-049)
            CmtImage.CreateSolidImage(adBackdrop, new Color(0.08f, 0.08f, 0.1f, 1f)); // 가짜 광고 화면 바탕 (탭을 막는다)
            _fakeAdText = AdUi.Text(AdUi.Rect("Text", ad, new Vector2(0.1f, 0.35f), new Vector2(0.9f, 0.65f)), "", 56, Color.white);
            _fakeAdClose = AdUi.Button("CloseButton", ad, new Vector2(0.84f, 0.85f), new Vector2(0.97f, 0.91f), // 오른쪽 위 DBG 버튼을 피해 조금 아래
                closeButtonSprite, new Color(0.9f, 0.9f, 0.9f), closeButtonSprite != null ? "" : "X", 40, OnFakeAdClose, out _);
            _fakeAd = ad.gameObject;

            _confirm.SetActive(false);
            _shortage.SetActive(false);
            _fakeAd.SetActive(FakeAds != null && FakeAds.IsShowing);
            _dim.gameObject.SetActive(false);
        }

        private GameObject NewPopup(string name, Transform parent, string title, out TMP_Text titleText)
        {
            var rt = AdUi.Rect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(780f, 620f);
            AdUi.Image(rt, popupSprite, PopupFallback);
            titleText = AdUi.Text(AdUi.Rect("Title", rt, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.95f)), title, 48, Color.black);
            titleText.fontStyle = FontStyles.Bold;
            return rt.gameObject;
        }

        /// <summary>에디터 셋업이 UI 아트를 넣는다.</summary>
        public void SetArt(Sprite popup, Sprite primary, Sprite secondary, Sprite disabled, Sprite close)
        {
            popupSprite = popup;
            primaryButtonSprite = primary;
            secondaryButtonSprite = secondary;
            disabledButtonSprite = disabled;
            closeButtonSprite = close;
        }

        private void OnDestroy()
        {
            if (FakeAds == null) return;
            FakeAds.Started -= OnFakeAdStarted;
            FakeAds.Finished -= OnFakeAdFinished;
        }
    }
}
