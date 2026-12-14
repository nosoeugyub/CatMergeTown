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

        public string LabelFor(int price) => PriceType == ShopPrice.Money ? $"{price:N0}원" : CatMergeTown.Hud.CurrencyIcons.DiamondAmount(price); // 12-11 A33 아이콘+숫자, 12-12 게임 글꼴에 원화 기호가 없어 □ 로 깨져 "원" 으로
    }

    /// <summary>
    /// 상점 (12-08 로드맵 3차). 다이아 묶음(현금, 지금은 가짜 결제)과 에너지(다이아)를 판다.
    /// 실제 결제 연동(6차)은 Money 상품의 결제 성공 콜백에서 Grant 만 부르면 된다.
    /// 다이아 묶음 가격·양은 가십하버 등 머지 게임 상점의 1,200원 ≈ 20개 비율을 참고한 제안값.
    /// </summary>
    public sealed class ShopService
    {
        public static readonly ShopProduct[] DefaultProducts =
        {
            new ShopProduct { Id = "dia_s", Name = "다이아 한 줌", PriceType = ShopPrice.Money, Price = 1200, GiveDiamonds = 20 },
            new ShopProduct { Id = "dia_m", Name = "다이아 주머니", PriceType = ShopPrice.Money, Price = 5900, GiveDiamonds = 110 },
            new ShopProduct { Id = "dia_l", Name = "다이아 상자", PriceType = ShopPrice.Money, Price = 12000, GiveDiamonds = 240 },
            new ShopProduct { Id = "energy_s", Name = "에너지 35", PriceType = ShopPrice.Diamonds, Price = 5, GiveEnergy = 35, Daily = DailyPurchase.DiamondEnergy },
            new ShopProduct { Id = "energy_l", Name = "에너지 상자 60 (하루 1번)", PriceType = ShopPrice.Diamonds, Price = 12, GiveEnergy = 60, Daily = DailyPurchase.EnergyChest },
        };

        private readonly Dictionary<string, int> _bought = new Dictionary<string, int>();

        public IReadOnlyList<ShopProduct> Products { get; }
        public EnergyService Energy { get; set; }

        /// <summary>현금 상품을 가짜 결제로 바로 지급한다 (실결제 연동 전). false 면 Money 상품은 사지 못한다.</summary>
        public bool FakePayments { get; set; } = true;

        /// <summary>오늘 산 횟수 (에너지 팝업의 광고·충전 횟수와 같은 것). 없으면 처음 값 그대로.</summary>
        public Func<AdDailyLimits> Daily { get; set; }

        private int BoughtToday(ShopProduct p) => p.Daily.HasValue ? Daily?.Invoke()?.GetBought(p.Daily.Value) ?? 0 : 0;

        /// <summary>지금 가격 (다이아로 사는 작은 에너지는 하루 안에서 살수록 두 배).</summary>
        public int PriceOf(ShopProduct p) =>
            p.Daily == DailyPurchase.DiamondEnergy ? AdDailyLimits.DoubledPrice(p.Price, BoughtToday(p)) : p.Price;

        /// <summary>오늘은 다 샀다 (하루 1번 상품).</summary>
        public bool SoldOutToday(ShopProduct p) => p.Daily == DailyPurchase.EnergyChest && BoughtToday(p) > 0;

        /// <summary>현금 상품인데 아직 결제가 없다 (출시 설정 빌드, 실결제 연동 전).</summary>
        public bool PaymentNotReady(ShopProduct p) => p != null && p.PriceType == ShopPrice.Money && !FakePayments;

        public string PriceLabelOf(ShopProduct p) => PaymentNotReady(p) ? "준비 중" : Offers != null && Offers.Owns(p) ? Offers.Price(p) : SoldOutToday(p) ? "내일 또 와요" : p.LabelFor(PriceOf(p));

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
                if (!starter && Offers == null) return Products;
                var list = new List<ShopProduct>();
                if (starter) list.Add(StarterBundle.Product);
                if (Offers != null) list.AddRange(Offers.Visible());
                list.AddRange(Products);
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
            if (p == null) return false;
            if (Offers != null && Offers.Owns(p) && !Offers.CanBuy(p)) return false;
            if (p.GiveEnergy > 0 && Energy == null) return false;
            if (ReferenceEquals(p, StarterBundle.Product) && (Starter == null || !Starter.IsActive)) return false;
            if (SoldOutToday(p)) return false;
            return p.PriceType == ShopPrice.Money ? FakePayments : Diamonds.CanAfford(PriceOf(p));
        }

        /// <summary>산다. 다이아 상품은 다이아를 쓰고, 현금 상품은 (가짜) 결제 뒤 지급한다.</summary>
        public bool TryBuy(ShopProduct p)
        {
            if (!CanBuy(p)) { Offers?.Log("purchase_failed",p?.Id); return false; }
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
        public void Grant(ShopProduct p)
        {
            if (Offers != null && Offers.Owns(p))
            {
                if (!Offers.CanBuy(p)) return;
                Offers.Record(p);
            }
            if (p.GiveDiamonds > 0) Diamonds.Add(p.GiveDiamonds);
            if (p.GiveEnergy > 0) Energy?.Grant(p.GiveEnergy);
            if (p.Daily.HasValue) Daily?.Invoke()?.RecordBought(p.Daily.Value);
            _bought[p.Id] = BoughtCount(p.Id) + 1;
            if (ReferenceEquals(p, StarterBundle.Product)) Starter?.MarkBought(); // 한 번만
            Offers?.Log("purchase_success",p.Id,p.PriceType+" "+PriceOf(p));
            Purchased?.Invoke(p);
        }

        public int BoughtCount(string id) => id != null && _bought.TryGetValue(id, out int n) ? n : 0;
    }
}
