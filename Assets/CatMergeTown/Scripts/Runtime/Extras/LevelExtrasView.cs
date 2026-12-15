using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Generators;
using CatMergeTown.Timing;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Extras
{
    /// <summary>
    /// 레벨 부가 요소 화면 (12-03): 보드 위쪽 미션 칩, 버블 덮개·남은 시간, 소멸형 생산기 남은 횟수.
    /// 버블·소멸형 생산기 탭은 BoardView.PieceTapped 로 받는다. 생산 수는 GeneratorService.Produced 로 받는다.
    /// BoardScreenController 가 마을 연결 때 Bind, 떠날 때 Unbind 한다.
    /// </summary>
    public class LevelExtrasView : MonoBehaviour
    {
        public const string MissionChipName = "MissionChip";
        public const string BubbleOverlayName = "BubbleOverlay";
        public const string UsesBadgeName = "UsesBadge";
        public const string BubblePopupName = "BubblePopup";

        private BoardView _board;
        private BoardGeneratorController _generators;
        private GeneratorService _boundGenerators;
        private RectTransform _chip;
        private TMP_Text _chipText;
        private TMP_Text _toast;
        private float _toastHideAt;
        private float _nextOverlay;
        private RectTransform _popup;
        private TMP_Text _popupText;
        private Button _diamondButton;
        private Button _adButton;
        private Button _closeButton;
        private TMP_Text _diamondLabel;
        private TMP_Text _adLabel;
        private BoardPiece _popupBubble;
        private AdPopupController _ads;

        public LevelExtrasService Service { get; private set; }
        public RectTransform MissionChip => _chip;
        public string MissionChipText => _chipText != null ? _chipText.text : "";

        /// <summary>광고 흐름 (없으면 씬에서 찾는다). 테스트가 직접 넣는다.</summary>
        public AdPopupController Ads
        {
            get => _ads != null ? _ads : (_ads = FindObjectOfType<AdPopupController>());
            set => _ads = value;
        }

        public bool IsBubblePopupOpen => _popup != null && _popup.gameObject.activeSelf;
        public BoardPiece PopupBubble => IsBubblePopupOpen ? _popupBubble : null;
        public Button BubbleDiamondButton => _diamondButton;
        public Button BubbleAdButton => _adButton;
        public Button BubbleCloseButton => _closeButton;
        public string BubblePopupText => _popupText != null ? _popupText.text : "";

        public void Bind(LevelExtrasService service, BoardView board, BoardGeneratorController generators)
        {
            Unbind();
            Service = service;
            _board = board;
            _generators = generators;
            if (Service == null || _board == null) return;
            _board.PieceTapped += OnPieceTapped;
            Service.MissionChanged += RefreshChip;
            Service.MissionCompleted += OnMissionCompleted;
            Service.BoardFull += ShowToast;
            Service.BubbleExpired += OnBubbleExpired;
            AttachGenerators();
            EnsureChip();
            RefreshChip();
            RefreshOverlays();
        }

        public void Unbind()
        {
            if (_board != null) _board.PieceTapped -= OnPieceTapped;
            if (Service != null)
            {
                Service.MissionChanged -= RefreshChip;
                Service.MissionCompleted -= OnMissionCompleted;
                Service.BoardFull -= ShowToast;
                Service.BubbleExpired -= OnBubbleExpired;
            }
            CloseBubblePopup();
            if (_boundGenerators != null) _boundGenerators.Produced -= OnProduced;
            _boundGenerators = null;
            Service = null;
            if (_chip != null) _chip.gameObject.SetActive(false);
        }

        private void OnDestroy() => Unbind();

        /// <summary>생산기 서비스는 이 화면보다 늦게 생길 수 있어 매 프레임 확인한다 (같은 인스턴스면 무시).</summary>
        private void AttachGenerators()
        {
            var gs = _generators != null ? _generators.Service : null;
            if (ReferenceEquals(gs, _boundGenerators)) return;
            if (_boundGenerators != null) _boundGenerators.Produced -= OnProduced;
            _boundGenerators = gs;
            if (_boundGenerators != null) _boundGenerators.Produced += OnProduced;
        }

        private void OnProduced(string genId, Vector2Int cell, ItemRef item) => Service?.OnProduced(genId, item);

        private void OnPieceTapped(BoardPiece piece)
        {
            if (Service == null || piece == null) return;
            if (piece.IsTempGenerator)
            {
                if (Service.TapTempGenerator(piece)) Haptics.Light();
            }
            else if (piece.IsBubble)
            {
                Haptics.Light();
                OpenBubblePopup(piece); // 12-04 T-109: 다이아·광고로 꺼내는 팝업
            }
        }

        private void OnMissionCompleted(MissionRow m)
        {
            var reward = new List<string>();
            if (m.RewardGold > 0) reward.Add($"골드 +{m.RewardGold}");
            if (m.RewardEnergy > 0) reward.Add($"에너지 +{m.RewardEnergy}");
            if (Service != null && Service.MissionDiamonds > 0) reward.Add($"{CatMergeTown.Hud.CurrencyIcons.DiamondTag}+{Service.MissionDiamonds}");
            ShowToast($"미션 완료! {m.Name}  ({string.Join(", ", reward)})");
        }

        private void Update()
        {
            if (Service == null) return;
            AttachGenerators();
            Service.Tick();
            if (_toast != null && _toast.gameObject.activeSelf && Time.unscaledTime >= _toastHideAt) _toast.transform.parent.gameObject.SetActive(false);
            if (Time.unscaledTime >= _nextOverlay)
            {
                _nextOverlay = Time.unscaledTime + 0.2f;
                RefreshOverlays();
                LayoutChip();
                if (IsBubblePopupOpen) RefreshBubblePopup();
            }
        }

        // ───────── 방울 팝업 (12-04 T-109) ─────────

        /// <summary>방울을 눌렀다 → [다이아 n] [광고 보기] [닫기]. 팝업이 떠 있어도 타이머는 흐르고, 터지면 닫힌다.</summary>
        public void OpenBubblePopup(BoardPiece bubble)
        {
            if (Service == null || _board == null || !Service.IsBubbleOnBoard(bubble)) return;
            EnsureBubblePopup();
            _popupBubble = bubble;
            _popup.gameObject.SetActive(true);
            _popup.SetAsLastSibling();
            RefreshBubblePopup();
        }

        public void CloseBubblePopup()
        {
            _popupBubble = null;
            if (_popup != null) _popup.gameObject.SetActive(false);
        }

        /// <summary>[다이아] — 모자라면 버튼이 꺼져 있다. 꺼냈으면 true (정확히 한 번 차감).</summary>
        public bool PressBubbleDiamond()
        {
            if (!IsBubblePopupOpen || Service == null || _diamondButton == null || !_diamondButton.interactable) return false;
            if (!Service.TryPopBubble(_popupBubble)) { RefreshBubblePopup(); return false; }
            Haptics.Medium();
            CloseBubblePopup();
            return true;
        }

        /// <summary>[광고 보기] — 광고를 끝까지 봐야 꺼낸다 (중간에 닫으면 그대로).</summary>
        public void PressBubbleAd()
        {
            if (!IsBubblePopupOpen || Service == null) return;
            var ads = Ads;
            if (ads == null || !ads.EnsureRewards()) { ShowToast("지금은 광고를 볼 수 없어요"); return; }
            var bubble = _popupBubble;
            var service = Service;
            ads.Rewards.Watch(AdType.BubbleUnlock, () => service.IsBubbleOnBoard(bubble), () => service.PopBubbleFree(bubble), outcome =>
            {
                if (outcome == AdWatchOutcome.Rewarded)
                {
                    Haptics.Medium();
                    if (ReferenceEquals(_popupBubble, bubble)) CloseBubblePopup();
                }
                else if (IsBubblePopupOpen) RefreshBubblePopup();
            });
        }

        public static string BubblePopupMessage(string itemName, double secondsLeft, int expireGold) =>
            $"방울 속 {itemName}\n{AdUi.FormatTime(secondsLeft)} 뒤 터지면 골드 {expireGold}";

        private void RefreshBubblePopup()
        {
            if (_popup == null) return;
            if (Service == null || !Service.IsBubbleOnBoard(_popupBubble)) { CloseBubblePopup(); return; }
            ItemRow item = null;
            if (_board.Database != null) _board.Database.TryGetItem(_popupBubble.Item, out item);
            string name = item != null && !string.IsNullOrEmpty(item.Name) ? item.Name : _popupBubble.Item.ToString();
            int gold = Service.CurrentBubbleRule?.ExpireGold ?? 0;
            _popupText.text = BubblePopupMessage(name, System.Math.Max(0d, _popupBubble.BubbleExpireAt - GameTime.Now), gold);

            int cost = Service.BubbleDiamondCost(_popupBubble);
            bool afford = Diamonds.CanAfford(cost);
            var skin = Ads;
            _diamondLabel.text = $"{CatMergeTown.Hud.CurrencyIcons.DiamondAmount(cost)}  (보유 {CatMergeTown.Hud.CurrencyIcons.DiamondAmount(Diamonds.Amount)})";
            AdUi.SetEnabled(_diamondButton, afford, skin != null ? skin.PrimaryButtonSprite : null,
                skin != null ? skin.DisabledButtonSprite : null, new Color(0.45f, 0.75f, 1f));

            var ads = Ads;
            bool canAd = ads != null && ads.CanWatch(AdType.BubbleUnlock);
            int left = ads != null && ads.Rewards != null ? ads.Rewards.GetRemaining(AdType.BubbleUnlock) : 0;

            _adLabel.text = $"{CatMergeTown.Economy.DevOffers.AdLabel}  (오늘 {left}번)";
            AdUi.SetEnabled(_adButton, canAd, skin != null ? skin.SecondaryButtonSprite : null,
                skin != null ? skin.DisabledButtonSprite : null, new Color(1f, 0.85f, 0.45f));
        }

        private void EnsureBubblePopup()
        {
            if (_popup != null) return;
            _popup = AdUi.Stretch(BubblePopupName, _board.BoardRect);
            CmtImage.CreateSolidImage(_popup.gameObject, new Color(0f, 0f, 0f, 0.45f)); // 뒤 보드 터치 막기
            var panel = AdUi.Rect("Panel", _popup, new Vector2(0.08f, 0.3f), new Vector2(0.92f, 0.7f));
            var skin = Ads;
            CmtImage.CreateSlicedImage(panel, skin != null ? skin.PopupSprite : null, new Color(1f, 0.97f, 0.88f)).raycastTarget = true;
            if (skin != null && skin.PopupSprite != null)
            {
                var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(.2f, .78f), new Vector2(.8f, .95f)),
                    "버블 열기", 38, new Color32(92, 53, 26, 255));
                title.fontStyle = FontStyles.Bold;
                title.raycastTarget = false;
                if (!PopupSkin.RibbonTitle(panel, title, .60f)) title.gameObject.SetActive(false);
            }
            _popupText = AdUi.Text(AdUi.Rect("Text", panel, new Vector2(0.06f, 0.55f), new Vector2(0.94f, 0.87f)), "", 30, new Color(0.3f, 0.17f, 0.08f));
            _popupText.raycastTarget = false;
            _diamondButton = AdUi.Button("DiamondButton", panel, new Vector2(0.06f, 0.3f), new Vector2(0.94f, 0.5f), null,
                new Color(0.45f, 0.75f, 1f), "", 28, () => PressBubbleDiamond(), out _diamondLabel);
            _adButton = AdUi.Button("AdButton", panel, new Vector2(0.06f, 0.06f), new Vector2(0.62f, 0.26f), null,
                new Color(1f, 0.85f, 0.45f), "", 26, PressBubbleAd, out _adLabel);
            _closeButton = AdUi.Button("CloseButton", panel, new Vector2(0.66f, 0.06f), new Vector2(0.94f, 0.26f), skin != null ? skin.SecondaryButtonSprite : null,
                new Color(0.85f, 0.85f, 0.85f), "닫기", 26, CloseBubblePopup, out _);
        }

        private void OnBubbleExpired(Vector2Int cell, ItemRef item, int gold)
        {
            if (_board == null) return;
            var rect = _board.BoardRect;
            var world = rect.TransformPoint((Vector3)(rect.rect.center + _board.Layout.CellCenter(cell)));
            UiFx.SparkleBurst(rect, world, _board.Layout.CellSize * 1.4f, new Color(0.6f, 0.85f, 1f), 18); // 방울이 터지는 효과
            Haptics.Light();
            ShowToast(gold > 0 ? $"방울이 터졌어요 · 골드 +{gold}" : "방울이 터졌어요");
        }

        // ───────── 미션 칩 ─────────

        private void EnsureChip()
        {
            if (_chip != null) { _chip.gameObject.SetActive(true); return; }
            // 12-08 피드백 "미션이 화면 하단에 박혀 있어 눈에 안 들어온다" → 위쪽 장면 띠(HUD 바로 아래) 왼쪽 위에 작은 카드로.
            // 장면 띠를 못 찾으면(테스트 등) 예전처럼 격자 아래.
            var applier = FindObjectOfType<CatMergeTown.Hud.BoardScreenLayoutApplier>(true);
            _scene = applier != null ? applier.Get(CatMergeTown.Hud.BoardScreenRegion.Restore) : null;
            var parent = _scene != null ? _scene : _board.BoardRect;
            _chip = AdUi.Rect(MissionChipName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _chip.pivot = new Vector2(0.5f, 1f);
            var bar = FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
            CmtImage.CreateSlicedImage(_chip, bar != null ? bar.SlotSprite : null, new Color(1f, 0.97f, 0.88f, 0.95f)).raycastTarget = false;
            LayoutChip();
            _chipText = AdUi.Text(AdUi.Rect("Text", _chip, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f)), "", 28, new Color(0.3f, 0.17f, 0.08f));
            _chipText.fontStyle = FontStyles.Bold;
            _chipText.alignment = _scene != null ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
            CmtText.SetTruncate(_chipText);
            _chipText.raycastTarget = false;
        }

        private RectTransform _scene;

        /// <summary>미션 칩이 위쪽 장면 띠에 있다 (12-08). false 면 격자 아래 (예전 자리).</summary>
        public bool ChipInScene => _scene != null && _chip != null && _chip.parent == _scene;

        public const float ChipGap = 8f;
        public const float ChipHeight = 64f;
        /// <summary>장면 띠 안 미션 카드 크기 (캔버스 단위, 두 줄).</summary>
        public static readonly Vector2 SceneChipSize = new Vector2(560f, 64f); // 12-10 첫 화면 정리: 두 줄 카드 → 한 줄 칩
        /// <summary>장면 띠 왼쪽 위에서 떨어진 거리.</summary>
        public static readonly Vector2 SceneChipMargin = new Vector2(20f, 16f);
        /// <summary>칩 너비 = 격자 너비의 비율 (격자 아래 자리일 때).</summary>
        public const float ChipWidthFrac = 0.7f;

        /// <summary>
        /// 미션 칩 자리 (보드 영역 가운데 기준, 위쪽 가운데 피벗): 격자 바로 아래.
        /// 12-03: 예전엔 보드 영역 위에 붙어 주문 카드의 진행 숫자(0/1)를 가렸다.
        /// </summary>
        public static Vector2 ChipPosition(BoardGridLayout layout) => new Vector2(0f, -layout.GridSize.y * 0.5f - ChipGap);

        private void LayoutChip()
        {
            if (_chip == null || _board == null) return;
            if (_scene != null)
            {
                _chip.anchorMin = _chip.anchorMax = new Vector2(0f, 1f);
                _chip.pivot = new Vector2(0f, 1f);
                _chip.anchoredPosition = new Vector2(SceneChipMargin.x, -SceneChipMargin.y);
                _chip.sizeDelta = SceneChipSize;
                return;
            }
            var layout = _board.Layout;
            float w = layout.GridSize.x > 0f ? layout.GridSize.x * ChipWidthFrac : _board.BoardRect.rect.width * ChipWidthFrac;
            _chip.anchoredPosition = ChipPosition(layout);
            _chip.sizeDelta = new Vector2(w, ChipHeight);
        }

        /// <summary>미션 칩 글자: "미션 이름 진행/목표 · 보상". 열린 미션이 없으면 칩을 숨긴다.</summary>
        public static string MissionLabel(MissionRow m, int progress)
        {
            if (m == null) return "";
            var reward = new List<string>();
            if (m.RewardGold > 0) reward.Add($"골드 {m.RewardGold}");
            if (m.RewardEnergy > 0) reward.Add($"에너지 {m.RewardEnergy}");
            return $"미션  {m.Name}  {progress}/{m.Count}  ·  {string.Join(" ", reward)}";
        }

        /// <summary>장면 띠 미션 칩 글자 (한 줄, 12-10): "미션 이름 진행/목표 · 보상".</summary>
        public static string MissionCardLabel(MissionRow m, int progress)
        {
            if (m == null) return "";
            var reward = new List<string>();
            if (m.RewardGold > 0) reward.Add($"골드 {m.RewardGold}");
            if (m.RewardEnergy > 0) reward.Add($"에너지 {m.RewardEnergy}");
            return $"<color=#B5651D>미션</color> {m.Name} {progress}/{m.Count}  <size=80%>· {string.Join(" ", reward)}</size>";
        }

        private void RefreshChip()
        {
            if (_chip == null || Service == null) return;
            var m = Service.CurrentMission;
            _chip.gameObject.SetActive(m != null);
            if (m != null) _chipText.text = _scene != null ? MissionCardLabel(m, Service.MissionProgress) : MissionLabel(m, Service.MissionProgress);
            LayoutChip();
        }

        // ───────── 버블·소멸형 생산기 표시 ─────────

        public void RefreshOverlays()
        {
            if (_board == null || Service == null) return;
            double now = GameTime.Now;
            foreach (var kv in _board.PieceViews)
            {
                var view = kv.Value;
                if (view == null || view.Piece == null) continue;
                var rt = (RectTransform)view.transform;
                var piece = view.Piece;

                var bubble = rt.Find(BubbleOverlayName);
                if (piece.IsBubble)
                {
                    if (bubble == null) bubble = CreateBubbleOverlay(rt);
                    var t = bubble.GetComponentInChildren<TMP_Text>();
                    if (t != null) t.text = AdUi.FormatTime(System.Math.Max(0d, piece.BubbleExpireAt - now));
                }
                else if (bubble != null) Destroy(bubble.gameObject);

                var badge = rt.Find(UsesBadgeName);
                if (piece.IsTempGenerator)
                {
                    if (badge == null) badge = CreateUsesBadge(rt);
                    var t = badge.GetComponentInChildren<TMP_Text>();
                    if (t != null) t.text = "×" + piece.UsesLeft;
                }
                else if (badge != null) Destroy(badge.gameObject);
            }
        }

        private static Transform CreateBubbleOverlay(RectTransform piece)
        {
            var rt = AdUi.Stretch(BubbleOverlayName, piece);
            var img = CmtImage.CreateSolidImage(rt.gameObject, new Color(0.6f, 0.85f, 1f, 0.45f));
            img.raycastTarget = false;
            var timer = AdUi.Rect("Timer", rt, new Vector2(0.1f, 0f), new Vector2(0.9f, 0.3f));
            var t = AdUi.Text(timer, "", 22, new Color(0.1f, 0.3f, 0.55f));
            t.raycastTarget = false;
            return rt;
        }

        private static Transform CreateUsesBadge(RectTransform piece)
        {
            var rt = AdUi.Rect(UsesBadgeName, piece, new Vector2(0.55f, 0.72f), new Vector2(1f, 1f));
            var img = CmtImage.CreateSolidImage(rt.gameObject, new Color(0.95f, 0.45f, 0.3f, 0.95f));
            img.raycastTarget = false;
            var t = AdUi.Text(AdUi.Stretch("Text", rt), "", 22, Color.white);
            t.raycastTarget = false;
            return rt;
        }

        // ───────── 알림 ─────────

        private void ShowToast(string message)
        {
            if (_board == null || string.IsNullOrEmpty(message)) return;
            if (_toast == null)
            {
                var box = AdUi.Rect("ExtrasToast", _board.BoardRect, new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.58f));
                var inventory = FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
                var frame = inventory != null ? inventory.SlotSprite : null;
                if (frame == null && Ads != null) frame = Ads.PopupSprite;
                CmtImage.CreateSlicedImage(box, frame, new Color(1f, .97f, .88f)).raycastTarget = false;
                _toast = AdUi.Text(AdUi.Rect("Text", box, new Vector2(.06f, .12f), new Vector2(.94f, .88f)), "", 26, new Color32(92, 53, 26, 255));
                _toast.raycastTarget = false;
            }
            _toast.text = message;
            _toast.transform.parent.gameObject.SetActive(true);
            _toast.transform.parent.SetAsLastSibling();
            _toastHideAt = Time.unscaledTime + 2f;
        }
    }
}
