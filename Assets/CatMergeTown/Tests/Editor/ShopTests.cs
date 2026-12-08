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
            Assert.AreEqual(before + 15, _energy.Current);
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
                Assert.IsFalse(view.BuyButtons[3].interactable, "다이아 0 → 에너지 상품 비활성");

                Assert.IsTrue(view.Buy(0));
                Assert.AreEqual(20, Diamonds.Amount);
                Assert.IsTrue(view.BuyButtons[3].interactable, "다이아가 생기면 에너지 상품 활성");

                view.Close();
                Assert.IsFalse(view.IsOpen);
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
                Assert.AreEqual("다이아 0", hud.DiamondText.text);

                Diamonds.Add(5);
                Assert.AreEqual("다이아 5", hud.DiamondText.text, "다이아 변경 즉시 갱신");

                int requested = 0;
                hud.ShopRequested += () => requested++;
                hud.DiamondButton.onClick.Invoke();
                Assert.AreEqual(1, requested);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
