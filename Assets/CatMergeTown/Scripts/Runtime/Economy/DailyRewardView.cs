using System.Collections.Generic;
using CatMergeTown.Ads;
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
    /// 그림이 정해지기 전이라 단색 상자로 그린다 (뒤는 딤드, 팝업 기본 규칙).
    /// </summary>
    public class DailyRewardView : MonoBehaviour
    {
        public const string RootName = "DailyRewardPopup";

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color ClaimedColor = new Color(0.78f, 0.78f, 0.78f);
        private static readonly Color TodayColor = new Color(1f, 0.82f, 0.4f);
        private static readonly Color LaterColor = new Color(0.93f, 0.89f, 0.8f);
        private static readonly Color ButtonColor = new Color(0.45f, 0.78f, 0.4f);

        public DailyRewardService Service { get; set; }
        public GoldWallet Gold { get; set; }
        public EnergyService Energy { get; set; }

        private RectTransform _root;
        private readonly List<Image> _slots = new List<Image>();
        private readonly List<TMP_Text> _slotTexts = new List<TMP_Text>();
        private Button _claim;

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
                _slots[i].color = today ? TodayColor : claimed ? ClaimedColor : LaterColor;
                var day = i < Service.Days.Count ? Service.Days[i] : default;
                _slotTexts[i].text = $"{i + 1}일\n{day.Label}{(claimed ? "\n받음" : "")}";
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
            panel.sizeDelta = new Vector2(900f, 760f);
            CmtImage.CreateSolidImage(panel, PanelColor);
            var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.97f)), "출석 보상", 52, Color.black);
            title.fontStyle = FontStyles.Bold;

            // 칸 7개: 위 4개, 아래 3개
            for (int i = 0; i < 7; i++)
            {
                int row = i < 4 ? 0 : 1;
                int col = i < 4 ? i : i - 4;
                int cols = row == 0 ? 4 : 3;
                float w = 0.9f / 4f;
                float x0 = 0.05f + (0.9f - w * cols) * 0.5f + col * w;
                float y1 = row == 0 ? 0.82f : 0.54f;
                var slot = AdUi.Rect($"Day{i + 1}", panel, new Vector2(x0 + 0.01f, y1 - 0.26f), new Vector2(x0 + w - 0.01f, y1));
                _slots.Add(CmtImage.CreateSolidImage(slot, LaterColor));
                _slotTexts.Add(AdUi.Text(AdUi.Stretch("Text", slot), "", 28, Color.black));
            }

            _claim = AdUi.Button("ClaimButton", panel, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.2f), null, ButtonColor,
                "받기", 40, () => Claim(), out _);
            _root.gameObject.SetActive(false);
        }
    }
}
