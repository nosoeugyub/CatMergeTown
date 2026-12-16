using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Hud;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-08 로드맵 3차: 상점(테스트 결제). 다이아 상품은 가짜 결제로 바로 지급, 에너지 상품은 다이아로 산다.</summary>
    public class ShopTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void AdsOnlyGame_HidesAndBlocksCashButKeepsGifts(bool dev)
        {
            var shop = ShopService.ForGame(_energy, dev);
            Assert.IsFalse(shop.FakePayments);
            CollectionAssert.Contains(shop.VisibleProducts, ShopService.FreeGift);
            CollectionAssert.Contains(shop.VisibleProducts, ShopService.AdGift);
            foreach (var p in ShopService.DefaultProducts)
            {
                if (p.PriceType != ShopPrice.Money) continue;
                CollectionAssert.DoesNotContain(shop.VisibleProducts, p);
                Assert.IsFalse(shop.CanBuy(p));
                Assert.IsFalse(shop.TryBuy(p));
                Assert.IsFalse(shop.StartPayment(p, null));
            }
        }

        private GameConfig _config;
        private EnergyService _energy;

        [SetUp]
        public void SetUp()
        {
            var store = new MemoryDiamondStore();
            store.Save(0); // 처음 지급(StartAmount) 없이 0 에서 시작
            Diamonds.Store = store;
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _energy = new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());
        }

        [TearDown]
        public void TearDown()
        {
            Diamonds.Store = null;
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void 현금_상품은_가짜_결제로_다이아를_준다()
        {
            var shop = new ShopService(_energy);
            ShopProduct bought = null;
            shop.Purchased += p => bought = p;
            Assert.IsTrue(shop.TryBuy("dia_s"));
            Assert.AreEqual(20, Diamonds.Amount);
            Assert.AreEqual("dia_s", bought.Id);
            Assert.AreEqual(1, shop.BoughtCount("dia_s"));

            shop.FakePayments = false;
            Assert.IsFalse(shop.TryBuy("dia_m"), "실결제 연동 전에는 가짜 결제를 끄면 살 수 없다");
            foreach (var p in shop.Products)
                Assert.AreEqual(p.PriceType == ShopPrice.Money, shop.PriceLabelOf(p) == "준비 중", p.Id + ": 출시판에서 현금 상품만 준비 중");
            Assert.AreEqual(20, Diamonds.Amount);
        }

        [Test]
        public void 에너지_상품은_다이아로_사고_모자라면_못_산다()
        {
            var shop = new ShopService(_energy);
            int before = _energy.Current;
            Assert.IsFalse(shop.TryBuy("energy_s"), "다이아 0");
            Assert.AreEqual(before, _energy.Current);

            Diamonds.Add(7);
            Assert.IsTrue(shop.TryBuy("energy_s"));
            Assert.AreEqual(2, Diamonds.Amount);
            Assert.AreEqual(before + 35, _energy.Current);
            Assert.IsFalse(shop.TryBuy("없는상품"));
        }

        [Test]
        public void 상점_팝업_버튼으로_사면_버튼_상태가_바뀐다()
        {
            var go = new GameObject("ShopTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = go.AddComponent<ShopView>();
                view.Service = new ShopService(_energy);
                view.Open();
                Assert.IsTrue(view.IsOpen);
                Assert.AreEqual(ShopService.DefaultProducts.Length, view.BuyButtons.Count);
                StringAssert.Contains("테스트 결제", view.Notice);
                int dia = System.Array.IndexOf(ShopService.DefaultProducts, System.Array.Find(ShopService.DefaultProducts, p => p.Id == "dia_s"));
                int small = System.Array.IndexOf(ShopService.DefaultProducts, System.Array.Find(ShopService.DefaultProducts, p => p.Id == "energy_s"));
                Assert.IsFalse(view.BuyButtons[small].interactable, "다이아 0 → 에너지 상품 비활성");

                Assert.IsTrue(view.Buy(dia));
                Assert.AreEqual(20, Diamonds.Amount);
                Assert.IsTrue(view.BuyButtons[small].interactable, "다이아가 생기면 에너지 상품 활성");

                view.Close();
                Assert.IsFalse(view.IsOpen);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ───────── 12-15 상점 칸 아이콘 ─────────

        [Test]
        public void 상품_그림이_있으면_칸에_아이콘_없으면_글자만()
        {
            var go = new GameObject("ShopIconTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = go.AddComponent<ShopView>();
                view.Service = new ShopService(_energy);
                view.Open();
                foreach (var p in ShopService.DefaultProducts)
                {
                    var row = go.transform.Find($"{ShopView.RootName}/Panel/Row_{p.Id}");
                    Assert.IsNotNull(row, p.Id);
                    var icon = row.Find("Icon");
                    if (ShopView.IconFor(p) != null)
                    {
                        Assert.IsNotNull(icon, $"{p.Id} 그림이 있으면 아이콘");
                        Assert.AreSame(ShopView.IconFor(p), icon.GetComponent<UnityEngine.UI.Image>().sprite);
                    }
                    else Assert.IsNull(icon, $"{p.Id} 그림이 없으면 빈 아이콘 칸을 만들지 않는다");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void 상점_그림_이름은_상품_ID_와_같다()
        {
            Assert.IsNotNull(ShopView.IconFor(new ShopProduct { Id = "energy_pack" }), "있는 그림");
            Assert.IsNull(ShopView.IconFor(new ShopProduct { Id = "없는상품" }));
            Assert.IsNull(ShopView.IconFor(null));
        }

        // ───────── 12-15 상점 하루 선물 (공짜 칸·광고 칸) ─────────

        [Test]
        public void 하루_선물_공짜칸은_하루_한번_다음날_다시()
        {
            var today = new System.DateTime(2026, 12, 15, 10, 0, 0);
            var limits = new CatMergeTown.Ads.AdDailyLimits(_config, () => today, new CatMergeTown.Ads.MemoryAdDailyStore());
            var shop = new ShopService(_energy) { Daily = () => limits };
            Assert.AreSame(ShopService.FreeGift, shop.VisibleProducts[0], "상점 맨 위 (스타터가 없을 때)");
            Assert.AreEqual("무료", shop.PriceLabelOf(ShopService.FreeGift));
            int before = _energy.Current;
            Assert.IsTrue(shop.TryBuy("free_gift"));
            Assert.AreEqual(before + 10, _energy.Current);
            Assert.AreEqual(0, Diamonds.Amount, "다이아를 쓰지 않는다");
            Assert.IsFalse(shop.TryBuy("free_gift"), "하루 한 번");
            Assert.AreEqual("내일 또 와요", shop.PriceLabelOf(ShopService.FreeGift));
            today = today.AddDays(1);
            Assert.IsTrue(shop.TryBuy("free_gift"), "다음 날 다시");
        }

        [Test]
        public void 하루_선물_광고칸은_광고를_끝까지_봐야_받고_하루_한번()
        {
            var today = new System.DateTime(2026, 12, 15, 10, 0, 0);
            var limits = new CatMergeTown.Ads.AdDailyLimits(_config, () => today, new CatMergeTown.Ads.MemoryAdDailyStore());
            var result = CatMergeTown.Ads.AdWatchOutcome.Busy;
            var ads = new CatMergeTown.Ads.FakeAdService(() => 3f);
            var rewards = new CatMergeTown.Ads.AdRewardService(_config, ads, limits);
            var shop = new ShopService(_energy) { Daily = () => limits };
            var gift = ShopService.AdGift;
            Assert.IsFalse(shop.CanBuy(gift), "광고가 없으면 못 누른다");
            shop.Ads = () => rewards;
            Assert.IsTrue(shop.CanBuy(gift));
            Assert.IsFalse(shop.TryBuy(gift), "광고 칸은 TryBuy 로 바로 받지 않는다");

            Assert.IsTrue(shop.StartAd(gift, r => result = r));
            ads.Close();
            Assert.AreEqual(CatMergeTown.Ads.AdWatchOutcome.Cancelled, result);
            Assert.AreEqual(0, Diamonds.Amount, "끝까지 안 보면 없음");

            Assert.IsTrue(shop.StartAd(gift, r => result = r));
            ads.Tick(3f);
            Assert.AreEqual(CatMergeTown.Ads.AdWatchOutcome.Rewarded, result);
            Assert.AreEqual(2, Diamonds.Amount);
            Assert.AreEqual(1, limits.GetCount(CatMergeTown.Ads.AdType.ShopGift));
            Assert.IsFalse(shop.CanBuy(gift), "하루 한 번");
            Assert.IsFalse(shop.StartAd(gift, _ => { }));
            today = today.AddDays(1);
            Assert.IsTrue(shop.CanBuy(gift), "다음 날 다시");
        }

        // ───────── 12-14 에너지 값: 하루 안에서 살수록 두 배 ─────────

        [Test]
        public void 작은_에너지는_살수록_두배_큰_상자는_하루_한번_다음날_처음_값()
        {
            var today = new System.DateTime(2026, 12, 14, 10, 0, 0);
            var limits = new CatMergeTown.Ads.AdDailyLimits(_config, () => today, new CatMergeTown.Ads.MemoryAdDailyStore());
            var shop = new ShopService(_energy) { Daily = () => limits };
            var small = System.Array.Find(ShopService.DefaultProducts, p => p.Id == "energy_s");
            var chest = System.Array.Find(ShopService.DefaultProducts, p => p.Id == "energy_l");
            Assert.AreEqual(_config.diamondEnergyCost, small.Price, "팝업과 같은 첫 값");
            Assert.AreEqual(_config.diamondEnergyAmount, small.GiveEnergy, "팝업과 같은 양");

            Diamonds.Add(5 + 10 + 12 + 19);
            Assert.IsTrue(shop.TryBuy("energy_s"));
            Assert.AreEqual(10, shop.PriceOf(small));
            Assert.IsTrue(shop.TryBuy("energy_s"));
            Assert.AreEqual(20, shop.PriceOf(small));
            Assert.AreEqual(12, shop.PriceOf(chest), "상자는 값이 안 오른다");
            Assert.IsTrue(shop.TryBuy("energy_l"));
            Assert.AreEqual(19, Diamonds.Amount);
            Assert.IsFalse(shop.TryBuy("energy_s"), "20 이 모자라다");
            Assert.IsFalse(shop.TryBuy("energy_l"), "상자는 하루 1번");
            Assert.AreEqual(19, Diamonds.Amount, "못 사면 다이아가 안 나간다");
            StringAssert.Contains("내일", shop.PriceLabelOf(chest));

            today = today.AddDays(1);
            Assert.AreEqual(5, shop.PriceOf(small), "다음 날 처음 값");
            Assert.IsTrue(shop.CanBuy(chest));
        }

        // ───────── 12-11 5-8 스타터 번들 ─────────

        private static GameDatabase FeatureDb(GameConfig config)
        {
            string T(string f) => System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", f));
            var db = GameDatabase.FromCsv(config, T("items.csv"), T("generators.csv"), T("villages.csv"), T("orders.csv"), T("start_board.csv"));
            db.Features = FeatureTable.FromCsv(T("features.csv"));
            return db;
        }

        [Test]
        public void 스타터_번들은_V02에_처음_들어가면_48시간_열리고_한번만_산다()
        {
            var now = new System.DateTime(2026, 12, 11, 0, 0, 0, System.DateTimeKind.Utc);
            var store = new MemoryStarterBundleStore();
            var starter = new StarterBundle(store, () => now);
            var shop = new ShopService(_energy) { Starter = starter };
            var db = FeatureDb(_config);
            Assert.AreEqual("V02", db.Features.Get(FeatureTable.StarterBundle).VillageId, "12-15 V05→V02 (상점 열림과 같이)");

            Assert.IsFalse(starter.Reach(db, "V01"), "V01 에서는 안 열림");
            Assert.AreEqual(ShopService.DefaultProducts.Length, shop.VisibleProducts.Count);
            Assert.IsFalse(shop.CanBuy(StarterBundle.Product));

            Assert.IsTrue(starter.Reach(db, "V02"));
            Assert.IsFalse(starter.Reach(db, "V03"), "한 번만 시작");
            Assert.AreSame(StarterBundle.Product, shop.VisibleProducts[0], "맨 위에 뜬다");
            StringAssert.Contains("48:00 남음", starter.RowLabel());

            now = now.AddHours(47);
            Assert.IsTrue(starter.IsActive);
            int energy = _energy.Current;
            Assert.IsTrue(shop.TryBuy("starter"));
            Assert.AreEqual(100, Diamonds.Amount);
            Assert.AreEqual(energy + 120, _energy.Current);
            Assert.IsFalse(starter.IsActive, "한 번 사면 끝");
            Assert.IsFalse(shop.TryBuy("starter"));

            var reloaded = new StarterBundle(store, () => now);
            Assert.IsTrue(reloaded.Started && reloaded.Bought, "저장된다");
        }

        [Test]
        public void 스타터_번들은_48시간이_지나면_사라진다()
        {
            var now = new System.DateTime(2026, 12, 11, 0, 0, 0, System.DateTimeKind.Utc);
            var starter = new StarterBundle(new MemoryStarterBundleStore(), () => now);
            var shop = new ShopService(_energy) { Starter = starter };
            starter.Reach(FeatureDb(_config), "V07");
            Assert.IsTrue(starter.IsActive, "V02 를 지나 처음 닿아도 열린다");

            var go = new GameObject("ShopStarterTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = go.AddComponent<ShopView>();
                view.Service = shop;
                view.Open();
                Assert.AreEqual(ShopService.DefaultProducts.Length + 1, view.BuyButtons.Count);
                view.Close();

                now = now.AddHours(48.01);
                Assert.IsFalse(starter.IsActive);
                view.Open();
                Assert.AreEqual(ShopService.DefaultProducts.Length, view.BuyButtons.Count, "다시 열면 번들 줄이 없다");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void 다이아_가격은_글자_대신_아이콘과_숫자로_그린다()
        {
            // 12-11 A33: "다이아 10" → [다이아 그림]10. TMP 가 태그를 그림 한 칸으로 그리는지 실제 텍스트로 확인
            StringAssert.DoesNotContain("다이아", CurrencyIcons.DiamondAmount(10));
            var go = new GameObject("DiamondTagTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var t = new GameObject("Label", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
                t.transform.SetParent(go.transform, false);
                t.rectTransform.sizeDelta = new Vector2(400, 100);
                t.font = TMPro.TMP_Settings.defaultFontAsset;
                t.text = "10";
                t.ForceMeshUpdate(true, true);
                Assert.AreEqual(2, t.textInfo.characterCount, "숫자만 (TMP 준비 확인)");
                t.text = CurrencyIcons.DiamondAmount(10);
                t.ForceMeshUpdate(true, true);
                Assert.AreEqual(3, t.textInfo.characterCount, "그림 1 + 숫자 2");
                Assert.AreEqual(TMPro.TMP_TextElementType.Sprite, t.textInfo.characterInfo[0].elementType);
                Assert.AreEqual(CurrencyIcons.SpriteAssetName, t.textInfo.characterInfo[0].textElement.textAsset.name);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void 상단_다이아_칸은_잔액을_보여주고_누르면_상점을_요청한다()
        {
            var go = new GameObject("HudTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var gold = new GameObject("Gold", typeof(RectTransform)).GetComponent<RectTransform>();
                gold.SetParent(go.transform, false);
                var slot = new GameObject("RestoreBar", typeof(RectTransform)).GetComponent<RectTransform>();
                slot.SetParent(go.transform, false);
                slot.gameObject.SetActive(false);

                var hud = go.AddComponent<TopHudView>();
                hud.SetRoots(gold, slot);
                hud.BuildUi();
                Assert.IsTrue(slot.gameObject.activeSelf);
                Assert.AreEqual("0", hud.DiamondText.text, "재화는 아이콘+숫자만 (12-11 규칙 1)");
                // 12-11 A01: 다이아 칸 바탕 = 다이아 막대(Art/UI/ui_hud_diamond, 골드 막대와 같은 틀)
                Assert.AreEqual(CurrencyIcons.DiamondBarName, CurrencyIcons.DiamondBar().name);
                Assert.AreEqual(CurrencyIcons.DiamondName, CurrencyIcons.Diamond().name);
                Assert.AreSame(CurrencyIcons.DiamondBar(), slot.Find("DiamondBackground").GetComponent<UnityEngine.UI.Image>().sprite, "옛 복구율 바(망치·집) 대신 다이아 막대");

                Diamonds.Add(5);
                Assert.AreEqual("5", hud.DiamondText.text, "다이아 변경 즉시 갱신");

                int requested = 0;
                hud.ShopRequested += () => requested++;
                hud.DiamondButton.onClick.Invoke();
                Assert.AreEqual(1, requested);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ShopCardsKeepPurchaseIndexAndShowQuantities()
        {
            var host = new GameObject("ShopCards", typeof(RectTransform), typeof(Canvas));
            var now = System.DateTimeOffset.UtcNow;
            var store = new MemoryStarterBundleStore();
            store.Save(new StarterBundleState { startedAtUnix = now.ToUnixTimeSeconds() - 60 });
            var offers = new DevOffers(new DevOffers.State(), _energy, () => "V02", () => now, s => {}, d => {});
            try
            {
                var view = host.AddComponent<ShopView>();
                view.Service = new ShopService(_energy) { Offers = offers, Starter = new StarterBundle(store, () => now.UtcDateTime) };
                view.Open();
                var products = view.Service.VisibleProducts;
                Assert.AreEqual(10, products.Count);
                var rects = new System.Collections.Generic.List<Rect>();
                for (int i = 0; i < products.Count; i++)
                {
                    var p = products[i];
                    var card = (RectTransform)host.transform.Find($"ShopPopup/Panel/Row_{p.Id}");
                    Assert.AreSame(card, view.BuyButtons[i].transform.parent, p.Id);
                    Assert.IsNotNull(ShopView.IconFor(p), p.Id);
                    var bounds = new Rect(card.anchoredPosition - card.sizeDelta / 2, card.sizeDelta);
                    foreach (var other in rects) Assert.IsFalse(bounds.Overlaps(other), p.Id);
                    rects.Add(bounds);
                    var name = card.Find("Name").GetComponent<TMPro.TMP_Text>().text;
                    if (p.GiveDiamonds > 0) StringAssert.Contains(p.GiveDiamonds.ToString(), name, p.Id);
                    if (p.GiveEnergy > 0) StringAssert.Contains(p.GiveEnergy.ToString(), name, p.Id);
                    if (p.Id == "dia_m") view.BuyButtons[i].onClick.Invoke();
                }
                Assert.AreEqual(110, Diamonds.Amount);
                now = now.AddHours(49);
                view.Open();
                Assert.AreEqual(9, view.BuyButtons.Count);
                Assert.IsNull(host.transform.Find("ShopPopup/Panel/Row_starter"));
            }
            finally { offers.Stop(); Object.DestroyImmediate(host); }
        }

    }
}
