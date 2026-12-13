using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.AssetLoading;
using CatMergeTown.Energy;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Economy
{
    /// <summary>
    /// 7일 출석 팝업 (12-08 로드맵 3차). 오늘 받을 수 있을 때 로비가 열리거나 게임을 시작하면 뜬다.
    /// 칸 7개(받은 날·오늘·남은 날) + [받기]. 받으면 골드·에너지·다이아를 바로 주고 닫힌다.
    /// 틀·리본·버튼은 상점·에너지 창과 같은 그림 (12-13). 그림이 없으면 단색 상자 (뒤는 딤드).
    /// </summary>
    public class DailyRewardView : MonoBehaviour
    {
        public const string RootName = "DailyRewardPopup";
        private const string CardSpriteName = "ui_bubble_task";   // 날짜 칸 카드 (상점 상품 줄과 같은 크림 종이)
        private const string CheckSpriteName = "ui_badge_check";  // 받은 날 표시

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color ClaimedColor = new Color(0.78f, 0.78f, 0.78f);
        private static readonly Color TodayColor = new Color(1f, 0.82f, 0.4f);
        private static readonly Color LaterColor = new Color(0.93f, 0.89f, 0.8f);
        // 카드 그림 위에 곱하는 색 (그림 자체가 크림색이라 남은 날은 그대로)
        private static readonly Color ClaimedTint = new Color(0.8f, 0.78f, 0.75f);
        private static readonly Color TodayTint = new Color(1f, 0.84f, 0.45f);
        private static readonly Color ButtonColor = new Color(0.45f, 0.78f, 0.4f);

        public DailyRewardService Service { get; set; }
        public GoldWallet Gold { get; set; }
        public EnergyService Energy { get; set; }

        private RectTransform _root;
        private readonly List<Image> _slots = new List<Image>();
        private readonly List<TMP_Text> _slotTexts = new List<TMP_Text>();
        private readonly List<GameObject> _checks = new List<GameObject>(); // 그림이 없으면 빈 칸(null) → "받음" 글자로
        private readonly List<TMP_Text> _dayTexts = new List<TMP_Text>();
        private Button _claim;
        private bool _hasCards;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public Button ClaimButton => _claim;
        public IReadOnlyList<Image> Slots => _slots;

        /// <summary>오늘 받을 수 있으면 연다. 열었으면 true.</summary>
        public bool OpenIfClaimable()
        {
            if (Service == null || !Service.CanClaimToday) return false;
            Open();
            return true;
        }

        public void Open()
        {
            Build();
            Refresh();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (_root.parent == transform) transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>[받기]. 오늘 보상을 지급하고 닫는다. 오늘 이미 받았으면 false.</summary>
        public bool Claim()
        {
            if (Service == null) return false;
            bool ok = Service.TryClaim(Grant, out _);
            if (ok) Close();
            return ok;
        }

        private void Grant(DailyRewardDay day)
        {
            if (day.Gold > 0) Gold?.Add(day.Gold);
            if (day.Energy > 0) Energy?.Grant(day.Energy);
            if (day.Diamonds > 0) Diamonds.Add(day.Diamonds);
        }

        private void Refresh()
        {
            if (Service == null) return;
            int next = Service.NextDayIndex;
            for (int i = 0; i < _slots.Count; i++)
            {
                bool today = i == next && Service.CanClaimToday;
                bool claimed = i < next || (!Service.CanClaimToday && i == next - 1);
                _slots[i].color = _hasCards
                    ? (today ? TodayTint : claimed ? ClaimedTint : Color.white)
                    : (today ? TodayColor : claimed ? ClaimedColor : LaterColor);
                var day = i < Service.Days.Count ? Service.Days[i] : default;
                _dayTexts[i].text = today ? "오늘" : $"{i + 1}일";
                _slotTexts[i].text = day.Label;
                _slotTexts[i].alpha = !claimed ? 1f : _checks[i] != null ? 0f : 0.45f; // 체크 배지 뒤로 비치지 않게
                if (_checks[i] != null) _checks[i].SetActive(claimed);
                else if (claimed) _dayTexts[i].text += " 받음";
            }
            _claim.interactable = Service.CanClaimToday;
        }

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            FullBleedRect.Attach(_root);
            CmtImage.CreateSolidImage(_root, DimColor); // 뒤쪽 탭을 막는다

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(900f, 840f);
            // 틀·버튼 그림은 같은 오브젝트의 광고 팝업이 갖고 있다 (상점과 같은 방식)
            var art = GetComponent<AdPopupController>();
            var popupArt = art != null ? art.PopupSprite : null;
            var cardArt = popupArt != null ? AddressableAssetStore.Find<Sprite>(CardSpriteName) : null;
            var checkArt = popupArt != null ? AddressableAssetStore.Find<Sprite>(CheckSpriteName) : null;
            _hasCards = cardArt != null;
            if (popupArt != null) CmtImage.CreateSlicedImage(panel, popupArt, PanelColor);
            else CmtImage.CreateSolidImage(panel, PanelColor);
            var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.97f)), "출석 보상", 52, Color.black);
            title.fontStyle = FontStyles.Bold;
            if (popupArt != null) PopupSkin.RibbonTitle(panel, title, 0.6f);

            // 칸 7개: 위 4개, 아래 3개. 보상이 큰 7일째는 두 칸 너비
            const float left = 0.06f, w = 0.22f, h = 0.29f;
            for (int i = 0; i < 7; i++)
            {
                int col = i % 4;
                float x0 = left + col * w, x1 = x0 + (i == 6 ? w * 2f : w), y1 = i < 4 ? 0.84f : 0.54f;
                var slot = AdUi.Rect($"Day{i + 1}", panel, new Vector2(x0 + 0.008f, y1 - h), new Vector2(x1 - 0.008f, y1));
                _slots.Add(cardArt != null ? CmtImage.CreateSlicedImage(slot, cardArt, LaterColor) : CmtImage.CreateSolidImage(slot, LaterColor));
                _dayTexts.Add(AdUi.Text(AdUi.Rect("Day", slot, new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.94f)), "", 34, DialogueStyle.BodyColor));
                _slotTexts.Add(AdUi.Text(AdUi.Rect("Reward", slot, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.68f)), "", 46, DialogueStyle.BodyColor));
                GameObject check = null;
                if (checkArt != null)
                {
                    var crt = AdUi.Rect("Check", slot, new Vector2(0.5f, 0.38f), new Vector2(0.5f, 0.38f));
                    crt.sizeDelta = new Vector2(84f, 84f);
                    CmtImage.CreateIconImage(crt, checkArt, Color.white).raycastTarget = false;
                    check = crt.gameObject;
                }
                _checks.Add(check);
            }

            _claim = AdUi.Button("ClaimButton", panel, new Vector2(0.28f, 0.06f), new Vector2(0.72f, 0.21f), art != null ? art.PrimaryButtonSprite : null, ButtonColor,
                "받기", 44, () => Claim(), out _);
            _root.gameObject.SetActive(false);
        }
    }
}
