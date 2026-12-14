using System;
using CatMergeTown.Ads;
using CatMergeTown.Hud;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Villages
{
    /// <summary>
    /// 마을 완료 화면 (T-022, 볼륨 §2 UI "마을 완료", 메커닉 M6·M8).
    /// 흐름: 마지막 납품 → 완료 처리·저장(M6 순서 1, VillageCompletionRecorded) → 복구 완료 연출(순서 2)
    ///   → 마을 데이터 삭제(VillageLeft) → 이 화면 [스테이지 보상 골드·에너지 + 보상 2배 광고] → [확인] → 로비(순서 3).
    /// 로비는 이 화면이 닫힐 때까지 기다린다 (LobbyScreenView.CompleteScreen).
    /// 보상 2배 광고는 AdPopupController 의 광고 흐름(가짜 광고 화면·일일 횟수)을 쓴다.
    /// 화면은 처음 필요할 때 코드로 만든다 (씬에는 빈 오브젝트와 참조만). 별도 Canvas(sortingOrder)로 로비보다 위에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public class VillageCompleteScreenView : MonoBehaviour
    {
        public const string RootName = "VillageCompleteRoot";
        public const string DimName = "Dim";

        [SerializeField] private BoardScreenController screen;

        [Tooltip("보상 2배 광고 흐름 (가짜 광고 화면·일일 횟수). 비우면 씬에서 찾는다")]
        [SerializeField] private AdPopupController adPopups;

        [Tooltip("그리는 순서 (로비 50 < 완료 화면 < 가짜 광고 화면 < 타이틀 100)")]
        [SerializeField] private int sortingOrder = 60;

        [Header("UI 아트 (T-038/T-039) — 비어 있으면 단색")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite primaryButtonSprite;
        [SerializeField] private Sprite secondaryButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;
        [SerializeField] private Sprite goldIcon;
        [SerializeField] private Sprite energyIcon;

        private static readonly Color PrimaryFallback = new Color(1f, 0.8f, 0.3f);
        private static readonly Color SecondaryFallback = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color PanelFallback = new Color(1f, 0.97f, 0.9f);
        private static readonly Color BonusColor = new Color(0.2f, 0.6f, 0.2f);

        private bool _subscribed;
        private VillageCompletionResult? _pending;

        private RectTransform _root;
        private TMP_Text _title, _villageName, _goldText, _energyText, _remainingText, _claimedText;
        private Button _doubleButton, _confirmButton;
        private TMP_Text _doubleLabel;

        /// <summary>[확인]으로 화면을 닫았다 (인자 = 완료한 마을 ID). 로비가 이어서 열린다.</summary>
        public event Action<string> Closed;

        public BoardScreenController Screen
        {
            get => screen;
            set => screen = value;
        }

        public AdPopupController AdPopups
        {
            get => adPopups;
            set => adPopups = value;
        }

        public VillageCompleteRewardModel Model { get; private set; }

        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        public TMP_Text GoldText => _goldText;
        public TMP_Text EnergyText => _energyText;
        public TMP_Text RemainingText => _remainingText;
        public TMP_Text ClaimedText => _claimedText;
        public Button DoubleButton => _doubleButton;
        public Button ConfirmButton => _confirmButton;

        /// <summary>
        /// 이 마을 완료 화면을 보여 줄 예정이거나 보여 주는 중이다 (로비가 기다릴지 판단).
        /// VillageCompletionRecorded 가 VillageLeft 보다 먼저 오므로 이벤트 구독 순서와 무관하다.
        /// </summary>
        public bool WillShowFor(string villageId) =>
            villageId != null &&
            ((_pending.HasValue && _pending.Value.VillageId == villageId) || (IsShown && Model != null && Model.VillageId == villageId));

        private void Awake() => Attach();
        private void OnEnable() => Attach();
        private void OnDisable() => Detach();
        private void OnDestroy() => Detach();

        /// <summary>보드 화면 이벤트에 연결한다 (EditMode 테스트는 직접 부른다).</summary>
        public void Attach()
        {
            if (_subscribed) return;
            if (screen == null) screen = FindObjectOfType<BoardScreenController>();
            if (adPopups == null) adPopups = FindObjectOfType<AdPopupController>();
            if (screen == null) return;
            screen.VillageCompletionRecorded += OnCompletionRecorded;
            screen.VillageLeft += OnVillageLeft;
            _subscribed = true;
        }

        public void Detach()
        {
            if (!_subscribed) return;
            if (screen != null)
            {
                screen.VillageCompletionRecorded -= OnCompletionRecorded;
                screen.VillageLeft -= OnVillageLeft;
            }
            _subscribed = false;
        }

        private void OnCompletionRecorded(VillageCompletionResult r) => _pending = r;

        private void OnVillageLeft(string villageId)
        {
            if (!_pending.HasValue || _pending.Value.VillageId != villageId) return;
            var r = _pending.Value;
            _pending = null;
            Show(r);
        }

        /// <summary>완료 화면을 연다 (보통 VillageLeft 에서 자동). 마을 진행 서비스가 없으면 false.</summary>
        public bool Show(VillageCompletionResult result)
        {
            var progress = screen != null ? screen.VillageProgress : null;
            if (progress == null)
            {
                Debug.LogWarning("[CatMergeTown] 마을 진행 서비스가 없어 마을 완료 화면을 열지 못했다");
                return false;
            }
            AdRewardService rewards = adPopups != null && adPopups.EnsureRewards() ? adPopups.Rewards : null;
            if (Model != null) Model.DoubleRewardFinished -= OnDoubleFinished;
            Model = new VillageCompleteRewardModel(result, progress, rewards, screen.Gold, screen.Energy);
            Model.DoubleRewardFinished += OnDoubleFinished;

            BuildUi();
            _villageName.text = VillageName(result.VillageId);
            _root.gameObject.SetActive(true);
            RefreshUi();
            PlayCelebrate();
            return true;
        }

        /// <summary>
        /// QA 캡처·레이아웃 테스트용 (T-049): 보상 모델 없이 화면을 예시 문구로 연다. claimed = 2배를 이미 받은 모습.
        /// </summary>
        public void ShowLayoutPreview(string villageName, string goldLine, string energyLine, string doubleLabel, string remaining,
            string claimedLine)
        {
            BuildUi();
            bool claimed = !string.IsNullOrEmpty(claimedLine);
            _villageName.text = villageName ?? "";
            _goldText.text = goldLine ?? "";
            _energyText.text = energyLine ?? "";
            _doubleLabel.text = doubleLabel ?? "";
            _remainingText.text = remaining ?? "";
            _claimedText.text = claimedLine ?? "";
            _claimedText.gameObject.SetActive(claimed);
            _doubleButton.gameObject.SetActive(!claimed);
            _remainingText.gameObject.SetActive(!claimed);
            AdUi.SetSprite((Image)_doubleButton.targetGraphic, primaryButtonSprite, PrimaryFallback);
            _root.gameObject.SetActive(true);
        }

        /// <summary>보상 2배 광고 버튼.</summary>
        public void PressDouble()
        {
            if (Model == null || !Model.CanWatchDouble) return;
            Model.WatchDouble(o => Debug.Log($"[CatMergeTown] 보상 2배 광고 ({Model.VillageId}): {o}"));
            RefreshUi();
        }

        /// <summary>[확인] — 화면을 닫고 로비로 넘긴다. 광고 재생 중에는 닫지 않는다.</summary>
        public bool Confirm()
        {
            if (!IsShown || (Model != null && Model.IsWatching)) return false;
            _root.gameObject.SetActive(false);
            Closed?.Invoke(Model != null ? Model.VillageId : null);
            return true;
        }

        private void OnDoubleFinished(AdWatchOutcome outcome) => RefreshUi();

        private RectTransform _rays, _panel;
        private float _celebrateT = -1f;
        private int _burstsDone;

        /// <summary>축하 연출 시작: 패널이 튀어 들어오고, 제목·보상 줄이 차례로 톡톡, 빛줄기가 돌고, 반짝이가 세 번 터진다.</summary>
        public void PlayCelebrate()
        {
            _celebrateT = 0f;
            _burstsDone = 0;
            if (!UiTween.Live || _panel == null) return;
            UiTween.ScaleFromTo(_panel, 0.55f, 1f, 0.45f, UiTween.OutBack);
            UiTween.ScaleFromTo(_title.transform, 0.3f, 1f, 0.4f, UiTween.OutBack, 0.2f);
            UiTween.ScaleFromTo(_goldText.transform.parent, 0.2f, 1f, 0.35f, UiTween.OutBack, 0.45f);
            UiTween.ScaleFromTo(_energyText.transform.parent, 0.2f, 1f, 0.35f, UiTween.OutBack, 0.6f);
            if (_rays != null) UiTween.ScaleFromTo(_rays, 0.2f, 1f, 0.6f, UiTween.OutCubic);
            Haptics.Heavy();
        }

        /// <summary>빛줄기가 도는 빠르기 (도/초).</summary>
        public const float RaysSpin = 14f;

        private void Update()
        {
            if (!IsShown) return;
            RefreshUi(); // 남은 횟수·버튼 활성 (광고 재생 중 등)
            if (_rays != null) _rays.localEulerAngles = new Vector3(0f, 0f, -RaysSpin * Time.unscaledTime);
            if (_celebrateT < 0f || !UiTween.Live) return;
            _celebrateT += Time.unscaledDeltaTime;
            // 0.3초 · 0.7초 · 1.1초에 제목 둘레에서 반짝이
            while (_burstsDone < 3 && _celebrateT >= 0.3f + 0.4f * _burstsDone)
            {
                var c = new Vector3[4];
                _title.rectTransform.GetWorldCorners(c);
                var center = (c[0] + c[2]) * 0.5f;
                float w = c[2].x - c[0].x;
                var at = center + new Vector3((_burstsDone - 1) * w * 0.35f, 0f, 0f);
                UiFx.SparkleBurst(_root, at, 160f, _burstsDone == 1 ? Color.white : UiFx.SparkleGold, 22);
                _burstsDone++;
            }
            if (_burstsDone >= 3) _celebrateT = -1f;
        }

        /// <summary>보상·남은 횟수·버튼 상태를 다시 그린다.</summary>
        public void RefreshUi()
        {
            if (_root == null || Model == null) return;
            var m = Model;
            bool claimed = m.IsDoubleClaimed;
            _goldText.text = RewardLine("골드", m.TotalGold, m.ExtraGold, claimed);
            _energyText.text = RewardLine("에너지", m.TotalEnergy, m.ExtraEnergy, claimed);

            _claimedText.gameObject.SetActive(claimed);
            _claimedText.text = $"보상 {m.Multiplier}배를 받았어요!";

            _doubleButton.gameObject.SetActive(!claimed);
            _remainingText.gameObject.SetActive(!claimed);
            if (!claimed)
            {
                _doubleLabel.text = $"{(CatMergeTown.Economy.DevOffers.Skip ? "바로" : "광고 보고")} {m.Multiplier}배 받기\n(골드 +{m.ExtraGold}, 에너지 +{m.ExtraEnergy})";
                _remainingText.text = $"오늘 남은 횟수 {m.RemainingAds}/{m.DailyLimit}";
                AdUi.SetEnabled(_doubleButton, m.CanWatchDouble, primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
            }
            _confirmButton.interactable = !m.IsWatching;
        }

        private static string RewardLine(string label, int total, int extra, bool claimed) =>
            claimed && extra > 0 ? $"{label} {total}  (+{extra})" : $"{label} {total}";

        private string VillageName(string villageId)
        {
            var db = screen != null && screen.Board != null ? screen.Board.Database : null;
            var row = db != null ? db.GetVillage(villageId) : null;
            return row != null && !string.IsNullOrEmpty(row.Name) ? row.Name : villageId;
        }

        // ───────── UI 만들기 ─────────

        /// <summary>화면을 만든다 (한 번만).</summary>
        public void BuildUi()
        {
            if (_root != null) return;

            _root = AdUi.Stretch(RootName, transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();
            // 뒤쪽 탭을 막는 덮개 — 노치·홈 바 아래까지 화면 전체 (T-049). 패널·버튼은 안전 영역 안(_root 기준).
            var dim = AdUi.Stretch(DimName, _root);
            FullBleedRect.Attach(dim);
            CmtImage.CreateSolidImage(dim, new Color(0f, 0f, 0f, 0.6f));

            // 12-08 피드백 "완료 팝업을 더 예쁘게, 달성한 느낌" → 뒤에서 도는 빛줄기 + 금색 리본 제목 + 튀어 들어오는 연출 + 반짝이
            _rays = AdUi.Rect("Rays", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _rays.sizeDelta = new Vector2(1500f, 1500f);
            _rays.anchoredPosition = new Vector2(0f, 420f);
            var raysImg = CmtImage.CreateIconImage(_rays, UiFx.RaysSprite(), Color.clear);
            raysImg.color = new Color(1f, 0.9f, 0.55f, 0.55f);
            raysImg.raycastTarget = false;

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(860f, 1100f);
            AdUi.Image(panel, panelSprite, PanelFallback);
            _panel = panel;

            if (primaryButtonSprite != null)
            {
                var ribbon = AdUi.Rect("TitleRibbon", panel, new Vector2(-0.04f, 0.855f), new Vector2(1.04f, 0.975f));
                CmtImage.CreateSlicedImage(ribbon, primaryButtonSprite, new Color(1f, 0.82f, 0.35f)).raycastTarget = false; // 금색 리본
            }
            _title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.97f)), "마을 복구 완료!", 64, Color.white);
            _title.fontStyle = FontStyles.Bold;
            _title.outlineWidth = 0.22f;
            _title.outlineColor = new Color32(150, 80, 20, 255);
            _villageName = AdUi.Text(AdUi.Rect("VillageName", panel, new Vector2(0.05f, 0.79f), new Vector2(0.95f, 0.86f)), "", 40,
                new Color(0.35f, 0.25f, 0.2f));
            AdUi.Text(AdUi.Rect("RewardHeader", panel, new Vector2(0.05f, 0.71f), new Vector2(0.95f, 0.78f)), "스테이지 보상", 40,
                new Color(0.3f, 0.3f, 0.3f));

            // 단독 골드·에너지 아이콘 아트가 없으면 코드로 그린 코인·번개 (색 칸 플레이스홀더 대신)
            _goldText = RewardRow("GoldRow", panel, 0.60f, goldIcon != null ? goldIcon : CatMergeTown.Hud.TopHudView.CoinSprite(), new Color(1f, 0.8f, 0.2f));
            _energyText = RewardRow("EnergyRow", panel, 0.49f, energyIcon != null ? energyIcon : CatMergeTown.Hud.TopHudView.EnergySprite(), new Color(0.4f, 0.8f, 1f));

            _claimedText = AdUi.Text(AdUi.Rect("Claimed", panel, new Vector2(0.05f, 0.30f), new Vector2(0.95f, 0.42f)), "", 44, BonusColor);
            _claimedText.fontStyle = FontStyles.Bold;

            _doubleButton = AdUi.Button("DoubleRewardButton", panel, new Vector2(0.1f, 0.28f), new Vector2(0.9f, 0.43f),
                primaryButtonSprite, PrimaryFallback, "", 36, PressDouble, out _doubleLabel);
            _remainingText = AdUi.Text(AdUi.Rect("Remaining", panel, new Vector2(0.05f, 0.21f), new Vector2(0.95f, 0.27f)), "", 32,
                new Color(0.3f, 0.3f, 0.3f));

            _confirmButton = AdUi.Button("ConfirmButton", panel, new Vector2(0.25f, 0.05f), new Vector2(0.75f, 0.17f),
                secondaryButtonSprite, SecondaryFallback, "확인", 44, () => Confirm(), out _);

            _root.gameObject.SetActive(false);
        }

        private static TMP_Text RewardRow(string name, RectTransform panel, float yMin, Sprite icon, Color iconFallback)
        {
            var row = AdUi.Rect(name, panel, new Vector2(0.15f, yMin), new Vector2(0.85f, yMin + 0.09f));
            var iconRt = AdUi.Rect("Icon", row, new Vector2(0f, 0f), new Vector2(0.2f, 1f));
            var img = CmtImage.CreateIconImage(iconRt, icon, iconFallback); // 골드·에너지 아이콘 (단독 아트가 없으면 색 칸)
            img.raycastTarget = false;
            return AdUi.Text(AdUi.Rect("Text", row, new Vector2(0.22f, 0f), new Vector2(1f, 1f)), "", 52, Color.black, TextAnchor.MiddleLeft);
        }

        /// <summary>에디터 셋업이 UI 아트를 넣는다.</summary>
        public void SetArt(Sprite panel, Sprite primary, Sprite secondary, Sprite disabled, Sprite gold, Sprite energy)
        {
            panelSprite = panel;
            primaryButtonSprite = primary;
            secondaryButtonSprite = secondary;
            disabledButtonSprite = disabled;
            goldIcon = gold;
            energyIcon = energy;
        }
    }
}
