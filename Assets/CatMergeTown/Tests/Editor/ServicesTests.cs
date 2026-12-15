using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CatMergeTown.Ads;
using CatMergeTown.Cloud;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Data;
using CatMergeTown.Save;
using CatMergeTown.Services;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>실제 결제·영수증 확인·서버 저장 규칙 (SDK 없이 확인되는 부분).</summary>
    public class ServicesTests
    {
        private sealed class FakeStore : IPaymentStore
        {
            public bool Ready { get; set; } = true;
            public bool Busy => Done != null;
            public Action<PaymentResult> Done;
            public string PriceText(string id) => "990원";
            public void Buy(string id, Action<PaymentResult> done) => Done = done;
            public void SetDelivery(Func<string, string, bool> deliver) { }
        }

        private sealed class FakeBackend : ICloudBackend
        {
            public string Saved;
            public int Saves;
            public bool LoseAnswer;
            public bool IsRecoverable => true;
            public Task SignInAsync() => Task.CompletedTask;
            public Task<string> LoadAsync() => Task.FromResult(Saved);
            public Task SaveAsync(string json)
            {
                Saved = json;
                Saves++;
                return LoseAnswer ? Task.FromException(new TimeoutException()) : Task.CompletedTask;
            }
            public Task DeleteAccountAsync() { Saved = null; return Task.CompletedTask; }
        }

        private GameConfig _config;
        private ShopService _shop;
        private string _ledger = "";

        [SetUp]
        public void SetUp()
        {
            var diamonds = new MemoryDiamondStore();
            diamonds.Save(0);
            Diamonds.Store = diamonds;
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _ledger = "";
            _shop = new ShopService(new EnergyService(_config, () => 0d, new MemoryEnergyStateStore()))
            {
                FakePayments = false,
                Ledger = new PurchaseLedger(() => _ledger, v => _ledger = v),
            };
        }

        [TearDown]
        public void TearDown()
        {
            Diamonds.Store = null;
            UnityEngine.Object.DestroyImmediate(_config);
        }

        private ShopProduct Product(string id)
        {
            foreach (var p in _shop.Products) if (p.Id == id) return p;
            return null;
        }

        // ───────── 결제 ─────────

        [Test]
        public void SettingsContact_OnlyPublishedValuesAreUsable()
        {
            var c = new ServicesConfig();
            Assert.IsFalse(c.HasPrivacyPage);
            Assert.IsFalse(c.HasSupportEmail);
            c.privacyPolicyUrl = "http://example.org/privacy";
            c.supportEmail = "me@example.org?cc=other@example.org";
            Assert.IsFalse(c.HasPrivacyPage);
            Assert.IsFalse(c.HasSupportEmail);
            c.privacyPolicyUrl = "https://example.org/privacy";
            c.supportEmail = "help+town@example.org";
            Assert.IsTrue(c.HasPrivacyPage);
            Assert.IsTrue(c.HasSupportEmail);
        }

        [Test]
        public void 실제_결제는_확인된_뒤에만_지급하고_같은_결제는_한_번만_준다()
        {
            var store = new FakeStore();
            _shop.Payments = store;
            var p = Product("dia_s");
            Assert.AreEqual("990원", _shop.PriceLabelOf(p));
            Assert.IsFalse(_shop.TryBuy("dia_s"), "실제 결제는 바로 지급하지 않는다");
            Assert.IsTrue(_shop.StartPayment(p, _ => { }));
            Assert.AreEqual(0, Diamonds.Amount);
            Assert.IsFalse(_shop.CanBuy(p), "결제 중에는 또 누를 수 없다");

            int delivered = 0;
            _shop.PaidDelivered += _ => delivered++;
            Assert.IsTrue(_shop.DeliverPaid("dia_s", "token-1"));
            Assert.IsTrue(_shop.DeliverPaid("dia_s", "token-1"), "이미 준 결제도 완료로 알린다");
            Assert.AreEqual(20, Diamonds.Amount);
            Assert.AreEqual(1, delivered);
            Assert.IsTrue(_shop.DeliverPaid("dia_s", "token-2"));
            Assert.AreEqual(40, Diamonds.Amount);
            Assert.IsFalse(_shop.DeliverPaid("없는상품", "token-3"));
            Assert.IsFalse(_shop.DeliverPaid("energy_s", "token-4"), "다이아 상품은 현금 결제로 줄 수 없다");
            Assert.IsFalse(_shop.DeliverPaid("dia_s", ""));
            Assert.AreEqual(40, Diamonds.Amount);
        }

        [Test]
        public void 결제가_연결되지_않으면_준비_중()
        {
            _shop.Payments = new FakeStore { Ready = false };
            var p = Product("dia_s");
            Assert.AreEqual("준비 중", _shop.PriceLabelOf(p));
            Assert.IsFalse(_shop.StartPayment(p, _ => { }));
        }

        // ───────── 영수증 ─────────

        private static byte[] Der(byte tag, params byte[][] parts)
        {
            var body = new List<byte>();
            foreach (var p in parts) body.AddRange(p);
            var all = new List<byte> { tag };
            if (body.Count < 0x80) all.Add((byte)body.Count);
            else { all.Add(0x82); all.Add((byte)(body.Count >> 8)); all.Add((byte)body.Count); }
            all.AddRange(body);
            return all.ToArray();
        }

        private static byte[] DerInt(byte[] v)
        {
            if (v[0] < 0x80) return Der(0x02, v);
            return Der(0x02, new byte[] { 0 }, v);
        }

        [Serializable] private class Outer { public string Payload; }
        [Serializable] private class Inner { public string json; public string signature; }

        [Test]
        public void 구글_서명이_맞는_영수증만_통과한다()
        {
            using (var rsa = new RSACryptoServiceProvider(2048))
            {
                var pub = rsa.ExportParameters(false);
                var algorithm = new byte[] { 0x30, 0x0d, 0x06, 0x09, 0x2a, 0x86, 0x48, 0x86, 0xf7, 0x0d, 0x01, 0x01, 0x01, 0x05, 0x00 };
                string key = Convert.ToBase64String(Der(0x30, algorithm,
                    Der(0x03, new byte[] { 0 }, Der(0x30, DerInt(pub.Modulus), DerInt(pub.Exponent)))));

                string Receipt(string json, string signed) => JsonUtility.ToJson(new Outer
                {
                    Payload = JsonUtility.ToJson(new Inner
                    {
                        json = json,
                        signature = Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(signed), "SHA1")),
                    }),
                });
                string Json(string pkg, string id, int state) =>
                    $"{{\"orderId\":\"GPA.1\",\"packageName\":\"{pkg}\",\"productId\":\"{id}\",\"purchaseState\":{state},\"purchaseToken\":\"tok\"}}";

                string good = Json("com.a", "dia_s", 0);
                Assert.IsTrue(GoogleReceipt.TryVerify(Receipt(good, good), key, "com.a", "dia_s", out var purchase, out var error), error);
                Assert.AreEqual("tok", purchase.purchaseToken);

                Assert.IsFalse(GoogleReceipt.TryVerify(Receipt(Json("com.a", "dia_l", 0), good), key, "com.a", "dia_l", out _, out _), "내용을 바꾸면 서명이 깨진다");
                Assert.IsFalse(GoogleReceipt.TryVerify(Receipt(good, good), key, "com.b", "dia_s", out _, out _), "다른 앱");
                Assert.IsFalse(GoogleReceipt.TryVerify(Receipt(good, good), key, "com.a", "dia_m", out _, out _), "다른 상품");
                string pending = Json("com.a", "dia_s", 4);
                Assert.IsFalse(GoogleReceipt.TryVerify(Receipt(pending, pending), key, "com.a", "dia_s", out _, out _), "아직 확정 안 됨");
                Assert.IsFalse(GoogleReceipt.TryVerify("{}", key, "com.a", "dia_s", out _, out _), "빈 영수증");
                Assert.IsFalse(GoogleReceipt.TryVerify(Receipt(good, good), "", "com.a", "dia_s", out _, out _), "키 없음");
            }
        }

        // ───────── 서버 저장 ─────────

        private static SaveData Progressed(int villages)
        {
            var d = new SaveData();
            if (d.progress == null) d.progress = new Villages.VillageProgressState();
            for (int i = 1; i <= villages; i++) d.progress.completedIds.Add($"V{i:00}");
            return d;
        }

        private static CloudSync Sync(FakeBackend b, SaveData d, string[] revision) =>
            new CloudSync(b, () => d, () => 1000, () => revision[0], v => revision[0] = v);

        [Test]
        public void 서버가_비었으면_올리고_간격을_지킨다()
        {
            var b = new FakeBackend();
            var rev = new[] { "" };
            var sync = Sync(b, Progressed(1), rev);
            Assert.IsFalse(sync.UploadIfNeededAsync(0, true).Result, "서버 확인 전에는 올리지 않는다");
            Assert.AreEqual(SyncChoice.Upload, sync.StartAsync().Result);
            Assert.IsTrue(sync.UploadIfNeededAsync(0).Result);
            sync.MarkDirty();
            Assert.IsFalse(sync.UploadIfNeededAsync(10).Result, "간격 안");
            Assert.IsTrue(sync.UploadIfNeededAsync(10, true).Result, "결제·앱 내리기는 바로");
            Assert.AreEqual(2, b.Saves);
            Assert.AreEqual(SyncChoice.Upload, Sync(b, Progressed(1), rev).StartAsync().Result, "같은 폰은 다시 켜도 묻지 않는다");
        }

        [Test]
        public void 새_폰은_받고_둘_다_진행이_있으면_묻는다()
        {
            var b = new FakeBackend();
            var first = Sync(b, Progressed(3), new[] { "" });
            first.StartAsync().Wait();
            first.UploadIfNeededAsync(0).Wait();

            var fresh = Sync(b, new SaveData(), new[] { "" });
            Assert.AreEqual(SyncChoice.Download, fresh.StartAsync().Result);
            Assert.AreEqual(3, fresh.Remote.completedVillages);

            var other = Sync(b, Progressed(1), new[] { "" });
            Assert.AreEqual(SyncChoice.Ask, other.StartAsync().Result);
            other.MarkDirty();
            Assert.IsFalse(other.UploadIfNeededAsync(0, true).Result, "고르기 전에는 서버를 덮어쓰지 않는다");
            Assert.AreEqual(1, b.Saves);
        }

        [Test]
        public void 올린_뒤_답을_못_받아도_같은_폰으로_안다()
        {
            var b = new FakeBackend { LoseAnswer = true };
            var rev = new[] { "" };
            var sync = Sync(b, Progressed(1), rev);
            sync.StartAsync().Wait();
            Assert.Throws<AggregateException>(() => sync.UploadIfNeededAsync(0).Wait());
            Assert.AreEqual(SyncChoice.Upload, Sync(b, Progressed(1), rev).StartAsync().Result);
        }

        [Test]
        public void 읽을_수_없는_서버_저장본은_덮어쓰지_않는다()
        {
            var b = new FakeBackend { Saved = "{\"format\":99}" };
            var sync = Sync(b, Progressed(1), new[] { "" });
            Assert.Throws<AggregateException>(() => sync.StartAsync().Wait());
            sync.MarkDirty();
            Assert.IsFalse(sync.UploadIfNeededAsync(0, true).Result);
        }

        [Test]
        public void 저장본을_담아_다시_풀면_값이_같다()
        {
            // 이 컴퓨터의 게임 값을 건드리므로 끝나면 되돌린다
            var before = CloudSnapshot.Capture(Progressed(0), 0);
            string path = Path.Combine(Application.temporaryCachePath, "cloud_test", "save.json");
            try
            {
                PlayerPrefs.SetInt("cmt.diamond", 77);
                PlayerPrefs.SetString("cmt.home.V03", "a,b");
                var json = CloudSnapshot.Capture(Progressed(2), 5).ToJson();
                PlayerPrefs.SetInt("cmt.diamond", 1);
                PlayerPrefs.DeleteKey("cmt.home.V03");
                PlayerPrefs.SetString("cmt.home.V04", "다른 진행");

                Assert.IsTrue(CloudSnapshot.TryParse(json, out var s));
                Assert.AreEqual(77, s.diamonds);
                s.Apply(new AtomicFileSaveStorage(path));
                Assert.AreEqual(77, PlayerPrefs.GetInt("cmt.diamond"));
                Assert.AreEqual("a,b", PlayerPrefs.GetString("cmt.home.V03"));
                Assert.IsFalse(PlayerPrefs.HasKey("cmt.home.V04"), "이 폰에만 있던 값은 남지 않는다");
                Assert.AreEqual(2, new GameSaveService(new AtomicFileSaveStorage(path)).Data.progress.completedIds.Count);
            }
            finally
            {
                before.Apply(new AtomicFileSaveStorage(path));
                Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        [Test]
        public void PaidOffersUseStorePricesAndSurviveDelayedDelivery()
        {
            var now = DateTimeOffset.UtcNow;
            var village = "V02";
            var state = new DevOffers.State();
            var offers = new DevOffers(state, _shop.Energy, () => village, () => now, s => {}, d => {});
            _shop.Offers = offers;
            try
            {
                var pack = offers.PaidProduct("energy_pack");
                var pass = offers.PaidProduct("skip_30");
                Assert.IsNull(offers.PaidProduct("season_30"));
                Assert.NotNull(pack);
                Assert.NotNull(pass);
                Assert.IsFalse(_shop.CanBuy(pack));
                Assert.AreEqual("준비 중", _shop.PriceLabelOf(pass));
                _shop.Payments = new FakeStore();
                Assert.AreEqual("990원", _shop.PriceLabelOf(pack));
                Assert.IsFalse(_shop.TryBuy(pack));
                int before = _shop.Energy.Current;
                village = null;
                Assert.IsTrue(_shop.DeliverPaid("energy_pack", "qa-pack"));
                Assert.IsTrue(_shop.DeliverPaid("energy_pack", "qa-pack"));
                Assert.AreEqual(before + 400, _shop.Energy.Current);
                Assert.IsTrue(_shop.DeliverPaid("skip_30", "qa-skip"));
                long expires = state.expires;
                Assert.IsTrue(_shop.DeliverPaid("skip_30", "qa-skip"));
                Assert.AreEqual(expires, state.expires);
                Assert.IsTrue(offers.CanSkip(AdType.ShopGift));
                Assert.IsFalse(_shop.DeliverPaid("season_30", "qa-hold"));
                village = "V02";
                Assert.IsFalse(_shop.CanBuy(pack));
                now = now.AddDays(1);
                Assert.IsTrue(_shop.CanBuy(pack));
                Assert.IsFalse(_shop.CanBuy(pass));
                now = now.AddDays(30);
                Assert.IsTrue(_shop.CanBuy(pass));
                Assert.AreNotEqual(DevOffers.Key, DevOffers.PaidKey);
            }
            finally { offers.Stop(); }
        }

        [Test]
        public void ShopGiftHasIndependentAdPlacement()
        {
            var cfg = new ServicesConfig { adUnitBubble = "ca-app-pub-1/2" };
            Assert.IsTrue(cfg.UsesTestAds(AdType.ShopGift));
            cfg.adUnitShopGift = "ca-app-pub-1/3";
            Assert.AreEqual(cfg.adUnitShopGift, cfg.AdUnit(AdType.ShopGift));
            Assert.AreEqual(cfg.adUnitBubble, cfg.AdUnit(AdType.BubbleUnlock));
        }

        [Test]
        public void 실제_광고는_출시판_스토어_패키지에서만()
        {
            var c = new ServicesConfig { adUnitEnergy = "ca-app-pub-1/2" };
            const string qa = "com.catmergetown.releaseqa1215";
            Assert.AreEqual("ca-app-pub-1/2", c.AdUnitForBuild(AdType.EnergyRefill, true, ServicesConfig.StorePackage));
            Assert.AreEqual(ServicesConfig.TestRewardedAdUnit, c.AdUnitForBuild(AdType.EnergyRefill, false, ServicesConfig.StorePackage), "개발판");
            Assert.AreEqual(ServicesConfig.TestRewardedAdUnit, c.AdUnitForBuild(AdType.EnergyRefill, true, qa), "QA 별도 패키지");
            Assert.AreEqual(ServicesConfig.TestRewardedAdUnit, c.AdUnitForBuild(AdType.CooldownReset, true, ServicesConfig.StorePackage), "빈 칸");
        }

        [Test]
        public void 저장된_광고_설정은_실제_단위_5개()
        {
            var c = ServicesConfig.Parse(UnityEngine.Resources.Load<UnityEngine.TextAsset>(ServicesConfig.ResourcePath).text);
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (AdType t in Enum.GetValues(typeof(AdType)))
            {
                Assert.IsFalse(c.UsesTestAds(t), t.ToString());
                StringAssert.IsMatch(@"^ca-app-pub-\d+/\d+$", c.AdUnit(t));
                Assert.IsTrue(seen.Add(c.AdUnit(t)), "자리마다 다른 단위: " + t);
            }
        }

        // ───────── 설정 ─────────

        [Test]
        public void 설정이_비면_테스트_광고만_나오고_결제와_서버는_꺼진다()
        {
            var c = ServicesConfig.Parse("");
            foreach (AdType t in Enum.GetValues(typeof(AdType))) Assert.IsTrue(c.UsesTestAds(t));
            Assert.IsFalse(c.CanVerifyReceipts);
            Assert.IsFalse(c.cloudSave);
            Assert.AreEqual("ca-app-pub-1/2", ServicesConfig.Parse("{\"adUnitEnergy\":\"ca-app-pub-1/2\"}").AdUnit(AdType.EnergyRefill));
        }
    }
}
