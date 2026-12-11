using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Hud;
using CatMergeTown.Orders;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Augments
{
    /// <summary>
    /// 증강 선택 화면 (T-016, 메커닉 §5·M7, 콘텐츠 §2-5·§2-6, 레벨 §2).
    /// - 카드 3장: 갈래 색 카드 틀(효율 초록·속도 파랑·수익 노랑) + effect_type 아이콘 + 이름 + 효과 문구(desc) + 영향받는 주문.
    ///   requires_gen 생산기가 아직 잠겼으면 "{생산기} 해금 후 적용" (마을 1 첫 증강의 A2·A4).
    /// - 리롤 버튼: 남은 횟수 표시, 0 이면 비활성 (AugmentService.RerollsLeft).
    /// - 입장 증강(entry)일 때 상단에 이 마을의 생산기(잠김 표시)와 대표 주문(villages.csv preview_orders) 미리보기.
    /// - 카드를 고르면 효과를 바로 적용(AugmentTriggerService.Choose)하고 획득 연출(GameConfig.augmentAcquireSec = 2.5초, 0.6초 뒤 탭하면 바로) 뒤 화면을 닫는다.
    ///   연이은 요청(복구율 기준 여러 개)은 연출이 끝난 뒤 다음 화면으로 연다.
    /// 캔버스 바로 아래(전체 화면)에 둔다. UI 는 처음 열 때 코드로 만든다 (프리팹에는 컴포넌트·아트 참조만 저장).
    /// BoardScreenController 를 연결하면 그 마을의 증강 요청을 받는다. 테스트는 Bind + HandleRequest 를 직접 부른다.
    /// </summary>
    [DisallowMultipleComponent]
    public class AugmentSelectionView : MonoBehaviour
    {
        public const string ScreenObjectName = "AugmentScreen";
        public const string PreviewObjectName = "EntryPreview";
        public const string AcquireFxObjectName = "AcquireFx";

        /// <summary>증강 화면 캔버스 순서: 섬 지도(LobbyScreenView 50)보다 위, 첫 복구 안내(85)보다 아래.</summary>
        public const int SortingOrder = 60;
        public const string DimObjectName = "Dim";

        /// <summary>카드 테두리(Outline) 두께 — 카드가 화면 가로 안에 들어가는지 볼 때 함께 센다.</summary>
        public static readonly Vector2 CardBorderDistance = new Vector2(6f, -6f);

        [Serializable]
        public struct KeyedSprite
        {
            public string key;
            public Sprite sprite;

            public KeyedSprite(string key, Sprite sprite)
            {
                this.key = key;
                this.sprite = sprite;
            }
        }

        [Tooltip("머지 보드 화면 연결 (마을의 증강 요청·서비스). 비우면 Bind 로 직접 연결")]
        [SerializeField] private BoardScreenController controller;

        [Header("갈래 색 (콘텐츠 §2-6: 효율 초록 · 속도 파랑 · 수익 노랑)")]
        [SerializeField] private Color efficiencyColor = new Color(0.42f, 0.78f, 0.38f);
        [SerializeField] private Color speedColor = new Color(0.36f, 0.6f, 0.95f);
        [SerializeField] private Color profitColor = new Color(1f, 0.8f, 0.2f);

        [Header("카드 틀 (T-040 card_효율·속도·수익) — 비어 있으면 갈래 색 단색")]
        [SerializeField] private Sprite efficiencyCard;
        [SerializeField] private Sprite speedCard;
        [SerializeField] private Sprite profitCard;

        [Tooltip("effect_type → 공용 아이콘 (T-040 aug_*)")]
        [SerializeField] private List<KeyedSprite> effectIcons = new List<KeyedSprite>();

        [Header("UI 아트 (T-038/T-039) — 비어 있으면 단색")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite slotSprite;
        [SerializeField] private Sprite primaryButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;

        [Header("획득 연출 (T-041/T-042)")]
        [SerializeField] private Sprite acquireGlowSprite;
        [Tooltip("GameAudioDirector 가 없을 때 낼 효과음의 Addressables 주소 (예: sfx_augment). 클립을 직접 참조하지 않는다 (T-054)")]
        [SerializeField] private string acquireSfxKey;

        private static readonly Color PanelFallback = new Color(1f, 0.97f, 0.9f);
        private static readonly Color PrimaryFallback = new Color(1f, 0.8f, 0.3f);
        private static readonly Color LockNoteColor = new Color(0.85f, 0.35f, 0.1f);
        private static readonly Color SubTextColor = new Color(0.3f, 0.3f, 0.3f);

        // 연결
        private GameDatabase _db;
        private OrderService _orders;
        private AugmentService _augments;
        private AugmentTriggerService _triggers;
        private IRandomSource _random;
        private bool _subscribedController;

        // 상태
        private AugmentRequest _request;
        private readonly List<AugmentCardInfo> _cards = new List<AugmentCardInfo>();
        private bool _playing;

        // 실수 방지 (플레이테스트: 보드를 탭하던 손가락에 카드가 바로 골라짐)
        // - 화면이 열린 뒤 OpenGuardSec 동안은 카드 탭을 무시
        // - 12-03: 카드 한 번 탭 = 바로 확정 (예전엔 첫 탭 선택·두 번째 탭 확정이라 답답하다는 피드백)
        public const float OpenGuardSec = 0.5f;
        public const float SelectedScale = 1.07f;
        private float _openedAt = -10f;
        private int _selectedCard = -1;

        /// <summary>지금 선택(확대)된 카드 순서 (-1 = 없음).</summary>
        public int SelectedCard => _selectedCard;
        private float _fxLeft;
        private float _fxTotal;
        private string _acquiredId;

        // UI
        private RectTransform _root;
        private RectTransform _panel;
        private TMP_Text _title;
        private RectTransform _preview;
        private RectTransform _previewGens;
        private RectTransform _previewOrders;
        private TMP_Text _previewGenLabel;
        private RectTransform _cardArea;
        private readonly List<CardView> _cardViews = new List<CardView>();
        private Button _reroll;
        private TMP_Text _rerollLabel;
        private TMP_Text _guide;
        private RectTransform _fx;
        private Image _fxGlow;
        private RectTransform _fxCard;
        private Image _fxFrame;
        private Image _fxIcon;
        private TMP_Text _fxName, _fxDesc;
        private AudioSource _audio;

        /// <summary>카드 1장의 UI 참조 (테스트에서 읽는다).</summary>
        public sealed class CardView
        {
            public RectTransform Root;
            public Button Button;
            public Outline Border;
            public Image Frame;
            public Image Icon;
            public TMP_Text Name;
            public TMP_Text Desc;
            public TMP_Text Orders;
            public TMP_Text LockNote;
            public string AugId;
            public AugmentBranch Branch;
        }

        // ───────── 공개 상태 ─────────

        public BoardScreenController Controller
        {
            get => controller;
            set
            {
                if (controller == value) return;
                UnsubscribeController();
                controller = value;
                if (isActiveAndEnabled) SubscribeController();
            }
        }

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public bool IsPlayingAcquire => _playing;
        public bool IsPreviewVisible => _preview != null && _preview.gameObject.activeInHierarchy;
        public AugmentRequest CurrentRequest => _request;
        public IReadOnlyList<AugmentCardInfo> Cards => _cards;
        public IReadOnlyList<CardView> CardViews => _cardViews;
        public Button RerollButton => _reroll;
        public TMP_Text RerollLabel => _rerollLabel;
        public RectTransform PreviewRoot => _preview;
        public RectTransform AcquireFx => _fx;
        public string AcquiredAugId => _acquiredId;

        /// <summary>지금 보여 주는 입장 미리보기 (입장 증강이 아니면 null).</summary>
        public EntryPreviewInfo Preview { get; private set; }

        /// <summary>미리보기 생산기 칸 (GeneratorPreviewInfo 순서): 아이콘·이름·잠김 문구.</summary>
        public readonly List<(Image icon, TMP_Text name, TMP_Text lockText)> PreviewGeneratorViews = new List<(Image, TMP_Text, TMP_Text)>();

        /// <summary>미리보기 대표 주문 줄 (OrderPreviewInfo 순서).</summary>
        public readonly List<TMP_Text> PreviewOrderViews = new List<TMP_Text>();

        /// <summary>획득 연출이 끝나 화면이 닫혔다 (고른 aug_id).</summary>
        public event Action<string> Closed;

        /// <summary>요청 1건의 화면을 열었다 (카드를 채운 뒤). 튜토리얼·입장 안내(T-025)가 SetGuide 로 문구를 넣는다.</summary>
        public event Action<AugmentRequest> Opened;

        /// <summary>카드 아래 안내 문구 (T-025 튜토리얼·입장 안내). 없으면 숨김.</summary>
        public TMP_Text GuideText => _guide;

        public string ShownGuide => _guide != null && _guide.gameObject.activeSelf ? _guide.text : "";

        /// <summary>안내 문구를 넣는다 (빈 문자열·null = 숨김). 화면이 새 요청으로 열릴 때마다 지워진다.</summary>
        public void SetGuide(string text)
        {
            BuildUi();
            bool show = !string.IsNullOrEmpty(text);
            _guide.text = show ? text : "";
            _guide.gameObject.SetActive(show);
            ApplyPanelLayout();
        }

        /// <summary>
        /// 팝업 크기: 화면 전체 높이였던 것을 내용에 맞게 줄인다 (플레이테스트: 세로가 너무 길다 → 절반 정도).
        /// 뒤에는 항상 어두운 덮개(Dim). 입장 미리보기가 있을 때만 더 길게.
        /// </summary>
        private void ApplyPanelLayout()
        {
            if (_panel == null) return;
            bool preview = _preview != null && _preview.gameObject.activeSelf;
            bool guide = _guide != null && _guide.gameObject.activeSelf;
            float h = preview ? 0.8f : guide ? 0.56f : 0.5f;
            _panel.anchorMin = new Vector2(0.03f, 0.5f - h * 0.5f);
            _panel.anchorMax = new Vector2(0.97f, 0.5f + h * 0.5f);
            _panel.offsetMin = _panel.offsetMax = Vector2.zero;
            if (preview)
            {
                SetAnchors(_title.rectTransform, 0.05f, 0.93f, 0.95f, 0.99f);
                SetAnchors((RectTransform)_reroll.transform, 0.28f, 0.03f, 0.72f, 0.1f);
                SetAnchors(_guide.rectTransform, 0.04f, 0.11f, 0.96f, 0.21f);
                SetAnchors(_cardArea, 0.02f, guide ? 0.22f : 0.13f, 0.98f, 0.64f);
            }
            else
            {
                SetAnchors(_title.rectTransform, 0.05f, 0.88f, 0.95f, 0.98f);
                SetAnchors((RectTransform)_reroll.transform, 0.28f, 0.03f, 0.72f, 0.14f);
                SetAnchors(_guide.rectTransform, 0.04f, 0.15f, 0.96f, 0.28f);
                SetAnchors(_cardArea, 0.02f, guide ? 0.29f : 0.17f, 0.98f, 0.87f);
            }
        }

        private static void SetAnchors(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public Color GetBranchColor(AugmentBranch branch)
        {
            switch (branch)
            {
                case AugmentBranch.Speed: return speedColor;
                case AugmentBranch.Profit: return profitColor;
                default: return efficiencyColor;
            }
        }

        public Sprite GetCardSprite(AugmentBranch branch)
        {
            switch (branch)
            {
                case AugmentBranch.Speed: return speedCard;
                case AugmentBranch.Profit: return profitCard;
                default: return efficiencyCard;
            }
        }

        public Sprite GetEffectIcon(string effectType) => Find(effectIcons, effectType);
        /// <summary>생산기 아이콘 = IconService (generators.csv sprite 칸). 아이콘 서비스가 없으면 null.</summary>
        public Sprite GetGeneratorIcon(string genId) => _db?.Icons?.GetGeneratorIcon(genId);

        private static Sprite Find(List<KeyedSprite> list, string key)
        {
            if (list == null || key == null) return null;
            foreach (var k in list)
                if (k.key == key)
                    return k.sprite;
            return null;
        }

        // ───────── 에디터 셋업이 아트를 넣는다 ─────────

        public void SetCardArt(Sprite efficiency, Sprite speed, Sprite profit)
        {
            efficiencyCard = efficiency;
            speedCard = speed;
            profitCard = profit;
        }

        public void SetIcons(List<KeyedSprite> effects)
        {
            effectIcons = effects ?? new List<KeyedSprite>();
        }

        public void SetUiArt(Sprite panel, Sprite slot, Sprite primary, Sprite disabled, Sprite glow, string sfxKey)
        {
            panelSprite = panel;
            slotSprite = slot;
            primaryButtonSprite = primary;
            disabledButtonSprite = disabled;
            acquireGlowSprite = glow;
            acquireSfxKey = sfxKey;
        }

        public string AcquireSfxKey => acquireSfxKey;

        // ───────── 연결 ─────────

        private void OnEnable() => SubscribeController();

        private void OnDisable() => UnsubscribeController();

        private void SubscribeController()
        {
            if (_subscribedController || controller == null) return;
            controller.AugmentSelectionRequested += OnControllerRequest;
            _subscribedController = true;
            // 늦게 붙은 경우: 이미 대기 중인 요청(입장 증강·저장 복원)을 연다.
            controller.RefreshAugmentBoardBlock();
            if (!controller.IsAugmentScreenHeld && controller.AugmentTriggers != null &&
                controller.AugmentTriggers.TryGetCurrent(out var pending))
                OnControllerRequest(pending);
        }

        private void UnsubscribeController()
        {
            if (!_subscribedController) return;
            if (controller != null) controller.AugmentSelectionRequested -= OnControllerRequest;
            _subscribedController = false;
        }

        private void OnControllerRequest(AugmentRequest request)
        {
            if (controller == null) return;
            RebindIfVillageChanged();
            HandleRequest(request);
        }

        /// <summary>마을이 바뀌었으면 새 마을 서비스로 다시 연결한다 (12-06: 장착 교체 화면도 지금 마을 서비스를 써야 한다).</summary>
        private void RebindIfVillageChanged()
        {
            if (controller == null || ReferenceEquals(_triggers, controller.AugmentTriggers)) return;
            int seed = controller.RandomSeed;
            Bind(controller.Board != null ? controller.Board.Database : null, controller.Orders, controller.Augments,
                controller.AugmentTriggers, seed != 0 ? new SeededRandom(unchecked(seed + 2)) : new SeededRandom());
        }

        /// <summary>마을 1개의 서비스를 연결한다. 열려 있던 화면은 닫는다 (요청을 열지는 않는다 — HandleRequest).</summary>
        public void Bind(GameDatabase db, OrderService orders, AugmentService augments, AugmentTriggerService triggers,
            IRandomSource random)
        {
            _db = db;
            _orders = orders;
            _augments = augments;
            _triggers = triggers;
            _random = random ?? new SeededRandom();
            _playing = false;
            _cards.Clear();
            Hide();
        }

        /// <summary>
        /// 증강 선택 요청을 받는다 (AugmentTriggerService.RequestOpened / BoardScreenController.AugmentSelectionRequested).
        /// 획득 연출 중이면 연출이 끝난 뒤 연다.
        /// </summary>
        public void HandleRequest(AugmentRequest request)
        {
            if (_playing) return; // 연출 끝에 TryGetCurrent 로 다시 연다
            Show(request);
        }

        private void Show(AugmentRequest request)
        {
            if (_triggers == null || _db == null) return;
            var candidates = _triggers.OpenCurrent(_random);
            if (candidates.Count == 0)
            {
                // 후보가 없어 건너뛰었다 → 다음 요청은 RequestOpened 로 이미 열렸을 수 있다.
                if (!_triggers.HasPendingRequest) Hide();
                return;
            }
            _request = request;
            _swapId = null;
            BuildUi();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _fx.gameObject.SetActive(false);
            _panel.gameObject.SetActive(true);
            _title.text = TitleText;
            SetForcedPick(-1);

            Preview = request.IsEntry ? AugmentScreenModel.BuildEntryPreview(_db, request.VillageId, _orders?.Progress) : null;
            FillPreview(Preview);
            SetGuide(null);
            FillCards(candidates);
            RefreshReroll();
            _openedAt = Time.unscaledTime;
            Opened?.Invoke(request);
        }

        private void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        // ───────── 버튼 ─────────

        /// <summary>
        /// 카드 버튼 탭: 열린 직후(OpenGuardSec)는 무시, 그 뒤엔 한 번 탭으로 바로 확정(ChooseCard) — 12-03.
        /// </summary>
        public AugmentSelectResult TapCard(int index)
        {
            if (_playing || index < 0 || index >= _cards.Count) return AugmentSelectResult.NoRequest;
            if (UiTween.Live && Time.unscaledTime - _openedAt < OpenGuardSec) return AugmentSelectResult.NoRequest;
            if (IsSwapping) return SwapWith(index) ? AugmentSelectResult.Selected : AugmentSelectResult.NotCandidate;
            if (_forcedPick >= 0 && index != _forcedPick) return AugmentSelectResult.NoRequest; // 튜토리얼: 반짝이는 카드만
            HighlightCard(index);
            return ChooseCard(index);
        }

        // ───────── 장착 칸 교체 (12-06: 증강은 영구 보유, 장착 3칸) ─────────

        private string _swapId;

        /// <summary>새 증강을 얻었는데 장착 칸이 꽉 차 "뺄 증강 고르기" 화면이 떠 있다. 카드 = 장착 중인 증강.</summary>
        public bool IsSwapping => _swapId != null && IsOpen;

        /// <summary>교체를 기다리는 새 증강 ID (없으면 null).</summary>
        public string SwapAugId => _swapId;

        public void ShowSwap(string newId)
        {
            RebindIfVillageChanged();
            var row = _db?.GetAugment(newId);
            _swapId = newId;
            BuildUi();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _fx.gameObject.SetActive(false);
            _panel.gameObject.SetActive(true);
            _title.text = "장착 칸이 가득 찼어요";
            Preview = null;
            FillPreview(null);
            SetGuide($"'{(row != null ? row.Name : newId)}'와 바꿀 카드를 누르세요. 빼낸 카드도 계속 가지고 있어요.");
            FillCards(_augments.Equipped);
            _rerollLabel.text = "새 카드는 보관만 하기";
            AdUi.SetEnabled(_reroll, true, primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
            _openedAt = Time.unscaledTime;
        }

        /// <summary>장착 중인 index 번째 증강을 빼고 새 증강을 낀다.</summary>
        public bool SwapWith(int index)
        {
            if (!IsSwapping || _augments == null || index < 0 || index >= _cards.Count) return false;
            bool ok = _augments.Equip(_swapId, _cards[index].AugId);
            FinishSwap();
            return ok;
        }

        /// <summary>새 증강은 장착하지 않고 보관만 한다.</summary>
        public void KeepInBag()
        {
            if (IsSwapping) FinishSwap();
        }

        private void FinishSwap()
        {
            string id = _swapId;
            _swapId = null;
            SetGuide(null);
            Hide();
            Closed?.Invoke(id);
            if (_triggers != null && _triggers.TryGetCurrent(out var next)) Show(next);
        }

        /// <summary>고른 카드를 살짝 키워 보여 준다 (획득 연출 직전).</summary>
        private void HighlightCard(int index)
        {
            _selectedCard = index;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                var t = _cardViews[i].Root;
                float target = i == index ? SelectedScale : 1f;
                if (UiTween.Live) UiTween.ScaleTo(t, target, 0.15f, UiTween.OutBack);
                else t.localScale = new Vector3(target, target, 1f);
            }
            Haptics.Light();
        }

        /// <summary>카드 고르기 (index = 표시 순서). 효과를 바로 적용하고 획득 연출을 시작한다.</summary>
        public AugmentSelectResult ChooseCard(int index)
        {
            if (_playing || _triggers == null || index < 0 || index >= _cards.Count) return AugmentSelectResult.NoRequest;
            string id = _cards[index].AugId;
            _playing = true; // Choose 가 다음 요청을 바로 보내도 연출 뒤로 미룬다
            var result = _triggers.Choose(id);
            if (result != AugmentSelectResult.Selected)
            {
                _playing = false;
                Debug.LogWarning($"[CatMergeTown] 증강 {id} 선택 실패: {result}");
                return result;
            }
            StartAcquire(_cards[index]);
            return result;
        }

        /// <summary>
        /// 리롤. 무료 횟수가 남았으면 그것을 쓰고, 다 썼으면 다이아(GameConfig.diamondRerollCost)로 한다 (12-08 다이아 소모처).
        /// 후보 3장을 다시 그린다.
        /// </summary>
        public bool Reroll()
        {
            if (IsSwapping) { KeepInBag(); return true; } // 교체 화면에서는 [보관만 하기]
            if (_playing || _triggers == null || !IsOpen) return false;
            bool paid = _augments != null && _augments.RerollsLeft <= 0;
            int cost = RerollDiamondCost;
            if (paid && !Diamonds.CanAfford(cost)) return false;
            if (!_triggers.TryReroll(_random, out var candidates, paid)) return false;
            if (paid) Diamonds.TrySpend(cost);
            FillCards(candidates);
            RefreshReroll();
            return true;
        }

        /// <summary>무료 리롤을 다 쓴 뒤 리롤 1번 다이아.</summary>
        public int RerollDiamondCost => _db != null && _db.Config != null ? _db.Config.diamondRerollCost : 2;

        private void RefreshReroll()
        {
            if (_reroll != null) _reroll.gameObject.SetActive(_forcedPick < 0 || IsSwapping); // 튜토리얼 첫 화면엔 리롤 없음
            int left = _augments != null ? _augments.RerollsLeft : 0;
            bool can = left > 0 || Diamonds.CanAfford(RerollDiamondCost);
            _rerollLabel.text = left > 0 ? $"리롤 (남은 {left}회)" : $"리롤 ({CatMergeTown.Hud.CurrencyIcons.DiamondAmount(RerollDiamondCost)})";
            AdUi.SetEnabled(_reroll, can && !_playing, primaryButtonSprite, disabledButtonSprite, PrimaryFallback);
        }

        // ───────── 튜토리얼 첫 카드: 하나를 고르게 유도 (12-08 피드백) ─────────

        /// <summary>화면 제목 (12-08: "증강" 이 게임 분위기와 안 맞아 "행운 카드" 로).</summary>
        public const string TitleText = "행운 카드 고르기";

        private int _forcedPick = -1;
        private RectTransform _forceFinger;

        /// <summary>튜토리얼로 고르게 유도하는 카드 (없으면 -1).</summary>
        public int ForcedPick => _forcedPick;

        /// <summary>
        /// 첫 튜토리얼 카드 화면: index 카드만 반짝이며 손가락이 가리키고, 다른 카드는 흐리게 막는다. 리롤 버튼도 숨긴다.
        /// -1 이면 원래대로. 새 요청으로 화면이 열릴 때마다 풀린다.
        /// </summary>
        public void SetForcedPick(int index)
        {
            BuildUi();
            _forcedPick = index >= 0 && index < _cards.Count ? index : -1;
            for (int i = 0; i < _cardViews.Count; i++)
            {
                var cv = _cardViews[i];
                bool forced = _forcedPick >= 0;
                bool on = !forced || i == _forcedPick;
                var g = cv.Root.GetComponent<CanvasGroup>();
                if (g == null) g = cv.Root.gameObject.AddComponent<CanvasGroup>();
                g.alpha = on ? 1f : 0.4f;
                cv.Button.interactable = on && !_playing;
                if (forced && i == _forcedPick) UiTween.PulseLoop(cv.Root, 0.06f, 0.8f);
                else if (UiTween.IsLooping(cv.Root)) UiTween.StopLoop(cv.Root);
            }
            if (_forceFinger == null)
            {
                _forceFinger = AdUi.Rect("ForceFinger", _panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                _forceFinger.sizeDelta = new Vector2(90f, 90f);
                var arrow = AdUi.Text(_forceFinger, "▼", 80, new Color(1f, 0.55f, 0.2f));
                arrow.raycastTarget = false;
            }
            _forceFinger.gameObject.SetActive(_forcedPick >= 0);
            if (_forcedPick >= 0)
            {
                var card = _cardViews[_forcedPick].Root;
                _forceFinger.SetParent(card, false);
                _forceFinger.anchorMin = _forceFinger.anchorMax = new Vector2(0.5f, 1f);
                _forceFinger.pivot = new Vector2(0.5f, 0f);
                _forceFinger.anchoredPosition = new Vector2(0f, 6f);
                if (UiTween.Live) UiTween.PulseLoop(_forceFinger, 0.15f, 0.6f);
            }
            RefreshReroll();
        }

        // ───────── 획득 연출 ─────────

        private void StartAcquire(AugmentCardInfo card)
        {
            _acquiredId = card.AugId;
            float sec = _db != null && _db.Config != null ? Mathf.Max(0f, _db.Config.augmentAcquireSec) : 1f;
            _fxTotal = sec;
            _fxLeft = sec;
            foreach (var cv in _cardViews) cv.Button.interactable = false;
            RefreshReroll();

            _panel.gameObject.SetActive(false);
            _fx.gameObject.SetActive(true);
            _fx.SetAsLastSibling();
            SetFrame(_fxFrame, card.Branch);
            CmtImage.ApplyIcon(_fxIcon, GetEffectIcon(card.EffectType));
            _fxName.text = $"{card.Name}\n획득!";
            if (_fxDesc != null) _fxDesc.text = card.Desc;
            ApplyFxAnimation(0f);

            // 증강 선택 효과음 (T-026): 씬에 GameAudioDirector 가 있으면 그쪽에서 1회 낸다 (버튼음과 겹치지 않게).
            bool routed = CatMergeTown.Audio.GameAudio.Play(CatMergeTown.Audio.SfxEvent.AugmentSelect);
            var acquireSfx = !routed && Application.isPlaying
                ? CatMergeTown.AssetLoading.AddressableAssetStore.Find<AudioClip>(acquireSfxKey)
                : null;
            if (acquireSfx != null && !CatMergeTown.Audio.SoundSettings.Current.Muted)
            {
                if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
                _audio.PlayOneShot(acquireSfx);
            }
            if (sec <= 0f) Tick(0f);
        }

        private void ApplyFxAnimation(float t)
        {
            float pop = 1f + 0.15f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            _fxCard.localScale = new Vector3(pop, pop, 1f);
            if (_fxGlow != null)
            {
                _fxGlow.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f * t);
                var c = _fxGlow.color;
                c.a = 1f - 0.5f * t;
                _fxGlow.color = c;
            }
        }

        /// <summary>획득 연출이 시작되고 이 시간(초)이 지나야 탭으로 닫힌다 (고르던 손가락에 바로 닫히지 않게).</summary>
        public const float AcquireTapGuardSec = 0.6f;

        /// <summary>획득 연출 중 탭: AcquireTapGuardSec 이 지났으면 바로 닫는다. 닫았으면 true.</summary>
        public bool TapAcquire()
        {
            if (!_playing || _fxTotal - _fxLeft < AcquireTapGuardSec) return false;
            Tick(_fxLeft);
            return true;
        }

        /// <summary>연출 시간을 흘린다 (Update 에서 unscaled 시간, 테스트에서는 직접).</summary>
        public void Tick(float deltaSec)
        {
            if (!_playing) return;
            _fxLeft -= Mathf.Max(0f, deltaSec);
            ApplyFxAnimation(_fxTotal > 0f ? 1f - Mathf.Max(0f, _fxLeft) / _fxTotal : 1f);
            if (_fxLeft > 0f) return;

            _playing = false;
            string id = _acquiredId;
            // 12-06: 장착 칸이 꽉 차 보관만 됐으면 뺄 증강을 고르게 한다
            if (_augments != null && id != null && !_augments.IsEquipped(id) && _augments.EquippedIds.Count > 0)
            {
                ShowSwap(id);
                return;
            }
            Hide();
            Closed?.Invoke(id);
            // 연출 중에 쌓인 다음 요청 (한 번에 여러 기준을 넘긴 경우)
            if (_triggers != null && _triggers.TryGetCurrent(out var next)) Show(next);
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        // ───────── 채우기 ─────────

        private void FillCards(List<AugmentRow> candidates)
        {
            _selectedCard = -1;
            _cards.Clear();
            _cards.AddRange(AugmentScreenModel.BuildCards(_db, _triggers.VillageId, candidates, _orders?.Progress));
            EnsureCardViews(_cards.Count);
            for (int i = 0; i < _cardViews.Count; i++)
            {
                var cv = _cardViews[i];
                bool on = i < _cards.Count;
                cv.Root.gameObject.SetActive(on);
                if (!on) continue;
                var c = _cards[i];
                cv.AugId = c.AugId;
                cv.Branch = c.Branch;
                cv.Button.interactable = true;
                cv.Border.effectColor = GetBranchColor(c.Branch);
                SetFrame(cv.Frame, c.Branch);
                CmtImage.ApplyIcon(cv.Icon, GetEffectIcon(c.EffectType));
                cv.Name.text = c.Name;
                cv.Desc.text = c.Desc;
                cv.Orders.text = c.AffectedOrdersText;
                // 12-06: 증강은 체인 기준(모든 주문) — 모두 같은 "모든 주문" 이라 안 보인다. 주문 제한이 있는 증강만 보인다.
                cv.Orders.gameObject.SetActive(!c.AllOrders);
                cv.LockNote.text = c.LockNote;
                cv.LockNote.gameObject.SetActive(false); // 12-08 피드백: "공구 상자 해금 후 적용" 은 헷갈려서 화면에서 뺀다 (모델에는 남김)
                cv.Root.localScale = Vector3.one;
            }
            LayoutCards();
        }

        private void SetFrame(Image frame, AugmentBranch branch)
        {
            // 증강 카드 틀(card_*)은 9-slice 가 아니라 비율 고정 그림 → Simple + Preserve Aspect (규격표 §3)
            CmtImage.ApplyIcon(frame, GetCardSprite(branch), GetBranchColor(branch));
        }

        private void FillPreview(EntryPreviewInfo info)
        {
            bool show = info != null;
            _preview.gameObject.SetActive(show);
            ApplyPanelLayout();
            PreviewGeneratorViews.Clear();
            PreviewOrderViews.Clear();
            Clear(_previewGens);
            Clear(_previewOrders);
            if (!show) return;

            _previewGenLabel.text = "이 마을의 생산기";
            int n = Mathf.Max(1, info.Generators.Count);
            for (int i = 0; i < info.Generators.Count; i++)
            {
                var g = info.Generators[i];
                var slot = AdUi.Rect("Gen_" + g.GenId, _previewGens, new Vector2((float)i / n, 0f), new Vector2((float)(i + 1) / n, 1f));
                var slotRt = AdUi.Rect("Slot", slot, new Vector2(0.15f, 0.42f), new Vector2(0.85f, 1f));
                var bg = CmtImage.CreateSlicedImage(slotRt, slotSprite, new Color(1f, 1f, 1f, 0.6f)); // ui_slot = 9-slice 틀 (규격표 §3)
                var iconRt = AdUi.Rect("Icon", bg.rectTransform, new Vector2(0.1f, 0.1f), new Vector2(0.9f, 0.9f));
                var icon = CmtImage.CreateIconImage(iconRt, GetGeneratorIcon(g.GenId), new Color(0.7f, 0.7f, 0.7f));
                if (g.Locked) icon.color = new Color(0.35f, 0.35f, 0.35f, 1f); // 잠김: 어둡게
                var name = AdUi.Text(AdUi.Rect("Name", slot, new Vector2(0f, 0.2f), new Vector2(1f, 0.42f)), g.Name, 30, Color.black);
                var lockText = AdUi.Text(AdUi.Rect("Lock", slot, new Vector2(0f, 0f), new Vector2(1f, 0.2f)), g.LockText, 24, LockNoteColor);
                lockText.gameObject.SetActive(g.Locked);
                PreviewGeneratorViews.Add((icon, name, lockText));
            }

            int m = Mathf.Max(1, info.Orders.Count);
            for (int i = 0; i < info.Orders.Count; i++)
            {
                var o = info.Orders[i];
                float top = 1f - (float)i / m, bottom = 1f - (float)(i + 1) / m;
                var row = AdUi.Rect("Order_" + o.OrderNo, _previewOrders, new Vector2(0f, bottom), new Vector2(1f, top));
                AdUi.Image(row, slotSprite, new Color(1f, 1f, 1f, 0.6f)).raycastTarget = false;
                var t = AdUi.Text(AdUi.Stretch("Text", row), $"주문 {o.OrderNo}\n{o.ReqText}", 28, Color.black);
                PreviewOrderViews.Add(t);
            }
        }

        private static void Clear(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void LayoutCards()
        {
            int n = Mathf.Max(1, _cards.Count);
            for (int i = 0; i < _cardViews.Count; i++)
            {
                var rt = _cardViews[i].Root;
                rt.anchorMin = new Vector2((float)i / n + 0.01f, 0f);
                rt.anchorMax = new Vector2((float)(i + 1) / n - 0.01f, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
        }

        // ───────── UI 만들기 ─────────

        /// <summary>화면을 만든다 (한 번만).</summary>
        public void BuildUi()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(ScreenObjectName, transform);
            // 12-08 피드백: 섬 지도(로비 캔버스 50) 위에서도 증강 3택1 이 보이도록 자체 캔버스로 그 위에 그린다
            var cv = _root.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = SortingOrder;
            var parentCanvas = transform.GetComponentInParent<Canvas>();
            if (parentCanvas != null) cv.additionalShaderChannels = parentCanvas.rootCanvas.additionalShaderChannels; // 글자 외곽선 채널
            _root.gameObject.AddComponent<GraphicRaycaster>();
            // 뒤쪽(보드) 탭을 막는 덮개 — 노치·홈 바 아래까지 화면 전체 (T-049). 패널·카드는 안전 영역 안(_root 기준).
            var dim = AdUi.Stretch(DimObjectName, _root);
            FullBleedRect.Attach(dim);
            CmtImage.CreateSolidImage(dim, new Color(0f, 0f, 0f, 0.6f));

            _panel = AdUi.Rect("Panel", _root, new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.95f));
            AdUi.Image(_panel, panelSprite, PanelFallback);
            _title = AdUi.Text(AdUi.Rect("Title", _panel, new Vector2(0.05f, 0.915f), new Vector2(0.95f, 0.995f)), TitleText, 72, new Color(0.45f, 0.22f, 0.08f)); // 12-08: 제목 크게
            _title.fontStyle = FontStyles.Bold;

            // 입장 미리보기 (상단)
            _preview = AdUi.Rect(PreviewObjectName, _panel, new Vector2(0.03f, 0.66f), new Vector2(0.97f, 0.92f));
            CmtImage.CreateSolidImage(_preview, new Color(1f, 1f, 1f, 0.35f)).raycastTarget = false; // 미리보기 구역 옅은 바탕
            _previewGenLabel = AdUi.Text(AdUi.Rect("GenLabel", _preview, new Vector2(0.02f, 0.84f), new Vector2(0.5f, 0.99f)), "", 32, SubTextColor);
            _previewGenLabel.fontStyle = FontStyles.Bold;
            _previewGens = AdUi.Rect("Generators", _preview, new Vector2(0.02f, 0.03f), new Vector2(0.5f, 0.82f));
            var orderLabel = AdUi.Text(AdUi.Rect("OrderLabel", _preview, new Vector2(0.52f, 0.84f), new Vector2(0.98f, 0.99f)), "대표 주문", 32, SubTextColor);
            orderLabel.fontStyle = FontStyles.Bold;
            _previewOrders = AdUi.Rect("Orders", _preview, new Vector2(0.54f, 0.05f), new Vector2(0.98f, 0.82f));

            // 카드 영역
            _cardArea = AdUi.Rect("Cards", _panel, new Vector2(0.02f, 0.13f), new Vector2(0.98f, 0.64f));

            // 리롤
            _reroll = AdUi.Button("RerollButton", _panel, new Vector2(0.28f, 0.03f), new Vector2(0.72f, 0.1f),
                primaryButtonSprite, PrimaryFallback, "리롤", 38, () => Reroll(), out _rerollLabel);

            // 안내 문구 (T-025): 카드와 리롤 버튼 사이. 켜면 카드 영역이 위로 줄어든다 (SetGuide).
            _guide = AdUi.Text(AdUi.Rect("Guide", _panel, new Vector2(0.04f, 0.11f), new Vector2(0.96f, 0.21f)), "", 30, Color.black);
            _guide.fontStyle = FontStyles.Bold;
            CmtText.Fit(_guide, TextSlots.AugmentGuide);
            _guide.raycastTarget = false;
            _guide.gameObject.SetActive(false);

            // 획득 연출
            _fx = AdUi.Stretch(AcquireFxObjectName, _root);
            var glowRt = AdUi.Rect("Glow", _fx, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f));
            glowRt.sizeDelta = new Vector2(900f, 900f);
            _fxGlow = CmtImage.CreateIconImage(glowRt, acquireGlowSprite, new Color(1f, 1f, 0.8f, 0.5f));
            _fxGlow.raycastTarget = false;
            _fxCard = AdUi.Rect("Card", _fx, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f));
            _fxCard.sizeDelta = new Vector2(560f, 560f);
            _fxFrame = CmtImage.CreateIconImage(AdUi.Stretch("Frame", _fxCard)); // 카드 틀: StartAcquire 에서 채운다
            _fxIcon = CmtImage.CreateIconImage(AdUi.Rect("Icon", _fxCard, new Vector2(0.3f, 0.4f), new Vector2(0.7f, 0.72f)));
            _fxName = AdUi.Text(AdUi.Rect("Name", _fx, new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.32f)), "", 60, Color.white);
            _fxName.fontStyle = FontStyles.Bold;
            // 12-08: 무엇을 얻었는지 읽을 수 있게 효과 설명 한 줄 + 탭하면 닫기
            _fxDesc = AdUi.Text(AdUi.Rect("Desc", _fx, new Vector2(0.08f, 0.13f), new Vector2(0.92f, 0.2f)), "", 40, new Color(1f, 0.95f, 0.8f));
            _fxDesc.raycastTarget = false;
            var fxTap = _fx.gameObject.AddComponent<Button>();
            fxTap.transition = Selectable.Transition.None;
            fxTap.targetGraphic = CmtImage.CreateSolidImage(_fx, new Color(0f, 0f, 0f, 0.55f)); // 뒤를 어둡게 + 탭 받기
            fxTap.onClick.AddListener(() => TapAcquire());
            _fx.gameObject.SetActive(false);

            _root.gameObject.SetActive(false);
        }

        private void EnsureCardViews(int count)
        {
            while (_cardViews.Count < count) _cardViews.Add(CreateCard(_cardViews.Count));
        }

        // 카드 틀 그림(512 정사각, 가운데 세로 카드) 안쪽 칸 위치 — 위 창 = 아이콘, 아래 칸 = 이름.
        private CardView CreateCard(int index)
        {
            var cv = new CardView();
            cv.Root = AdUi.Rect("Card" + index, _cardArea, Vector2.zero, Vector2.one);
            var bg = CmtImage.CreateSlicedImage(cv.Root, slotSprite, new Color(1f, 1f, 1f, 0.85f)); // 카드 바탕 = 증강 슬롯 틀 (ui_slot)
            cv.Border = cv.Root.gameObject.AddComponent<Outline>();
            cv.Border.effectDistance = CardBorderDistance;
            cv.Button = cv.Root.gameObject.AddComponent<Button>();
            cv.Button.targetGraphic = bg;
            int i = index;
            cv.Button.onClick.AddListener(() => TapCard(i));

            var artArea = AdUi.Rect("Art", cv.Root, new Vector2(0f, 0.5f), new Vector2(1f, 1f));
            var art = AdUi.Rect("Frame", artArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var fitter = art.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            cv.Frame = CmtImage.CreateIconImage(art); // 갈래 카드 틀: FillCards 에서 채운다
            cv.Frame.raycastTarget = false;
            cv.Icon = CmtImage.CreateIconImage(AdUi.Rect("Icon", art, new Vector2(0.27f, 0.37f), new Vector2(0.73f, 0.75f)));
            cv.Icon.raycastTarget = false;
            cv.Name = AdUi.Text(AdUi.Rect("Name", art, new Vector2(0.24f, 0.055f), new Vector2(0.76f, 0.205f)), "", 26, Color.black);
            cv.Name.fontStyle = FontStyles.Bold;
            CmtText.Fit(cv.Name, TextSlots.AugmentCardName);

            cv.Desc = AdUi.Text(AdUi.Rect("Desc", cv.Root, new Vector2(0.05f, 0.25f), new Vector2(0.95f, 0.49f)), "", 28, Color.black);
            CmtText.Fit(cv.Desc, TextSlots.AugmentCardDesc);
            cv.Desc.color = new Color(0.25f, 0.16f, 0.1f);
            cv.Orders = AdUi.Text(AdUi.Rect("Orders", cv.Root, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.24f)), "", 26, SubTextColor);
            cv.LockNote = AdUi.Text(AdUi.Rect("LockNote", cv.Root, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.13f)), "", 24, LockNoteColor);
            cv.LockNote.fontStyle = FontStyles.Bold;
            cv.LockNote.margin = new Vector4(TextFitConfig.BoldInkPadding, 0f, TextFitConfig.BoldInkPadding, 0f); // 굵은 글자 획이 칸 밖으로 나가지 않게 (글자 1.2배)
            return cv;
        }
    }
}
