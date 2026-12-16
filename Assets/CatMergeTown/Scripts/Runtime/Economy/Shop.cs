using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.Energy;

namespace CatMergeTown.Economy
{
    /// <summary>상점 상품 값 종류.</summary>
    public enum ShopPrice
    {
        /// <summary>현금 결제 (지금은 가짜 결제: 누르면 바로 지급).</summary>
        Money,

        /// <summary>다이아로 산다.</summary>
        Diamonds,

        /// <summary>공짜 (12-15 상점 하루 선물, 하루 1번).</summary>
        Free,

        /// <summary>보상형 광고를 보고 받는다 (12-15 상점 하루 선물, 하루 1번). 광고 제거 30일이면 바로 받는다.</summary>
        Ad,
    }

    /// <summary>상점 상품 1개 (12-08 로드맵 3차, 결제는 가짜).</summary>
    public sealed class ShopProduct
    {
        public string Id;
        public string Name;
        public ShopPrice PriceType;

        /// <summary>현금 상품 = 원 단위 표시 가격, 다이아 상품 = 다이아 수.</summary>
        public int Price;

        public int GiveDiamonds;
        public int GiveEnergy;

        /// <summary>하루 횟수를 세는 상품이면 그 종류 (12-14). DiamondEnergy = 살수록 두 배, EnergyChest = 하루 1번.</summary>
        public DailyPurchase? Daily;

        public string PriceLabel => LabelFor(Price);

        public string LabelFor(int price) => PriceType == ShopPrice.Free ? "무료" : PriceType == ShopPrice.Ad ? DevOffers.AdLabel : PriceType == ShopPrice.Money ? $"{price:N0}원" : CatMergeTown.Hud.CurrencyIcons.DiamondAmount(price); // 12-11 A33 아이콘+숫자, 12-12 게임 글꼴에 원화 기호가 없어 □ 로 깨져 "원" 으로
    }

    /// <summary>
    /// 상점 (12-08 로드맵 3차). 다이아 묶음(현금, 지금은 가짜 결제)과 에너지(다이아)를 판다.
    /// 실제 결제 연동(6차)은 Money 상품의 결제 성공 콜백에서 Grant 만 부르면 된다.
    /// 다이아 묶음 가격·양은 가십하버 등 머지 게임 상점의 1,200원 ≈ 20개 비율을 참고한 제안값.
    /// </summary>
    public sealed class ShopService
    {
        // 12-15 상점 하루 선물 (가십하버 상점 하루 특가 3칸 중 공짜·광고 칸). 매일 상점에 올 이유. 현금이 아니라 심사·결제와 무관.
        // 양: 공짜 = 에너지 10 (하루 줍는 에너지의 약 3%), 광고 = 다이아 2 (가장 작은 다이아 묶음 20개의 10%, 가십하버 광고 칸 = 보석 10 ≈ 첫 묶음 100개의 10%).
        public static readonly ShopProduct FreeGift = new ShopProduct { Id = "free_gift", Name = "오늘의 선물 (에너지 10)", PriceType = ShopPrice.Free, GiveEnergy = 10, Daily = DailyPurchase.FreeGift };
        public static readonly ShopProduct AdGift = new ShopProduct { Id = "ad_gift", Name = "광고 선물 (다이아 2)", PriceType = ShopPrice.Ad, GiveDiamonds = 2, Daily = DailyPurchase.AdGift };

        public static readonly ShopProduct[] DefaultProducts =
        {
            FreeGift,
            AdGift,
            new ShopProduct { Id = "dia_s", Name = "다이아 한 줌", PriceType = ShopPrice.Money, Price = 1200, GiveDiamonds = 20 },
            new ShopProduct { Id = "dia_m", Name = "다이아 주머니", PriceType = ShopPrice.Money, Price = 5900, GiveDiamonds = 110 },
            new ShopProduct { Id = "dia_l", Name = "다이아 상자", PriceType = ShopPrice.Money, Price = 12000, GiveDiamonds = 240 },
            new ShopProduct { Id = "energy_s", Name = "에너지 35", PriceType = ShopPrice.Diamonds, Price = 5, GiveEnergy = 35, Daily = DailyPurchase.DiamondEnergy },
            new ShopProduct { Id = "energy_l", Name = "에너지 상자 60 (하루 1번)", PriceType = ShopPrice.Diamonds, Price = 12, GiveEnergy = 60, Daily = DailyPurchase.EnergyChest },
        };

        private readonly Dictionary<string, int> _bought = new Dictionary<string, int>();

        public IReadOnlyList<ShopProduct> Products { get; }
        public EnergyService Energy { get; set; }

        /// <summary>현금 상품을 가짜 결제로 바로 지급한다 (실결제 연동 전). false이면 스토어에서 확인된 주문만 지급한다.</summary>
        public static bool GameIapEnabled => false;
        public static ShopService ForGame(EnergyService energy, bool dev) =>
            new ShopService(energy) { MoneyEnabled = GameIapEnabled, FakePayments = GameIapEnabled && dev };
        private bool MoneyEnabled { get; set; } = true;
        public bool FakePayments { get; set; } = true;

        /// <summary>오늘 산 횟수 (에너지 팝업의 광고·충전 횟수와 같은 것). 없으면 처음 값 그대로.</summary>
        public Func<AdDailyLimits> Daily { get; set; }

        private int BoughtToday(ShopProduct p) => p.Daily.HasValue ? Daily?.Invoke()?.GetBought(p.Daily.Value) ?? 0 : 0;

        /// <summary>지금 가격 (다이아로 사는 작은 에너지는 하루 안에서 살수록 두 배).</summary>
        public int PriceOf(ShopProduct p) =>
            p.Daily == DailyPurchase.DiamondEnergy ? AdDailyLimits.DoubledPrice(p.Price, BoughtToday(p)) : p.Price;

        /// <summary>오늘은 다 샀다 (하루 1번 상품).</summary>
        public bool SoldOutToday(ShopProduct p) => p.Daily.HasValue && p.Daily != DailyPurchase.DiamondEnergy && p.Daily != DailyPurchase.GoldEnergy && BoughtToday(p) > 0;

        /// <summary>광고 칸이 쓸 광고 (팝업 광고와 같은 것). 없으면 광고 칸은 못 누른다.</summary>
        public Func<AdRewardService> Ads { get; set; }

        /// <summary>광고 칸: 광고를 끝까지 보면 지급한다. false = 광고를 띄우지 않았다.</summary>
        public bool StartAd(ShopProduct p, Action<AdWatchOutcome> done)
        {
            var ads = Ads?.Invoke();
            if (p == null || p.PriceType != ShopPrice.Ad || ads == null || !CanBuy(p)) return false;
            ads.Watch(AdType.ShopGift, () => CanBuy(p), () => { Grant(p); return true; }, done);
            return true;
        }

        /// <summary>실제 결제 (출시 설정 빌드). 없거나 아직 연결되지 않았으면 현금 상품은 "준비 중".</summary>
        public IPaymentStore Payments { get; set; }
        public PurchaseLedger Ledger { get; set; } = new PurchaseLedger();

        /// <summary>결제한 상품을 지급했다 → 바로 저장하고 서버에 올린다.</summary>
        public event Action<ShopProduct> PaidDelivered;

        private bool IsRealMoney(ShopProduct p) => p != null && p.PriceType == ShopPrice.Money && !FakePayments;

        /// <summary>현금 상품인데 지금 결제할 수 없다.</summary>
        public bool PaymentNotReady(ShopProduct p) => IsRealMoney(p) && (Payments == null || !Payments.Ready || string.IsNullOrWhiteSpace(Payments.PriceText(p.Id)));

        /// <summary>실제 결제 창을 연다. 지급은 영수증 확인 뒤 DeliverPaid 가 한다.</summary>
        public bool StartPayment(ShopProduct p, Action<PaymentResult> done)
        {
            if (!IsRealMoney(p) || !CanBuy(p)) return false;
            Payments.Buy(p.Id, done);
            return true;
        }

        /// <summary>확인된 결제를 지급한다. true = 지급했음(또는 이미 지급함) → 구글에 완료를 알려도 된다.</summary>
        public bool DeliverPaid(string productId, string orderId)
        {
            if (string.IsNullOrEmpty(orderId)) return false;
            if (Ledger.Contains(orderId)) return true;
            ShopProduct p = null;
            foreach (var x in Products) if (x.Id == productId && x.PriceType == ShopPrice.Money) p = x;
            if (productId == StarterBundle.Product.Id) p = StarterBundle.Product; // 48시간이 지난 뒤 확정돼도 준다
            if (p == null) p = Offers?.PaidProduct(productId);
            if (p == null || (p.GiveEnergy > 0 && Energy == null)) return false;
            Ledger.Add(orderId); // 바로 뒤 지급과 같은 저장에 들어간다
            GrantInternal(p, true);
            Telemetry.GameEvents.Log("paid_delivered", ("product", p.Id));
            PaidDelivered?.Invoke(p);
            return true;
        }

        public string PriceLabelOf(ShopProduct p)
        {
            if (Offers != null && Offers.Owns(p) && !Offers.CanBuy(p)) return Offers.Price(p);
            if (PaymentNotReady(p)) return "준비 중";
            if (SoldOutToday(p)) return "내일 또 와요";
            return IsRealMoney(p) ? Payments.PriceText(p.Id) : p.LabelFor(PriceOf(p));
        }

        public event Action<ShopProduct> Purchased;

        /// <summary>스타터 번들 (12-11 5-8). 있으면 열려 있는 동안 상점 맨 위에 뜬다.</summary>
        public DevOffers Offers { get; set; }
        public StarterBundle Starter { get; set; }

        /// <summary>지금 상점에 보이는 상품 (열린 스타터 번들 + 기본 상품).</summary>
        public IReadOnlyList<ShopProduct> VisibleProducts
        {
            get
            {
                bool starter = Starter != null && Starter.IsActive;
                if (MoneyEnabled && !starter && Offers == null) return Products;
                var list = new List<ShopProduct>();
                if (starter) list.Add(StarterBundle.Product);
                if (Offers != null) list.AddRange(Offers.Visible());
                list.AddRange(Products);
                if (!MoneyEnabled) list.RemoveAll(p => p.PriceType == ShopPrice.Money);
                return list;
            }
        }

        public ShopService(EnergyService energy = null, IReadOnlyList<ShopProduct> products = null)
        {
            Energy = energy;
            Products = products != null && products.Count > 0 ? products : DefaultProducts;
        }

        public bool CanBuy(ShopProduct p)
        {
            if (!MoneyEnabled && p?.PriceType == ShopPrice.Money) return false;
            if (p == null) return false;
            if (Offers != null && Offers.Owns(p) && !Offers.CanBuy(p)) return false;
            if (p.GiveEnergy > 0 && Energy == null) return false;
            if (ReferenceEquals(p, StarterBundle.Product) && (Starter == null || !Starter.IsActive)) return false;
            if (SoldOutToday(p)) return false;
            if (p.PriceType == ShopPrice.Free) return true;
            if (p.PriceType == ShopPrice.Ad) { var ads = Ads?.Invoke(); return ads != null && ads.CanWatch(AdType.ShopGift); }
            return p.PriceType == ShopPrice.Money ? FakePayments || (!PaymentNotReady(p) && !Payments.Busy) : Diamonds.CanAfford(PriceOf(p));
        }

        /// <summary>산다. 다이아 상품은 다이아를 쓰고, 현금 상품은 (가짜) 결제 뒤 지급한다.</summary>
        public bool TryBuy(ShopProduct p)
        {
            if (!CanBuy(p) || IsRealMoney(p) || p.PriceType == ShopPrice.Ad) { Offers?.Log("purchase_failed",p?.Id); return false; } // 실제 결제는 StartPayment, 광고 칸은 StartAd
            Offers?.Log("purchase_start",p.Id);
            if (p.PriceType == ShopPrice.Diamonds && !Diamonds.TrySpend(PriceOf(p))) return false;
            Grant(p);
            return true;
        }

        public bool TryBuy(string id)
        {
            foreach (var p in VisibleProducts) if (p.Id == id) return TryBuy(p);
            return false;
        }

        /// <summary>상품 지급 (실결제 성공 콜백에서도 부른다).</summary>
        public void Grant(ShopProduct p) => GrantInternal(p, false);

        private void GrantInternal(ShopProduct p, bool confirmed)
        {
            if (Offers != null && Offers.Owns(p))
            {
                if (!confirmed && !Offers.CanBuy(p)) return;
                Offers.Tick();
                Offers.Record(p);
            }
            if (p.GiveDiamonds > 0) Diamonds.Add(p.GiveDiamonds);
            if (p.GiveEnergy > 0) Energy?.Grant(p.GiveEnergy);
            if (p.Daily.HasValue) Daily?.Invoke()?.RecordBought(p.Daily.Value);
            _bought[p.Id] = BoughtCount(p.Id) + 1;
            if (ReferenceEquals(p, StarterBundle.Product)) Starter?.MarkBought(); // 한 번만
            Offers?.Log("purchase_success",p.Id,p.PriceType+" "+PriceOf(p));
            Telemetry.GameEvents.Log("shop_buy", ("product", p.Id), ("price_type", p.PriceType.ToString()), ("price", PriceOf(p)));
            Purchased?.Invoke(p);
        }

        public int BoughtCount(string id) => id != null && _bought.TryGetValue(id, out int n) ? n : 0;
    }
}
