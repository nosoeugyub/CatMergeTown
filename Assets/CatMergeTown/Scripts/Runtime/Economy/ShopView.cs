using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Economy
{
    /// <summary>
    /// 상점 팝업 (12-08 로드맵 3차). 상단 HUD 다이아 칸을 누르면 열린다.
    /// 위: 보유 다이아. 가운데: 상품 줄(이름 · 가격 버튼). 아래: [닫기]. 결제는 가짜 (누르면 바로 지급, "테스트 결제" 표시).
    /// 틀·버튼은 광고 팝업과 같은 그림 (12-12 A30). 그림이 없으면 단색 상자 (뒤는 딤드).
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        public const string RootName = "ShopPopup";
        private const string RowSpriteName = "ui_bubble_task"; // 상품 줄 카드 (크림 종이)

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color RowColor = new Color(0.95f, 0.91f, 0.82f);
        private static readonly Color BuyColor = new Color(0.45f, 0.78f, 0.4f);
        private static readonly Color CloseColor = new Color(0.85f, 0.85f, 0.85f);

        public ShopService Service { get; set; }

        private RectTransform _root;
        private TMP_Text _balance;
        private TMP_Text _notice;
        private readonly List<Button> _buyButtons = new List<Button>();
        private readonly List<TMP_Text> _priceTexts = new List<TMP_Text>();
        private int _builtCount;
        private readonly List<ShopProduct> _rendered = new List<ShopProduct>();
        private readonly List<TMP_Text> _names = new List<TMP_Text>();
        private string _recommended;
        private ShopProduct _pending;
        private float _nextRefresh;
        private bool Changed(IReadOnlyList<ShopProduct> rows)
        {
            if (rows.Count != _builtCount) return true;
            for(int i=0;i<rows.Count;i++) if(rows[i]!=_rendered[i]) return true;
            return false;
        }
        private void Update()
        {
            if(!IsOpen || Service==null || (Service.Offers==null && Service.Payments==null) || Time.unscaledTime<_nextRefresh) return;
            _nextRefresh=Time.unscaledTime+1f;
            if(Changed(Service.VisibleProducts)) Open(); else Refresh();
        }
        private TMP_Text _starterName;
        private static readonly Color StarterColor = new Color(1f, 0.86f, 0.55f);

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public IReadOnlyList<Button> BuyButtons => _buyButtons;
        public string Notice => _notice != null ? _notice.text : null;

        public void Open()
        {
            if (Service == null) return;
            _pending = null;
            _recommended = Service.Offers?.Recommend();
            if (_root != null && Changed(Service.VisibleProducts)) // 12-11 스타터 번들이 열리거나 끝나면 다시 만든다
            {
                if (Application.isPlaying) Destroy(_root.gameObject); else DestroyImmediate(_root.gameObject);
                _root = null;
                _names.Clear(); _rendered.Clear();
                _buyButtons.Clear();
                _priceTexts.Clear();
            }
            Build();
            foreach(var item in _rendered) Service.Offers?.Log("offer_view",item.Id,item.Id==_recommended ? "highlight" : "normal");
            _notice.text = Service.FakePayments ? "테스트 결제: 실제로 돈이 나가지 않아요" : "";
            Refresh();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (_root.parent == transform) transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>i 번째 상품을 산다 (버튼과 같은 동작).</summary>
        public bool Buy(int index)
        {
            var products = Service?.VisibleProducts;
            if (products == null || index < 0 || index >= products.Count) return false;
            var p = products[index];
            if (IsOpen && Changed(products)) { Open(); return false; }
            Service.Offers?.Log("offer_click",p.Id);
            if (Service.Offers != null && Service.Offers.Owns(p) && _pending != p && Service.CanBuy(p))
            {
                _pending=p;
                _notice.text = p.Id=="season_30" ? "유료 추가 총 50 에너지와 25 다이아 · 한 번 더 누르면 테스트 구매" :
                    p.Id=="skip_30" ? "에너지·생산기·방울·마을 보상 시청 생략 · 한 번 더 누르면 테스트 구매" :
                    "한 번 더 누르면 테스트 구매합니다";
                Refresh();
                return false;
            }
            _pending=null;
            if (p.PriceType == ShopPrice.Ad)
            {
                bool started = Service.StartAd(p, r =>
                {
                    if (_notice == null) return;
                    _notice.text = r == AdWatchOutcome.Rewarded ? $"{p.Name} 받았어요" : r == AdWatchOutcome.LimitReached ? "오늘 광고를 다 봤어요" : "광고를 끝까지 보면 받아요";
                    Refresh();
                });
                if (!started) { _notice.text = Service.SoldOutToday(p) ? "오늘은 이미 받았어요" : "지금은 광고를 볼 수 없어요"; Refresh(); }
                return false; // 지급은 광고를 끝까지 본 뒤
            }
            if (Service.StartPayment(p, r => OnPaymentFinished(p, r)))
            {
                _notice.text = "결제 창을 여는 중이에요";
                Refresh();
                return false; // 지급은 결제가 확인된 뒤
            }
            bool soldOut = Service.SoldOutToday(p);
            bool ok = Service.TryBuy(p);
            if (_notice != null)
                _notice.text = ok ? (p.PriceType == ShopPrice.Free ? $"{p.Name} 받았어요. 내일 또 와요" : p.Daily == DailyPurchase.DiamondEnergy ? $"{p.Name} 받았어요. 값은 내일 다시 싸져요" : $"{p.Name} 받았어요") : soldOut ? (p.PriceType == ShopPrice.Free ? "오늘은 이미 받았어요" : "오늘은 이미 샀어요") : p.PriceType == ShopPrice.Diamonds ? "다이아가 모자라요" : "지금은 살 수 없어요";
            Refresh();
            return ok;
        }

        private void OnPaymentFinished(ShopProduct p, PaymentResult r)
        {
            if (_root == null) return; // 결제하는 동안 화면이 바뀌었다
            if (IsOpen && Changed(Service.VisibleProducts)) Open();
            _notice.text = r == PaymentResult.Paid ? $"{p.Name} 받았어요"
                : r == PaymentResult.Cancelled ? "결제를 취소했어요"
                : r == PaymentResult.Pending ? "결제를 확인하고 있어요. 끝나면 자동으로 들어와요"
                : "결제하지 못했어요. 조금 뒤에 다시 해 주세요";
            Refresh();
        }

        private void Refresh()
        {
            if (_root == null || Service == null) return;
            _balance.text = $"보유 {CatMergeTown.Hud.CurrencyIcons.DiamondAmount(Diamonds.Amount)}";
            var products = Service.VisibleProducts;
            for (int i = 0; i < _buyButtons.Count && i < products.Count; i++)
            {
                _buyButtons[i].interactable = Service.CanBuy(products[i]);
                var p = products[i];
                _priceTexts[i].text = _pending == p ? "구매 확인" : Service.PriceLabelOf(p);
                if (Service.Offers != null && Service.Offers.Owns(p))
                {
                    _names[i].text = Service.Offers.Description(p);
                    _names[i].color = _recommended==p.Id && Service.CanBuy(p) ? new Color32(24,113,55,255) : new Color32(88,49,28,255);
                }
            }
            if (_starterName != null && Service.Starter != null) _starterName.text = Service.Starter.RowLabel();
        }

        /// <summary>상품 그림: Resources/CatMergeTown/BM/{상품 ID}.png. 없으면 null (글자만).</summary>
        public static Sprite IconFor(ShopProduct p) => p == null ? null : Resources.Load<Sprite>("CatMergeTown/BM/" + p.Id);

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            FullBleedRect.Attach(_root);
            CmtImage.CreateSolidImage(_root, DimColor);

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(900f, 1300f);
            // 12-12 A30: 단색 상자 → 다른 창과 같은 틀·버튼 (그림은 같은 오브젝트의 광고 팝업이 갖고 있다. 없으면 예전 단색)
            var art = GetComponent<AdPopupController>();
            var popupArt = art != null ? art.PopupSprite : null;
            var buyArt = art != null ? art.PrimaryButtonSprite : null;
            var closeArt = art != null ? art.SecondaryButtonSprite : null;
            var rowArt = popupArt != null ? CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(RowSpriteName) : null;
            if (popupArt != null) CmtImage.CreateSlicedImage(panel, popupArt, PanelColor);
            else CmtImage.CreateSolidImage(panel, PanelColor);
            var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.92f), new Vector2(0.95f, 0.99f)), "상점", 56, Color.black);
            title.fontStyle = FontStyles.Bold;
            if (popupArt != null) PopupSkin.RibbonTitle(panel, title, 0.5f);
            _balance = AdUi.Text(AdUi.Rect("Balance", panel, new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.92f)), "", 36, new Color(0.2f, 0.35f, 0.7f));

            var products = Service.VisibleProducts;
            int n = products.Count;
            _builtCount = n;
            _starterName = null;
            float top = 0.84f, bottom = 0.2f, h = (top - bottom) / Mathf.Max(1, n);
            for (int i = 0; i < n; i++)
            {
                var p = products[i];
                float y1 = top - i * h, y0 = y1 - h + 0.01f;
                var row = AdUi.Rect($"Row_{p.Id}", panel, new Vector2(0.05f, y0), new Vector2(0.95f, y1));
                if (rowArt != null) CmtImage.CreateSlicedImage(row, rowArt, RowColor);
                else CmtImage.CreateSolidImage(row, RowColor);
                var nameText = AdUi.Text(AdUi.Rect("Name", row, new Vector2(0.04f, 0f), new Vector2(0.58f, 1f)), p.Name, 36, Color.black, TextAnchor.MiddleLeft);
                if (ReferenceEquals(p, StarterBundle.Product)) { _starterName = nameText; var bg = row.GetComponent<UnityEngine.UI.Image>(); if (bg != null) bg.color = StarterColor; }
                _rendered.Add(p);
                _names.Add(nameText);
                bool offer = Service.Offers != null && Service.Offers.Owns(p);
                var artIcon = IconFor(p);
                if (offer || artIcon != null) // 12-15 모든 상품: 상품 ID 와 같은 이름의 그림이 있으면 칸 왼쪽에 (Docs/아트요청_12-15_상점아이콘.md)
                {
                    CmtImage.CreateIconImage(AdUi.Rect("Icon",row,new Vector2(.015f,.05f),new Vector2(.12f,.95f)),artIcon,Color.clear).raycastTarget=false;
                    nameText.rectTransform.anchorMin = new Vector2(.13f,0);
                }
                if (offer)
                {
                    nameText.fontStyle = FontStyles.Bold;
                    CmtText.Fit(nameText, TextSlots.ShopOffer);
                    nameText.fontSizeMax = 29;
                }
                int index = i;
                _buyButtons.Add(AdUi.Button("BuyButton", row, new Vector2(0.6f, 0.15f), new Vector2(0.97f, 0.85f), buyArt, BuyColor,
                    Service.PriceLabelOf(p), 34, () => Buy(index), out var priceText));
                _priceTexts.Add(priceText);
            }

            _notice = AdUi.Text(AdUi.Rect("Notice", panel, new Vector2(0.05f, 0.13f), new Vector2(0.95f, 0.19f)), "", 28, new Color(0.35f, 0.35f, 0.35f));
            AdUi.Button("CloseButton", panel, new Vector2(0.3f, 0.02f), new Vector2(0.7f, 0.11f), closeArt, CloseColor, "닫기", 38, Close, out _);
            _root.gameObject.SetActive(false);
        }
    }
}
