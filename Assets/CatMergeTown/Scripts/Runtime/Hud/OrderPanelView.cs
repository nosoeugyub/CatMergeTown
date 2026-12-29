using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Orders;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 주문 패널 (메커닉 §5 "열린 주문 최대 2개, 요구 아이템 아이콘에 '보드에 있음' 체크", M5 "납품" 버튼).
    /// 카드 수 = open_orders_max (GameConfig). 열린 주문이 없는 카드는 숨긴다.
    /// 보드가 바뀌거나(이동·머지·생산) 주문이 열리고 완료될 때 즉시 다시 그린다.
    /// UI 는 처음 필요할 때 코드로 만든다 (씬에는 빈 영역만 저장).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class OrderPanelView : MonoBehaviour
    {
        [Header("UI 아트 (T-038) — 비어 있으면 단색")]
        [SerializeField] private Sprite cardSprite;
        [SerializeField] private Sprite slotSprite;
        [SerializeField] private Sprite deliverSprite;
        [SerializeField] private Sprite disabledSprite;

        [Header("임시 표시 (아트 연결 전)")]
        [SerializeField] private Color cardColor = new Color(1f, 0.97f, 0.9f, 0.95f);
        [SerializeField] private Color slotColor = new Color(0.95f, 0.91f, 0.83f);
        [SerializeField] private Color checkColor = new Color(0.3f, 0.75f, 0.35f);
        [SerializeField] private Color deliverColor = new Color(1f, 0.8f, 0.3f);

        [Header("문구")]
        [SerializeField] private string deliverLabel = "납품";
        [SerializeField] private string checkLabel = "✓";

        private static Sprite CheckBadge => CatMergeTown.Board.BoardBadgeIcons.Check();
        private static readonly Color ReqCountColor = new Color(0.4f, 0.28f, 0.2f);
        private static readonly Color ReqDoneColor = new Color(0.22f, 0.52f, 0.16f);

        /// <summary>카드 1장의 UI.</summary>
        public sealed class Card
        {
            public GameObject Root;
            public TMP_Text NpcText;
            public RectTransform ReqRow;
            public Button DeliverButton;
            public TMP_Text RewardText;
            public Image Portrait;
            public Sprite PortraitSprite;
            public bool WasDeliverable;
            public readonly List<ReqSlot> Slots = new List<ReqSlot>();
            public int OrderNo;
        }

        /// <summary>요구 아이템 칸 1개의 UI.</summary>
        public sealed class ReqSlot
        {
            public GameObject Root;
            public Image Icon;
            public TMP_Text NameText;
            public TMP_Text CountText;

            /// <summary>다 모인 칸 오른쪽 아래 초록 체크 배지 (12-11 아트 A18, 배지 그림이 없으면 null).</summary>
            public Image DoneBadge;

            /// <summary>특제품 칸을 누르면 재료 힌트 (12-09 이종머지).</summary>
            public Image HitArea;
            public RectTransform Hint;
            public TMP_Text HintText;
            public ItemRef Item;
        }

        /// <summary>
        /// 주문 손님은 대사 창·인트로와 같은 반신 비율(HalfBodyPortrait, T-093)이지만 크기만 줄인다
        /// (12-02 성엽님: 주문이 너무 크고 위 HUD 에 잘린다 → 작게, 보드 쪽으로 내림).
        /// </summary>
        public const float PortraitScale = 0.7f;
        public const float PortraitSize = HalfBodyPortrait.Size * PortraitScale, PortraitVisible = HalfBodyPortrait.Visible * PortraitScale;

        /// <summary>아이템 판 아래·위 끝 (주문 영역 아래 = 보드 바로 위 기준, 캔버스 단위). 손님은 판 윗변에 바로 선다.</summary>
        public const float PlateBottom = 4f, PlateTop = 150f;

        private readonly List<Card> _cards = new List<Card>();
        private OrderService _orders;
        private BoardModel _board;
        private GameDatabase _db;
        private Func<string, string> _npcName;
        private Func<string, bool, Sprite> _npcPortrait;

        /// <summary>
        /// 손님 초상 (T-088, 레퍼런스: 카드 위 배경 띠에 손님). (npc_id, 웃음?) → 스프라이트. null 이면 초상을 숨긴다.
        /// 납품할 수 있으면 웃음 표정.
        /// </summary>
        public void SetPortraitProvider(Func<string, bool, Sprite> provider)
        {
            _npcPortrait = provider;
            if (_cards.Count > 0) Refresh();
        }

        public IReadOnlyList<Card> Cards => _cards;

        /// <summary>
        /// 납품 완료 연출 요청 (T-087): 카드가 있던 월드 위치, 받은 골드·에너지. 카드가 다음 주문으로 바뀌기 전에 알린다.
        /// 재화 날아가기(TopHudView.PlayGoldFly)가 여기에 연결한다.
        /// </summary>
        public event Action<Vector3, int, int> RewardFlyRequested;

        /// <summary>마지막으로 그린 내용.</summary>
        public List<OrderCardView> Shown { get; private set; } = new List<OrderCardView>();

        /// <summary>카드 자리별 주문 번호 (0 = 빈자리). 납품한 자리에 새 주문이 들어가 다른 카드가 움직이지 않게 (12-06).</summary>
        private int[] _slots;

        public void SetArt(Sprite card, Sprite slot, Sprite deliver, Sprite disabled)
        {
            cardSprite = card;
            slotSprite = slot;
            deliverSprite = deliver;
            disabledSprite = disabled;
        }

        /// <summary>주문·보드에 연결한다. npcName 은 npc_id → 표시 이름 (없으면 npc_id 그대로).</summary>
        public void Bind(OrderService orders, BoardModel board, GameDatabase db, Func<string, string> npcName = null)
        {
            if (_orders != orders) { _slots = null; _lastMax = 0; SlotAddedCount = 0; } // 다른 마을 주문 → 자리 새로, 칸 알림도 새로
            Unbind();
            _orders = orders;
            _board = board;
            _db = db;
            _npcName = npcName;
            if (_orders != null)
            {
                _orders.OrderOpened += OnOrderOpened;
                _orders.OrderCompleted += OnOrderCompleted;
            }
            if (_board != null) _board.Changed += Refresh;
            Refresh();
        }

        public void Unbind()
        {
            if (_orders != null)
            {
                _orders.OrderOpened -= OnOrderOpened;
                _orders.OrderCompleted -= OnOrderCompleted;
            }
            if (_board != null) _board.Changed -= Refresh;
            _orders = null;
            _board = null;
        }

        private void OnDestroy() => Unbind();

        private void OnOrderOpened(OrderRow _) => Refresh();

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            foreach (var card in _cards)
            {
                if (card.Root == null || !card.Root.activeSelf || card.OrderNo != e.Order.OrderNo) continue;
                RewardFlyRequested?.Invoke(card.DeliverButton.transform.position, e.GoldGranted, e.EnergyGranted);
                // 12-08 피드백: 손님 머리 위에서 "코인 +n / 에너지 +n" 이 떠올라 흐려진다
                var from = RewardFloatOrigin(card);
                int line = 0;
                if (FloatingReward.Spawn(card.Root.transform, from, CatMergeTown.Hud.TopHudView.CoinSprite(), e.GoldGranted, line) != null) line++;
                FloatingReward.Spawn(card.Root.transform, from, CatMergeTown.Hud.TopHudView.EnergySprite(), e.EnergyGranted, line);
                break;
            }
            Refresh();
            // 새로 열린 카드는 살짝 튀어 들어온다 (건틀렛 보상 팝 0.4→1.12→0.95→1 근사 = OutBack)
            foreach (var card in _cards)
                if (card.Root != null && card.Root.activeSelf && e.NewlyOpened != null && IsNewlyOpened(e, card.OrderNo))
                    UiTween.ScaleFromTo(card.Root.transform, 0.4f, 1f, 0.3f, UiTween.OutBack);
        }

        /// <summary>보상이 떠오르는 자리: 손님 반신이 보이면 그 머리 근처(보이는 칸 위쪽 가운데), 없으면 카드 위쪽 가운데.</summary>
        private static Vector3 RewardFloatOrigin(Card card)
        {
            RectTransform rt = card.Portrait != null && card.Portrait.gameObject.activeInHierarchy && card.Portrait.transform.parent is RectTransform clip
                ? clip
                : card.Root.transform as RectTransform;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            return Vector3.Lerp(c[1], c[2], 0.5f) + (c[0] - c[1]) * 0.15f;
        }

        private static bool IsNewlyOpened(OrderCompletedEvent e, int orderNo)
        {
            foreach (var o in e.NewlyOpened)
                if (o != null && o.OrderNo == orderNo) return true;
            return false;
        }

        /// <summary>"납품" 버튼 (카드 번호). 테스트에서도 부른다.</summary>
        public DeliverResult Deliver(int cardIndex)
        {
            if (_orders == null || cardIndex < 0 || cardIndex >= _cards.Count || !_cards[cardIndex].Root.activeSelf)
                return DeliverResult.NotOpen;
            return _orders.TryDeliver(_cards[cardIndex].OrderNo);
        }

        /// <summary>현재 주문·보드 상태로 카드를 다시 그린다.</summary>
        public void Refresh()
        {
            int max = _orders != null ? _orders.Progress.OpenOrdersMax : 0;
            bool slotAdded = _lastMax > 0 && max > _lastMax; // 12-10 4-7b: 첫 마을 손님 칸 1→2→3
            _lastMax = max;
            EnsureCards(max);
            if (_slots == null || _slots.Length != max)
            {
                var old = _slots;
                _slots = new int[max];
                if (old != null) System.Array.Copy(old, _slots, Mathf.Min(old.Length, max)); // 칸이 늘어도 줄 순서는 그대로
            }
            var before = new Dictionary<int, int>(); // 주문 번호 → 앞 화면 자리 (밀리는 연출용)
            for (int i = 0; i < _cards.Count; i++)
                if (_cards[i].Root != null && _cards[i].Root.activeSelf && _cards[i].OrderNo != 0) before[_cards[i].OrderNo] = i;
            bool queue = max >= QueueFrom;
            Shown = queue
                ? OrderPanelModel.QueueSlots(OrderPanelModel.Build(_orders), _slots) // 12-14 손님 줄: 빠지면 앞으로 당겨지고 새 손님은 끝에
                : OrderPanelModel.KeepSlots(OrderPanelModel.Build(_orders), _slots); // 12-06: 손님 1~2명일 때는 카드 자리 고정

            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                bool on = i < Shown.Count;
                card.Root.SetActive(on);
                if (!on) continue;
                var data = Shown[i];
                card.OrderNo = data.OrderNo;
                card.NpcText.text = _npcName != null ? _npcName(data.NpcId) ?? data.NpcId : data.NpcId;
                EnsureSlots(card, data.Reqs.Count);
                for (int s = 0; s < card.Slots.Count; s++)
                {
                    var slot = card.Slots[s];
                    bool used = s < data.Reqs.Count;
                    slot.Root.SetActive(used);
                    if (used)
                    {
                        ApplySlot(slot, data.Reqs[s], data.Reqs.Count);
                        if (TakeAutoHint(data.OrderNo, slot.Item)) ShowRecipeHint(slot); // 12-11: 특제품 주문이 처음 뜨면 재료를 한 번 보여 준다
                    }
                }
                if (CheckBadge != null) card.DeliverButton.interactable = data.CanDeliver; // 12-11 아트 A19: 초록 체크 배지 (다 모였을 때만 보임)
                else AdUi.SetEnabled(card.DeliverButton, data.CanDeliver, deliverSprite, disabledSprite, checkColor);
                card.DeliverButton.transform.parent.gameObject.SetActive(data.CanDeliver); // 가십하버처럼 다 모였을 때만 ✓
                card.RewardText.text = HudFormat.OrderReward(data.Gold, data.Energy);
                ApplyPortrait(card, _npcPortrait?.Invoke(data.NpcId, data.CanDeliver));
                ApplyDeliverPulse(card, data.CanDeliver);
                if (queue && before.Count > 0) SlideIn(card, i, before.TryGetValue(data.OrderNo, out int was) ? was : -1);
            }
            if (slotAdded) OnSlotAdded(max);
        }

        // ───────── 손님 칸이 늘 때 알림 (12-10 남은작업 4-7b) ─────────

        public const string SlotAddedNotice = "손님이 한 명 더 왔어요!";

        /// <summary>손님 칸이 늘어난 횟수와 마지막 칸 수 (테스트·연출용). 마을이 바뀌면 처음부터 센다.</summary>
        public int SlotAddedCount { get; private set; }
        public int LastSlotAddedMax { get; private set; }

        /// <summary>손님 칸이 늘었을 때 (새 칸 수).</summary>
        public event Action<int> SlotAdded;

        /// <summary>지난번 그린 손님 칸 수 (0 = 아직 안 그림 / 다른 마을로 바뀜 → 그때는 알리지 않는다).</summary>
        private int _lastMax;

        private void OnSlotAdded(int max)
        {
            SlotAddedCount++;
            LastSlotAddedMax = max;
            SlotAdded?.Invoke(max);
            // 새 칸(맨 끝 카드)이 튀어 들어오고, 그 위에서 알림 글이 떠오른다
            int index = max - 1;
            if (index < 0 || index >= _cards.Count || _cards[index].Root == null) return;
            var card = _cards[index];
            if (UiTween.Live) UiTween.ScaleFromTo(card.Root.transform, 0.4f, 1f, 0.35f, UiTween.OutBack);
            if (card.Root.activeInHierarchy) FloatingReward.SpawnText(card.Root.transform, RewardFloatOrigin(card), SlotAddedNotice);
            Haptics.Light();
        }

        private void ApplySlot(ReqSlot slot, OrderReqView req, int count)
        {
            // 칸을 가로로 고르게 나눈다
            int index = slot.Root.transform.GetSiblingIndex();
            var rt = (RectTransform)slot.Root.transform;
            // T-088: 칸 하나짜리 주문도 칸이 옆으로 길게 늘어나지 않게 칸 너비를 최대 절반으로, 가운데 정렬
            float w = 1f / Mathf.Max(2, count);
            float start = (1f - w * count) * 0.5f;
            rt.anchorMin = new Vector2(start + index * w, 0f);
            rt.anchorMax = new Vector2(start + (index + 1) * w, 1f);
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(-6f, 0f);

            var icons = _db?.Icons;
            Sprite sprite = icons?.GetItemIcon(req.Item);
            string name = req.Item.ToString();
            if (_db != null && _db.TryGetItem(req.Item, out var row) && !string.IsNullOrEmpty(row.Name))
                name = $"{row.Name}\n{req.Item.Tier}";
            CmtImage.ApplyIcon(slot.Icon, sprite); // 아이템 아이콘: Simple + Preserve Aspect, 없으면 끈다
            // 아이콘이 없거나 대체 아이콘이면 이름 글자를 함께 보여 준다
            slot.NameText.text = sprite == null || icons.IsFallback(sprite) ? name : "";
            slot.CountText.text = HudFormat.ReqCount(req.OnBoard, req.Required); // 12-05: 재료 그림 위 초록 체크는 뺐다 (개수 글자로 충분)
            // 다 모인 칸은 초록 숫자 (12-14: 칸 위 체크 배지 삭제, 체크는 납품 버튼 하나)
            bool full = req.OnBoard >= req.Required;
            slot.CountText.color = full ? ReqDoneColor : ReqCountColor;
            if (slot.DoneBadge != null) slot.DoneBadge.gameObject.SetActive(full);
            slot.Item = req.Item;
            slot.HitArea.raycastTarget = RecipeHintFor(req.Item) != null;
        }

        // ───────── 특제품 재료 힌트 (12-09 이종머지) ─────────

        public const float RecipeHintSec = 2.5f;

        /// <summary>특제품이면 "재료 + 재료" 힌트 글. 아니면 null.</summary>
        public string RecipeHintFor(ItemRef item)
        {
            if (!RecipeTable.IsSpecial(item)) return null;
            var r = _db?.Recipes?.FindByOutput(item);
            if (r == null) return null;
            return $"{RecipeDiscoveryPopup.ItemName(_db, r.InA)} + {RecipeDiscoveryPopup.ItemName(_db, r.InB)}";
        }

        private readonly HashSet<(int, ItemRef)> _autoHinted = new HashSet<(int, ItemRef)>();

        /// <summary>
        /// 12-11: 특제품(이종머지) 재료 힌트를 이 주문에서 처음 그릴 때만 true (자동으로 한 번 보여 준다).
        /// 봇 실측에서 초보가 V10 레시피 재료 모으기에 오래 걸려 — 눌러야만 보이던 힌트를 먼저 띄운다.
        /// </summary>
        public bool TakeAutoHint(int orderNo, ItemRef item) => RecipeHintFor(item) != null && _autoHinted.Add((orderNo, item));

        /// <summary>특제품 칸을 누르면 칸 위 말풍선에 재료 2개를 잠깐 보여 준다.</summary>
        public void ShowRecipeHint(ReqSlot slot)
        {
            string text = slot != null ? RecipeHintFor(slot.Item) : null;
            if (text == null) return;
            if (slot.Hint == null)
            {
                var parent = (RectTransform)slot.Root.transform;
                slot.Hint = AdUi.Rect("RecipeHint", parent, new Vector2(-0.6f, 1.02f), new Vector2(1.6f, 1.55f));
                CmtImage.CreateSolidImage(slot.Hint, new Color(1f, 1f, 0.94f, 0.97f)).raycastTarget = false;
                slot.HintText = AdUi.Text(AdUi.Rect("Text", slot.Hint, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f)), "", 26,
                    new Color(0.25f, 0.4f, 0.2f));
                slot.HintText.fontStyle = FontStyles.Bold;
            }
            slot.HintText.text = text;
            slot.Hint.gameObject.SetActive(true);
            if (UiTween.Live) UiTween.ScaleFromTo(slot.Hint, 0.6f, 1f, 0.2f, UiTween.OutBack);
            if (isActiveAndEnabled && Application.isPlaying) StartCoroutine(HideHintLater(slot));
        }

        private System.Collections.IEnumerator HideHintLater(ReqSlot slot)
        {
            yield return new WaitForSecondsRealtime(RecipeHintSec);
            if (slot.Hint != null) slot.Hint.gameObject.SetActive(false);
        }

        private static void ApplyPortrait(Card card, Sprite sprite)
        {
            bool show = sprite != null;
            card.Portrait.gameObject.SetActive(show);
            if (!show || card.PortraitSprite == sprite) return;
            bool first = card.PortraitSprite == null;
            card.PortraitSprite = sprite;
            CmtImage.ApplyIcon(card.Portrait, sprite); // 그림 없이 만든 아이콘 이미지는 꺼져 있으므로 ApplyIcon 으로 켠다
            card.Portrait.color = Color.white;
            // 처음 나타날 때는 아래에서 튀어 오르고, 표정이 바뀌면 살짝 꿀렁
            if (first) UiTween.ScaleFromTo(card.Portrait.transform, 0.3f, 1f, 0.35f, UiTween.OutBack);
            else UiTween.Punch(card.Portrait.transform, 0.1f, 0.3f, true);
        }

        /// <summary>납품 가능해지는 순간 카드가 꿀렁 + 버튼이 숨쉬기 (레퍼런스: 완료 체크 + 버튼 펄스).</summary>
        private static void ApplyDeliverPulse(Card card, bool canDeliver)
        {
            var t = card.DeliverButton.transform;
            if (canDeliver && !card.WasDeliverable)
            {
                UiTween.Punch(card.Root.transform, 0.08f, 0.35f);
                UiTween.PulseLoop(t, 0.07f, 0.8f);
                UiFx.ShineLoop(card.DeliverButton.targetGraphic); // 12-03: 납품 버튼에 광택이 주기적으로 훑음
            }
            else if (!canDeliver && card.WasDeliverable)
            {
                UiTween.StopLoop(t);
                UiFx.StopShine(card.DeliverButton.targetGraphic);
            }
            card.WasDeliverable = canDeliver;
        }

        // ───────── UI ─────────

        /// <summary>12-14 성엽님: 손님 줄 (가십하버식) — 한 화면에 이만큼 보이고 나머지는 가로로 밀어 본다.</summary>
        public const float VisibleCards = 3.3f;

        /// <summary>손님이 이만큼 이상이면 줄 모드 (빠지면 앞으로 당겨짐). 그보다 적으면 12-06 자리 고정.</summary>
        public const int QueueFrom = 3;

        /// <summary>줄이 당겨지는 연출: 뒤에 있던 손님은 원래 자리에서 미끄러져 오고, 새 손님은 오른쪽 밖에서 걸어 들어온다.</summary>
        private void SlideIn(Card card, int index, int was)
        {
            if (was == index || _content == null) return;
            var rt = (RectTransform)card.Root.transform;
            float step = _content.rect.width / Mathf.Max(1, _cards.Count(c => c.Root != null && c.Root.activeSelf));
            int from = was >= 0 ? was : index + 1;
            UiTween.Kill(rt);
            rt.anchoredPosition = new Vector2((from - index) * step, 0f);
            UiTween.MoveAnchored(rt, Vector2.zero, 0.35f, UiTween.OutCubic, was >= 0 ? 0f : 0.15f);
            if (!UiTween.Live) rt.anchoredPosition = Vector2.zero; // 에디터 테스트에서는 바로 제자리
        }

        private ScrollRect _scroll;
        private RectTransform _content;
        private RectMask2D _mask;

        /// <summary>보기창을 패널 위로 늘리는 높이 (캔버스 단위): 손님 머리·보상 글자가 잘리지 않게.</summary>
        public const float ViewportExtraTop = 260f;

        /// <summary>손님 줄 스크롤 (테스트·연출용). 카드는 Content 아래에 있다.</summary>
        public ScrollRect Scroll => _scroll;

        /// <summary>패널 = 가로 스크롤 보기창(Viewport, 넘친 카드 자르기) + 카드들이 놓이는 Content.</summary>
        private RectTransform EnsureScroll()
        {
            if (_content != null) return _content;
            var root = (RectTransform)transform;
            var viewport = AdUi.Rect("Viewport", root, Vector2.zero, Vector2.one);
            viewport.offsetMax = new Vector2(0f, ViewportExtraTop); // 손님 머리·떠오르는 보상이 패널 위로 나와도 잘리지 않게
            _mask = viewport.gameObject.AddComponent<RectMask2D>();
            _mask.enabled = false; // 3명 이하면 자를 것이 없다
            _content = AdUi.Rect("Content", viewport, Vector2.zero, Vector2.one);
            _content.offsetMax = new Vector2(0f, -ViewportExtraTop);
            _content.pivot = new Vector2(0f, 0.5f);
            CmtImage.CreateSolidImage(_content.gameObject, Color.clear); // 카드 사이 빈 곳을 끌어도 스크롤된다 (투명 터치 영역, 패널 안만)
            _scroll = gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = viewport;
            _scroll.content = _content;
            _scroll.horizontal = true;
            _scroll.vertical = false;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.inertia = true;
            _scroll.decelerationRate = 0.12f;
            _scroll.scrollSensitivity = 30f;
            return _content;
        }

        private void EnsureCards(int count)
        {
            var root = EnsureScroll();
            while (_cards.Count < count)
            {
                int i = _cards.Count;
                var card = new Card();
                var rt = AdUi.Rect($"OrderCard_{i}", root, Vector2.zero, Vector2.one);
                card.Root = rt.gameObject;
                // 12-02 피드백 "가십하버처럼 심플하게": 큰 카드 판·이름·긴 납품 막대를 없앤다.
                // 손님(반신) 아래 작은 아이템 판 하나 + 판 위 작은 보상 + 다 모이면 판 오른쪽 아래 둥근 ✓ 버튼.
                var cardBg = AdUi.Image(rt, null, Color.clear);
                cardBg.raycastTarget = false;
                var plate = AdUi.Rect("Plate", rt, new Vector2(0.22f, 0f), new Vector2(0.78f, 0f));
                plate.offsetMin = new Vector2(0f, PlateBottom);
                plate.offsetMax = new Vector2(0f, PlateTop);
                AdUi.Image(plate, cardSprite, cardColor).raycastTarget = false;
                card.NpcText = AdUi.Text(AdUi.Rect("Npc", rt, new Vector2(0.06f, 0.80f), new Vector2(0.6f, 0.97f)), "", 40,
                    new Color(0.3f, 0.2f, 0.15f));
                card.NpcText.fontStyle = FontStyles.Bold;
                card.NpcText.gameObject.SetActive(false); // 이름은 대사 창에서 보인다 (가십하버 주문 카드에도 이름 없음)
                card.ReqRow = AdUi.Rect("Reqs", plate, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f));
                // 보상 (T-087): 손님 오른쪽, 판 바로 위의 크림색 이름표에 진한 글씨 두 줄 (배경 그림에 묻히지 않게)
                var rewardTag = AdUi.Rect("RewardTag", rt, new Vector2(0.66f, 0f), new Vector2(1f, 0f));
                rewardTag.offsetMin = new Vector2(0f, PlateTop + 8f);
                rewardTag.offsetMax = new Vector2(0f, PlateTop + 92f);
                AdUi.Image(rewardTag, cardSprite, cardColor).raycastTarget = false;
                card.RewardText = AdUi.Text(AdUi.Rect("Reward", rewardTag, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f)), "", 26,
                    new Color(0.35f, 0.2f, 0.08f));
                card.RewardText.fontStyle = FontStyles.Bold;
                // 손님 초상 (T-094): 대사 창과 같은 반신. 판 윗변에서 허리가 잘린 모습
                // → 판 윗변 위 PortraitVisible 높이만 보이는 자르기 영역 안에 전신 그림을 둔다. 판·보상 뒤에 그린다.
                var clip = AdUi.Rect("PortraitClip", rt, new Vector2(0f, 0f), new Vector2(1f, 0f));
                clip.offsetMin = new Vector2(0f, PlateTop - 6f);
                clip.offsetMax = new Vector2(0f, PlateTop - 6f + PortraitVisible);
                clip.SetAsFirstSibling();
                HalfBodyPortrait.AddClip(clip);
                var portraitRt = AdUi.Rect("Portrait", clip, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                HalfBodyPortrait.PlaceInClip(portraitRt, PortraitScale); // 반신 규칙 하나 (T-093): 대사 창·인트로와 같은 잘림, 크기만 작게
                card.Portrait = CmtImage.CreateIconImage(portraitRt); // 캐릭터: Simple + Preserve Aspect
                card.Portrait.raycastTarget = false;
                card.Portrait.gameObject.SetActive(false);
                CmtText.Fit(card.RewardText, TextSlots.OrderReward);
                card.NpcText.alignment = TextAlignmentOptions.MidlineLeft;
                CmtText.Fit(card.NpcText, TextSlots.OrderNpcName);
                // 납품 = 판 오른쪽 아래에 걸친 작은 ✓ 버튼 (다 모였을 때만 보인다)
                var btnRt = AdUi.Rect("DeliverSlot", rt, new Vector2(0.78f, 0f), new Vector2(0.78f, 0f));
                btnRt.sizeDelta = new Vector2(96f, 96f);
                btnRt.anchoredPosition = new Vector2(34f, PlateBottom + 48f);
                // 12-11 아트 A19: 분홍 젤리 + 체크(분홍은 '취소'로 읽힘) → 초록 체크 배지 (없으면 예전 젤리)
                var check = CheckBadge;
                card.DeliverButton = AdUi.Button("DeliverButton", btnRt, Vector2.zero, Vector2.one,
                    check != null ? check : deliverSprite, check != null ? Color.white : checkColor, check != null ? "" : checkLabel, 48, null, out var deliverText);
                if (check != null) ((Image)card.DeliverButton.targetGraphic).preserveAspect = true;
                deliverText.fontStyle = FontStyles.Bold;
                deliverText.color = Color.white;
                int captured = i;
                card.DeliverButton.onClick.AddListener(() => Deliver(captured));
                _cards.Add(card);
            }
            // 카드를 가로로 고르게 나눈다. 3명이 넘으면 Content 를 넓혀 한 화면에 VisibleCards 명만 보이게 (나머지는 스크롤)
            int n = Mathf.Max(1, count);
            float width = n > 3 ? n / VisibleCards : 1f;
            if (Mathf.Abs(root.anchorMax.x - width) > 1e-4f)
            {
                root.anchorMin = Vector2.zero;
                root.anchorMax = new Vector2(width, 1f);
                root.offsetMin = Vector2.zero;
                root.offsetMax = new Vector2(0f, -ViewportExtraTop);
            }
            _mask.enabled = n > 3;
            _scroll.enabled = n > 3;
            for (int i = 0; i < _cards.Count; i++)
            {
                var rt = (RectTransform)_cards[i].Root.transform;
                rt.anchorMin = new Vector2((float)i / n, 0f);
                rt.anchorMax = new Vector2((float)(i + 1) / n, 1f);
                rt.offsetMin = new Vector2(8f, 6f);
                rt.offsetMax = new Vector2(-8f, -6f);
                // 12-05 손님 3명: 카드가 좁아지면 아이템 판을 카드 너비에 가깝게 넓힌다 (2명일 때는 그대로)
                float side = n >= 3 ? 0.06f : 0.22f;
                if (rt.Find("Plate") is RectTransform plate)
                {
                    plate.anchorMin = new Vector2(side, 0f);
                    plate.anchorMax = new Vector2(1f - side, 0f);
                }
                if (rt.Find("DeliverSlot") is RectTransform slot)
                {
                    slot.anchorMin = slot.anchorMax = new Vector2(1f - side, 0f);
                    if (n >= 3)
                    {
                        // 체크 배지 전체를 카드 안에 둔다. 마지막 카드도 마스크에 잘리지 않는다.
                        slot.anchorMin = slot.anchorMax = Vector2.right;
                        slot.anchoredPosition = new Vector2(-slot.sizeDelta.x / 2f - 6f, PlateBottom + 48f);
                    }
                    else slot.anchoredPosition = new Vector2(34f, PlateBottom + 48f);
                }
                if (i >= count) _cards[i].Root.SetActive(false);
            }
        }

        private void EnsureSlots(Card card, int count)
        {
            while (card.Slots.Count < count)
            {
                var slot = new ReqSlot();
                var rt = AdUi.Rect($"Req_{card.Slots.Count}", card.ReqRow, Vector2.zero, Vector2.one);
                slot.Root = rt.gameObject;
                slot.HitArea = AdUi.Image(rt, null, Color.clear); // 판 안에 칸 테두리를 또 두지 않는다 (심플)
                slot.HitArea.raycastTarget = false; // 특제품 칸만 눌린다 (재료 힌트)
                var hitButton = rt.gameObject.AddComponent<Button>();
                hitButton.transition = Selectable.Transition.None;
                var capturedSlot = slot;
                hitButton.onClick.AddListener(() => ShowRecipeHint(capturedSlot));
                var iconRt = AdUi.Rect("Icon", rt, new Vector2(0.02f, 0.27f), new Vector2(0.98f, 1f));
                slot.Icon = CmtImage.CreateIconImage(iconRt);
                slot.Icon.raycastTarget = false;
                slot.NameText = AdUi.Text(AdUi.Rect("Name", rt, new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.92f)), "", 24, Color.black);
                CmtText.Fit(slot.NameText, TextSlots.OrderReqName);
                // 개수: 칸 테두리에 걸치지 않게 안쪽 아래 (T-088)
                slot.CountText = AdUi.Text(AdUi.Rect("Count", rt, new Vector2(0.05f, 0f), new Vector2(0.95f, 0.28f)), "", 32,
                    ReqCountColor);
                // Number-only counters do not need the Thai font's tall combining-mark metrics.
                if (Loc.Language == "th") CmtText.ApplyLocaleFont(slot.CountText, Loc.English);
                slot.CountText.fontStyle = FontStyles.Bold;
                // 12-14 성엽님: 재료 칸 위 체크는 뺀다 — 체크는 오른쪽 납품 버튼 하나만 (다 모인 칸은 초록 숫자로 충분)
                card.Slots.Add(slot);
            }
        }
    }
}
