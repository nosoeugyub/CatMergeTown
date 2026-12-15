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
    /// 상품 카드는 종류별로 나누어 배치하고 구매는 원래 상품 순서로 처리한다.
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
            if(!IsOpen || Service==null || (Service.Offers==null && Service.Payments==null && Service.Starter==null) || Time.unscaledTime<_nextRefresh) return;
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
                _root.gameObject.SetActive(false);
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
            FitPanel();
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
                if (!Service.FakePayments)
                {
                    _notice.text = "한 번 더 누르면 Google Play 결제 창이 열려요";
                    Refresh();
                    return false;
                }
                _notice.text = p.Id=="season_30" ? "유료 추가 총 50 에너지와 25 다이아 · 한 번 더 누르면 테스트 구매" :
                    p.Id=="skip_30" ? "보상 광고 5종 시청 생략 · 한 번 더 누르면 테스트 구매" :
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
            if (_starterName != null && Service.Starter != null) _starterName.text = Service.Starter.RowLabel() + $"\n다이아 {StarterBundle.Product.GiveDiamonds} + 에너지 {StarterBundle.Product.GiveEnergy}";
        }

        /// <summary>상품 그림: Resources/CatMergeTown/BM/{상품 ID}.png. 없으면 null (글자만).</summary>
        public static Sprite IconFor(ShopProduct p) => p == null ? null : Resources.Load<Sprite>("CatMergeTown/BM/" + p.Id);

        // 화면 순서와 구매 인덱스를 분리한다. 이벤트와 결제는 항상 서비스의 원래 순서를 따른다.
        private static int Shelf(string id)
        {
            switch (id)
            {
                case "free_gift": case "ad_gift": case "energy_l": return 0;
                case "energy_s": case "energy_pack": return 2;
                case "dia_s": case "dia_m": case "dia_l": return 3;
                default: return 1;
            }
        }

        private RectTransform _panel;
        private static readonly Color Ink = new Color32(90, 51, 26, 255);
        private static readonly Color Pine = new Color32(32, 99, 72, 255);
        private static readonly string[] Sections = { "오늘의 혜택", "특별 상품", "에너지 충전", "다이아" };

        private void LateUpdate()
        {
            if (IsOpen) FitPanel();
        }

        private void FitPanel()
        {
            var size = _root.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            var scale = Mathf.Min(1f, (size.x - 28) / _panel.sizeDelta.x, (size.y - 104) / _panel.sizeDelta.y);
            _panel.localScale = Vector3.one * Mathf.Max(.01f, scale);
        }

        private static RectTransform At(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = AdUi.Rect(name, parent, Vector2.up, Vector2.up);
            rt.sizeDelta = new Vector2(w,h);
            rt.anchoredPosition = new Vector2(x + w / 2, -y - h / 2);
            return rt;
        }

        private static TMP_Text Label(RectTransform rect, string value, int size, Color color, bool bold = true)
        {
            var t = AdUi.Text(rect, value, size, color);
            if (bold) t.fontStyle = FontStyles.Bold;
            t.raycastTarget = false;
            CmtText.Fit(t, TextSlots.ShopOffer);
            return t;
        }

        private static string Caption(ShopProduct p)
        {
            switch (p.Id)
            {
                case "free_gift": case "energy_s": return $"에너지 {p.GiveEnergy}";
                case "ad_gift": return $"다이아 {p.GiveDiamonds}";
                case "energy_l": return $"에너지 {p.GiveEnergy} · 하루 1회";
                case "dia_s": case "dia_m": case "dia_l": return $"다이아 {p.GiveDiamonds}";
                default: return p.Name;
            }
        }

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            var dim = AdUi.Stretch("Dim", _root);
            FullBleedRect.Attach(dim);
            CmtImage.CreateSolidImage(dim, DimColor);
            var products = Service.VisibleProducts;
            _builtCount = products.Count;
            _starterName = null;
            var counts = new int[4];
            foreach (var p in products) counts[Shelf(p.Id)]++;
            var tops = new float[4];
            float y = 122;
            for (int s = 0; s < counts.Length; ++s)
            {
                if (counts[s] == 0) continue;
                tops[s] = y;
                y += 342;
            }
            const float width = 980, left = 40, inner = width - left * 2, gap = 10;
            _panel = AdUi.Rect("Panel", _root, Vector2.one * .5f, Vector2.one * .5f);
            _panel.sizeDelta = new Vector2(width, y + 107);
            var art = GetComponent<AdPopupController>();
            var paper = CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(RowSpriteName);
            AdUi.Image(_panel, art != null ? art.PopupSprite : null, PanelColor);
            var title = AdUi.Text(At("Title", _panel, 290, 6, 400, 74), "상점", 54, Ink);
            title.fontStyle = FontStyles.Bold;
            PopupSkin.RibbonTitle(_panel, title, .47f);
            _balance = Label(At("Balance", _panel, 40, 29, 211, 68), "", 32, Ink);
            var close = AdUi.Button("CloseButton", _panel, Vector2.up, Vector2.up, art != null ? art.SecondaryButtonSprite : null,
                CloseColor, "닫기", 30, Close, out _);
            var closeRt = (RectTransform)close.transform;
            closeRt.sizeDelta = new Vector2(96,96);
            closeRt.anchoredPosition = new Vector2(width - 62, -56);
            PopupSkin.CloseBadge(close);

            for (int s = 0; s < counts.Length; ++s)
            {
                if (counts[s] == 0) continue;
                var top = tops[s];
                var rule = new Color32(201, 150, 94, 150);
                foreach (float x in new[]{ left + 16, width / 2 + 127 })
                    CmtImage.CreateSolidImage(At("Divider", _panel, x, top+30, 307, 3), rule).raycastTarget = false;
                Label(At("Section_"+s, _panel, 365, top, 250, 60), Sections[s], 35, Ink);
            }

            var slots = new int[4];
            for (int i = 0; i < products.Count; ++i)
            {
                var p = products[i];
                int s = Shelf(p.Id), col = slots[s]++;
                if (s == 2 && counts[s] == 2) col = p.Id == "energy_s" ? 0 : 1;
                float w = (inner + gap) / counts[s] - gap;
                var card = At("Row_"+p.Id, _panel, left + col*(w + gap), tops[s]+58, w, 282);
                bool starter = p.Id == "starter";
                bool offer = Service.Offers != null && Service.Offers.Owns(p);
                bool wide = counts[s] <= 2;
                var bg = AdUi.Image(card, paper, RowColor);
                if (starter) bg.color = StarterColor;
                else if (s == 3) bg.color = new Color32(224,247,255,255);
                else if (p.Id == "free_gift") bg.color = new Color32(215,255,223,255);
                var sprite = IconFor(p);
                float side = starter ? 123 : p.Id == "dia_l" ? 148 : p.Id == "dia_m" ? 134 : offer ? 122 : 116;
                if (sprite != null)
                {
                    var rect = At("Icon", card, (w-side)/2, ((starter || offer ? 131 : 160)-side)/2, side, side);
                    CmtImage.CreateIconImage(rect, sprite, Color.clear).raycastTarget = false;
                }
                bool two = starter || offer;
                var name = Label(At("Name",card,14,two ? 121 : 138,w-28,two ? 65 : 48), Caption(p), two ? 28 : 32, Ink);
                if (starter) _starterName = name;
                _rendered.Add(p);
                _names.Add(name);
                float pad = wide ? 45 : 23;
                bool mint = p.PriceType != ShopPrice.Money;
                var priceArt = art == null ? null : mint ? art.SecondaryButtonSprite : art.PrimaryButtonSprite;
                int index = i;
                var button = AdUi.Button("BuyButton",card,Vector2.up,Vector2.up,priceArt,BuyColor,
                    Service.PriceLabelOf(p),33,()=>Buy(index),out var price);
                var br = (RectTransform)button.transform;
                br.sizeDelta = new Vector2(w - 2*pad, 76);
                br.anchoredPosition = new Vector2(w/2, -231);
                price.color = mint ? Pine : Ink;
                price.fontStyle = FontStyles.Bold;
                CmtText.Fit(price, TextSlots.ShopOffer);
                _buyButtons.Add(button);
                _priceTexts.Add(price);
            }
            _notice = Label(At("Notice",_panel,48,y+1,width-96,78),"",28,Ink,false);
            FitPanel();
            _root.gameObject.SetActive(false);
        }
    }
}
