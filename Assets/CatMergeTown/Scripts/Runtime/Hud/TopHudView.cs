using CatMergeTown.Ads;
using CatMergeTown.UI;
using CatMergeTown.Economy;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 상단 HUD (메커닉 §5 "상단: 에너지(숫자 + 다음 회복까지 남은 시간), 골드, 복구율 바").
    /// - 에너지: 같은 HUD 안의 EnergyBarView (T-017, 숫자·남은 시간·광고 [+]) 가 매 프레임 그린다.
    /// - 골드: GoldWallet.Changed 를 받아 즉시 갱신.
    /// - 복구율 바: 주문 완료(OrderService.OrderCompleted) 를 받아 즉시 갱신.
    /// 골드·복구율 칸(goldRoot·restoreRoot)은 씬에 빈 RectTransform 으로 두고, 안쪽 UI 는 처음 필요할 때 코드로 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public class TopHudView : MonoBehaviour
    {
        [SerializeField] private RectTransform goldRoot;
        [SerializeField] private RectTransform restoreRoot;

        [Header("UI 아트 (T-038) — 비어 있으면 단색")]
        [SerializeField] private Sprite goldSprite;
        [SerializeField] private Sprite restoreSprite;

        [Header("임시 표시 (아트 연결 전)")]
        [SerializeField] private Color itemColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField] private Color barBackColor = new Color(0.35f, 0.3f, 0.25f, 0.6f);
        [SerializeField] private Color barFillColor = new Color(0.45f, 0.8f, 0.4f, 1f);

        private TMP_Text _goldText;
        private TMP_Text _restoreText;
        private RectTransform _restoreFill;

        private GoldWallet _gold;
        private OrderService _orders;
        private RestoreService _restore;

        public TMP_Text GoldText => _goldText;
        public TMP_Text RestoreText => _restoreText;
        public RectTransform RestoreFill => _restoreFill;

        public void SetRoots(RectTransform gold, RectTransform restore)
        {
            goldRoot = gold;
            restoreRoot = restore;
        }

        public void SetArt(Sprite gold, Sprite restore)
        {
            goldSprite = gold;
            restoreSprite = restore;
        }

        /// <summary>골드·복구율 출처에 연결한다 (마을 시작 때마다).</summary>
        public void Bind(GoldWallet gold, OrderService orders, RestoreService restore)
        {
            Unbind();
            BuildUi();
            _gold = gold;
            _orders = orders;
            _restore = restore;
            if (_gold != null) _gold.Changed += OnGoldChanged;
            if (_orders != null) _orders.OrderCompleted += OnOrderCompleted;
            Refresh();
        }

        public void Unbind()
        {
            if (_gold != null) _gold.Changed -= OnGoldChanged;
            if (_orders != null) _orders.OrderCompleted -= OnOrderCompleted;
            _gold = null;
            _orders = null;
            _restore = null;
        }

        private void OnDestroy() => Unbind();

        private void OnGoldChanged(int _) => Refresh();

        private void OnOrderCompleted(OrderCompletedEvent _) => Refresh();

        /// <summary>현재 값으로 다시 그린다.</summary>
        public void Refresh()
        {
            BuildUi();
            _goldText.text = _gold != null ? HudFormat.Gold(_gold.Amount) : "-";

            int pct = _restore != null ? _restore.RestorePct : _orders != null ? _orders.Progress.RestorePct : 0;
            _restoreText.text = HudFormat.RestorePct(pct);
            _restoreFill.anchorMax = new Vector2(HudFormat.RestoreFill(pct), 1f);
            _restoreFill.offsetMin = _restoreFill.offsetMax = Vector2.zero;
        }

        // ───────── UI ─────────

        public void BuildUi()
        {
            if (_goldText != null) return;
            var gold = goldRoot != null ? goldRoot : Child("Gold");
            var restore = restoreRoot != null ? restoreRoot : Child("RestoreBar");

            var goldBg = AdUi.Stretch("Background", gold);
            AdUi.Image(goldBg, goldSprite, itemColor).raycastTarget = false;
            _goldText = AdUi.Text(AdUi.Rect("Value", gold, new Vector2(0.3f, 0f), new Vector2(0.95f, 1f)), "-", 44, Color.black);
            _goldText.fontStyle = FontStyles.Bold;

            var restoreBg = AdUi.Stretch("Background", restore);
            AdUi.Image(restoreBg, restoreSprite, itemColor).raycastTarget = false;
            // 바: 아이콘 자리(왼쪽)를 비우고 오른쪽에 채움 띠 + 퍼센트
            var track = AdUi.Rect("Track", restore, new Vector2(0.28f, 0.3f), new Vector2(0.95f, 0.7f));
            // 채움 막대는 그림에 넣지 않는다 (규격표 §3 HUD 바) → 트랙·채움은 단색
            CmtImage.CreateSolidImage(track, barBackColor).raycastTarget = false;
            _restoreFill = AdUi.Rect("Fill", track, Vector2.zero, new Vector2(0f, 1f));
            CmtImage.CreateSolidImage(_restoreFill, barFillColor).raycastTarget = false;
            _restoreText = AdUi.Text(AdUi.Stretch("Pct", track), "0%", 32, Color.black);
            _restoreText.fontStyle = FontStyles.Bold;
        }

        private RectTransform Child(string name)
        {
            var t = transform.Find(name) as RectTransform;
            return t != null ? t : AdUi.Stretch(name, transform);
        }
    }
}
