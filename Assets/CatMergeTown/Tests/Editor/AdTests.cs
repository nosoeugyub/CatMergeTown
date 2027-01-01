using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-017 완료 기준: 보상형 광고(M8) 가짜 광고·광고 확인 팝업·에너지 부족 팝업.
    /// 실제 데이터 테이블(마을 1)과 GameConfig 기본값(§3)을 쓴다. 게임 시계는 가짜 기기 시계(배율 1)로 멈춰 둔다.
    /// </summary>
    public class AdTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        [TestCase(false, 1, false)]
        [TestCase(true, 0, false)]
        [TestCase(true, 1, true)]
        [TestCase(true, 2, true)]
        [TestCase(true, 6, false)]
        [TestCase(true, 10, true)]
        [TestCase(true, 14, false)]
        [TestCase(true, 16, false)]
        [TestCase(true, -2, false)]
        [TestCase(true, 5, false)]
        public void AlphaDemoPreview_UsesOnlyExactEligibleNoAdsDecisions(bool alphaDemo, int decision, bool expected)
        {
            Assert.That(AlphaPreviewPolicy.CanPreview(alphaDemo, decision), Is.EqualTo(expected));
        }

        [Test]
        public void AlphaDemoStorePackage_UsesOfficialTestUnitEvenWithProductionConfigured()
        {
            var config = new CatMergeTown.Services.ServicesConfig { adUnitEnergy = "production-placeholder" };
            var pkg = CatMergeTown.Services.ServicesConfig.StorePackage;
            Assert.That(config.AdUnitForBuild(AdType.EnergyRefill, true, pkg, true),
                Is.EqualTo(CatMergeTown.Services.ServicesConfig.TestRewardedAdUnit));
            Assert.That(config.AdUnitForBuild(AdType.EnergyRefill, true, pkg), Is.EqualTo("production-placeholder"));
        }

        private sealed class FixedAd : IAdService
        {
            private readonly AdResult _result;
            public FixedAd(AdResult result) { _result = result; }
            public bool IsShowing => false;
            public bool Show(AdType type, Action<AdResult> onFinished)
            {
                onFinished(_result);
                return true;
            }
        }

        [Test]
        public void AlphaDemoNetworkFailure_RunsLocalPreviewWithoutImmediateReward()
        {
            var preview = new FakeAdService(() => 3f);
            var mux = new OptionalAdService { AlphaPreview = preview, Inner = new FixedAd(AdResult.Failed) };
            var results = new List<AdResult>();
            Assert.That(mux.Show(AdType.EnergyRefill, results.Add), Is.True);
            Assert.That(results, Is.Empty);
            Assert.That(mux.IsShowing, Is.True);
            Assert.That(mux.Show(AdType.EnergyRefill, results.Add), Is.False);
            preview.Tick(3f);
            preview.Tick(3f);
            Assert.That(results, Is.EqualTo(new[] { AdResult.Completed }));
        }

        [Test]
        public void AlphaDemoNetworkClose_DoesNotTriggerLocalPreview()
        {
            var preview = new FakeAdService(() => 3f);
            var mux = new OptionalAdService { AlphaPreview = preview, Inner = new FixedAd(AdResult.Closed) };
            var results = new List<AdResult>();
            Assert.That(mux.Show(AdType.EnergyRefill, results.Add), Is.True);
            Assert.That(preview.IsShowing, Is.False);
            Assert.That(results, Is.EqualTo(new[] { AdResult.Closed }));
        }

        [TestCase(true, true, 68, true)]
        [TestCase(false, true, 68, false)]
        [TestCase(true, false, 68, false)]
        [TestCase(true, true, 1, false)]  // Legacy status mixes 13–18.
        [TestCase(true, true, 32, false)] // Known age 13.
        [TestCase(true, true, 64, false)] // Youth did not consent or withdrew.
        [TestCase(true, true, 76, false)] // Unexpected analytics bit.
        [TestCase(true, true, 16, false)]
        [TestCase(true, true, -2, false)]
        public void YouthNetworkAds_AreFailClosedAndUseOnlyTheExactOptIn(bool alpha, bool privacyNotice,
            int decision, bool expected)
        {
            Assert.That(YouthAdPolicy.CanRequest(alpha, privacyNotice, decision), Is.EqualTo(expected));
        }

        private const string Village1 = "V01";
        private const string WheatBasket = "wheat_basket";
        private const string ToolBox = "tool_box";

        private GameConfig _config;
        private FakeClock _clock;
        private TimeScaleConfig _timeConfig;
        private GameTimeService _time;
        private GameDatabase _db;
        private BoardModel _board;
        private EnergyService _energy;
        private GeneratorService _gen;
        private DateTime _today;
        private MemoryAdDailyStore _adStore;
        private AdDailyLimits _limits;
        private FakeAdService _fake;
        private AdRewardService _rewards;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _time = new GameTimeService(_timeConfig, false, _clock = new FakeClock(), new MemoryTimeStateStore());
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv")); // 12-04: 공구 상자·실타래 = 섬 홈 집 생산기
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));

            _board = TestBoards.Ready(_db);
            _energy = new EnergyService(_config, () => _time.Now, new MemoryEnergyStateStore()); // 첫 마을 20
            _gen = new GeneratorService(_db, _board, _energy, () => _time.Now, Village1, new MemoryGeneratorStateStore());

            _today = new DateTime(2026, 11, 28, 10, 0, 0);
            _adStore = new MemoryAdDailyStore();
            _limits = new AdDailyLimits(_config, () => _today, _adStore);
            _fake = new FakeAdService(() => _config.fakeAdSeconds);
            _rewards = new AdRewardService(_config, _fake, _limits);
        }

        [TearDown]
        public void TearDown()
        {
            _gen?.Dispose();
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_timeConfig);
        }

        [Test]
        public void ProtectedModeDisablesRewardsEvenIfWatchIsCalledDirectly()
        {
            var gated = new OptionalAdService();
            var rewards = new AdRewardService(_config, gated, _limits);
            var before = rewards.GetRemaining(AdType.EnergyRefill);
            bool granted = false;
            AdWatchOutcome? outcome = null;
            Assert.IsFalse(rewards.CanWatch(AdType.EnergyRefill));
            rewards.Watch(AdType.EnergyRefill, null, () => { granted = true; return true; }, result => outcome = result);
            Assert.IsFalse(granted);
            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.AreEqual(before, rewards.GetRemaining(AdType.EnergyRefill));

            gated.Inner = new FakeAdService(() => 0);
            Assert.IsTrue(rewards.CanWatch(AdType.EnergyRefill));
            rewards.Watch(AdType.EnergyRefill, null, () => { granted = true; return true; }, result => outcome = result);
            Assert.IsTrue(granted);
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
        }


        private void DrainEnergy()
        {
            Assert.IsTrue(_energy.TrySpend(_energy.Current));
            Assert.AreEqual(0, _energy.Current);
        }

        private void SetEnergy(int value)
        {
            DrainEnergy();
            _energy.Grant(value);
            Assert.AreEqual(value, _energy.Current);
        }

        /// <summary>끝까지 본다 = fakeAdSeconds 만큼 시간을 흘린다.</summary>
        private void WatchToEnd()
        {
            Assert.IsTrue(_fake.IsShowing, "가짜 광고가 떠 있어야 한다");
            _fake.Tick(_config.fakeAdSeconds);
            Assert.IsFalse(_fake.IsShowing);
        }

        private AdPopupController NewPopups()
        {
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var go = new GameObject("AdPopups", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var popups = go.AddComponent<AdPopupController>();
            popups.Config = _config;
            popups.Energy = _energy;
            popups.Generators = _gen;
            popups.Initialize(_rewards, _fake);
            popups.BuildUi(); // EditMode 에서는 Update 가 돌지 않으므로 직접
            return popups;
        }

        private EnergyBarView NewEnergyBar(AdPopupController popups)
        {
            var go = new GameObject("EnergyBar", typeof(RectTransform));
            go.transform.SetParent(popups.transform.parent, false);
            var bar = go.AddComponent<EnergyBarView>();
            bar.Popups = popups;
            bar.Refresh();
            return bar;
        }

        private void ClearItems()
        {
            foreach (var cell in _board.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList()) _board.Remove(cell);
        }

        private void ExhaustWheatBasket()
        {
            ClearItems(); // 칸이 모자라지 않게
            int cap = _gen.GetCapacity(WheatBasket);
            for (int i = 0; i < cap; i++) Assert.AreEqual(ProduceResult.Produced, _gen.Tap(WheatBasket));
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));
        }

        // ───────── 수치는 데이터에서 ─────────

        [Test]
        public void Config_M8Defaults()
        {
            Assert.AreEqual(5, _config.adDailyLimit, "§3 ad_daily_limit");
            Assert.AreEqual(5, _config.adEnergyReward, "M8 에너지 +5");
            Assert.AreEqual(2, _config.adStageRewardMultiplier, "M8 보상 2배");
            Assert.AreEqual(3f, _config.fakeAdSeconds, "M8 가짜 광고 3초");
        }

        [Test]
        public void ConfigAsset_HasM8Values()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(asset);
            Assert.AreEqual(5, asset.adDailyLimit);
            Assert.AreEqual(5, asset.adEnergyReward);
            Assert.AreEqual(2, asset.adStageRewardMultiplier);
            Assert.AreEqual(3f, asset.fakeAdSeconds);
        }

        // ───────── 완료 기준 1: 에너지 0 → 에너지 부족 팝업, 상점 버튼 없음 ─────────

        [Test]
        public void EnergyZero_TapGenerator_OpensShortagePopup_WithoutShopButton()
        {
            var popups = NewPopups();
            _gen.EnergyShortage += popups.HandleEnergyShortage; // 씬에서는 BoardGeneratorController.EnergyShortageTapped 경유
            DrainEnergy();

            Assert.AreEqual(ProduceResult.NoEnergy, _gen.Tap(WheatBasket));
            Assert.IsTrue(popups.IsEnergyShortageOpen, "에너지 부족 팝업이 열린다");
            Assert.AreEqual(_gen.GetCapacity(WheatBasket), _gen.GetRemaining(WheatBasket), "생산량은 그대로");

            var buttons = popups.EnergyShortagePopup.GetComponentsInChildren<Button>(true);
            CollectionAssert.AreEquivalent(new[] { "WaitButton", "AdButton", "GoldButton", "DiamondButton" }, buttons.Select(b => b.name).ToArray(),
                "선택지는 기다리기·광고·골드로 충전·다이아로 충전 (12-08 다이아 소모처)");
            var texts = popups.EnergyShortagePopup.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => t.text).ToList();
            Assert.IsFalse(texts.Any(t => t.Contains("상점") || t.Contains("구매")), "상점 버튼 없음 (12-08: 다이아 충전 버튼은 있다)");
            Assert.IsTrue(popups.ShortageAdButton.interactable);

            popups.ShortageWaitButton.onClick.Invoke();
            Assert.IsFalse(popups.IsEnergyShortageOpen, "기다리기 → 팝업 닫힘");
            Assert.AreEqual(0, _energy.Current, "기다리기는 에너지를 바꾸지 않는다");
        }

        [Test]
        public void BoardGeneratorController_RaisesEnergyShortageEvent()
        {
            var go = new GameObject("Board", typeof(RectTransform));
            _cleanup.Add(go);
            go.AddComponent<BoardView>();
            var ctrl = go.AddComponent<BoardGeneratorController>();
            var popupGo = new GameObject("AdPopups", typeof(RectTransform));
            popupGo.transform.SetParent(go.transform, false);
            var popups = popupGo.AddComponent<AdPopupController>();
            popups.GeneratorController = ctrl;
            popups.Config = _config;
            popups.Energy = _energy;
            popups.Initialize(_rewards, _fake);
            popups.ConnectToGenerators();

            // 컨트롤러의 에너지 부족 처리 → 팝업
            typeof(BoardGeneratorController)
                .GetMethod("OnEnergyShortage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(ctrl, new object[] { WheatBasket });
            Assert.IsTrue(popups.IsEnergyShortageOpen);
            Assert.IsNotNull(ctrl.CooldownAdAvailable, "쿨타임 광고 버튼 활성 조건이 연결된다");
            Assert.IsTrue(ctrl.CooldownAdAvailable());
        }

        [Test]
        public void CooldownToast_ClosesWhenAnotherPieceSelected_OrDragStarts()
        {
            // 12-06: "충전 중" 안내가 떠 있을 때 다른 조각을 누르거나, 그 생산기(아무 조각)를 끌기 시작하면 닫힌다
            var go = new GameObject("Board", typeof(RectTransform));
            _cleanup.Add(go);
            var view = go.AddComponent<BoardView>();
            var ctrl = go.AddComponent<BoardGeneratorController>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(BoardGeneratorController).GetMethod("Awake", flags).Invoke(ctrl, null); // EditMode: 직접 부른다
            typeof(BoardGeneratorController).GetMethod("OnEnable", flags).Invoke(ctrl, null);
            void ShowCooldown() => typeof(BoardGeneratorController).GetMethod("OnCooldownTapped", flags)
                .Invoke(ctrl, new object[] { new GeneratorCooldownInfo(WheatBasket, 90, true) });
            void Raise(string evt) => ((System.MulticastDelegate)typeof(BoardView).GetField(evt, flags).GetValue(view))
                ?.DynamicInvoke(BoardPiece.CreateItem(new ItemRef("A", 1)));

            ShowCooldown();
            Assert.IsTrue(ctrl.IsToastVisible, "충전 중 안내");
            Raise("PieceClicked");
            Assert.IsFalse(ctrl.IsToastVisible, "다른 조각 선택 → 닫힘");

            ShowCooldown();
            Raise("PieceDragStarted");
            Assert.IsFalse(ctrl.IsToastVisible, "끌기 시작 → 닫힘");
        }

        // ───────── 완료 기준 2: 에너지 광고 +5, 상한 5 를 넘어도 유지 ─────────

        [Test]
        public void EnergyAd_WatchedToEnd_Adds5_AndKeepsAboveCap()
        {
            SetEnergy(_config.energyMax); // 5
            AdWatchOutcome? outcome = null;
            _rewards.WatchEnergy(_energy, o => outcome = o);
            Assert.IsNull(outcome, "광고가 끝나기 전에는 결과 없음");
            Assert.AreEqual(5, _energy.Current);

            WatchToEnd();
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.AreEqual(10, _energy.Current, "5 + 5 = 10 (상한 5 를 넘어 보유)");
            Assert.AreEqual(4, _limits.GetRemaining(AdType.EnergyRefill));

            _energy.Refresh();
            Assert.AreEqual(10, _energy.Current, "자연 회복 상한 때문에 깎이지 않는다");
        }

        [Test]
        public void ShortagePopup_AdButton_FakeAdToEnd_GivesEnergy()
        {
            var popups = NewPopups();
            DrainEnergy();
            popups.OpenEnergyShortage();

            popups.ShortageAdButton.onClick.Invoke();
            Assert.IsFalse(popups.IsEnergyShortageOpen);
            Assert.IsTrue(popups.IsFakeAdOpen, "가짜 광고 화면");
            popups.RefreshUi();

            _fake.Tick(1f);
            Assert.AreEqual(0, _energy.Current, "보는 중에는 보상 없음");
            _fake.Tick(2f);
            Assert.IsFalse(popups.IsFakeAdOpen, "3초 뒤 닫힘");
            Assert.AreEqual(5, _energy.Current);
            Assert.AreEqual(4, _limits.GetRemaining(AdType.EnergyRefill));
        }

        [Test]
        public void ShortagePopup_GoldButton_SpendsGoldForEnergy()
        {
            var popups = NewPopups();
            DrainEnergy();
            popups.Gold = new GoldWallet(popups.GoldRefillPrice - 1);
            popups.OpenEnergyShortage();
            Assert.IsFalse(popups.ShortageGoldButton.interactable, "골드가 모자라면 꺼짐");
            Assert.IsFalse(popups.BuyEnergyWithGold());
            Assert.AreEqual(0, _energy.Current);

            popups.Gold.Add(1);
            popups.RefreshUi();
            Assert.IsTrue(popups.ShortageGoldButton.interactable);
            popups.ShortageGoldButton.onClick.Invoke();
            Assert.AreEqual(0, popups.Gold.Amount, "가격만큼 차감");
            Assert.AreEqual(popups.GoldRefillEnergy, _energy.Current);
            Assert.IsFalse(popups.IsEnergyShortageOpen, "충전하면 팝업이 닫힌다");
        }

        [Test]
        public void EnergyRefillPrice_DoublesWithinDay_AndResetsNextDay()
        {
            var popups = NewPopups();
            int gold = popups.GoldRefillPrice, dia = popups.DiamondEnergyCost;
            popups.Gold = new GoldWallet(gold * 3);
            Assert.IsTrue(popups.BuyEnergyWithGold());
            Assert.AreEqual(gold * 2, popups.GoldRefillPrice);
            Assert.AreEqual(dia, popups.DiamondEnergyCost, "다이아 값은 따로 센다");
            Assert.IsTrue(popups.BuyEnergyWithGold());
            Assert.AreEqual(gold * 4, popups.GoldRefillPrice);
            Assert.IsFalse(popups.BuyEnergyWithGold(), "골드 0");
            Assert.AreEqual(gold * 4, popups.GoldRefillPrice, "못 사면 값이 안 오른다");

            _limits.RecordBought(DailyPurchase.DiamondEnergy); // 상점에서 산 것도 같이 센다
            Assert.AreEqual(dia * 2, popups.DiamondEnergyCost);

            _today = _today.AddDays(1).Date;
            Assert.AreEqual(gold, popups.GoldRefillPrice, "다음 날 처음 값");
            Assert.AreEqual(dia, popups.DiamondEnergyCost);
        }

        [Test]
        public void GoldRefillPrice_FollowsVillageGoldPct()
        {
            // 12-13: 뒤 마을은 탭당 골드가 크다. 충전 가격이 그대로면 에너지 10 으로 가격보다 많이 벌어 무한 반복이 된다.
            var popups = NewPopups();
            int basePrice = popups.GoldRefillPrice;
            popups.CurrentVillage = () => new VillageRow { GoldPct = 330 };
            Assert.AreEqual((int)Math.Round(basePrice * 3.3), popups.GoldRefillPrice);
            DrainEnergy();
            popups.Gold = new GoldWallet(basePrice);
            popups.OpenEnergyShortage();
            Assert.IsFalse(popups.ShortageGoldButton.interactable, "옛 가격으로는 못 산다");
            Assert.IsFalse(popups.BuyEnergyWithGold());
        }

        [Test]
        public void ShortagePopup_DiamondButton_SpendsDiamondsForEnergy()
        {
            var store = new CatMergeTown.Economy.MemoryDiamondStore();
            CatMergeTown.Economy.Diamonds.Store = store;
            try
            {
                var popups = NewPopups();
                DrainEnergy();
                store.Save(popups.DiamondEnergyCost - 1);
                popups.OpenEnergyShortage();
                Assert.IsFalse(popups.ShortageDiamondButton.interactable, "다이아가 모자라면 꺼짐");
                Assert.IsFalse(popups.BuyEnergyWithDiamonds());
                Assert.AreEqual(0, _energy.Current);

                store.Save(popups.DiamondEnergyCost);
                popups.RefreshUi();
                Assert.IsTrue(popups.ShortageDiamondButton.interactable);
                popups.ShortageDiamondButton.onClick.Invoke();
                Assert.AreEqual(0, CatMergeTown.Economy.Diamonds.Amount, "가격만큼 차감");
                Assert.AreEqual(popups.DiamondEnergyAmount, _energy.Current);
                Assert.IsFalse(popups.IsEnergyShortageOpen, "충전하면 팝업이 닫힌다");
            }
            finally { CatMergeTown.Economy.Diamonds.Store = null; }
        }

        [Test]
        public void CooldownConfirm_DiamondButton_RefillsNow_OnlyForCooldown()
        {
            var store = new CatMergeTown.Economy.MemoryDiamondStore();
            CatMergeTown.Economy.Diamonds.Store = store;
            try
            {
                var popups = NewPopups();
                popups.OpenAdConfirm(AdType.EnergyRefill);
                Assert.IsFalse(popups.ConfirmDiamondButton.gameObject.activeSelf, "에너지 광고 팝업에는 다이아 버튼 없음");

                ExhaustWheatBasket();
                store.Save(popups.DiamondCooldownSkipCost - 1);
                popups.OpenAdConfirm(AdType.CooldownReset, WheatBasket);
                Assert.IsTrue(popups.ConfirmDiamondButton.gameObject.activeSelf);
                Assert.IsFalse(popups.ConfirmDiamondButton.interactable, "다이아가 모자라면 꺼짐");
                Assert.IsFalse(popups.SkipCooldownWithDiamonds());
                Assert.IsTrue(_gen.IsCoolingDown(WheatBasket));

                store.Save(popups.DiamondCooldownSkipCost + 1);
                popups.RefreshUi();
                popups.ConfirmDiamondButton.onClick.Invoke();
                Assert.IsFalse(_gen.IsCoolingDown(WheatBasket), "바로 가득 참");
                Assert.Greater(_gen.GetRemaining(WheatBasket), 0);
                Assert.AreEqual(1, CatMergeTown.Economy.Diamonds.Amount);
                Assert.AreEqual(5, _limits.GetRemaining(AdType.CooldownReset), "광고 횟수는 그대로");
                Assert.IsFalse(popups.IsConfirmOpen);
            }
            finally { CatMergeTown.Economy.Diamonds.Store = null; }
        }

        [Test]
        public void EnergyBar_PlusButton_OpensRefillChoices_ThenWatch()
        {
            var popups = NewPopups();
            var bar = NewEnergyBar(popups);
            Assert.AreEqual(CatMergeTown.Hud.HudFormat.EnergyCount(_energy), bar.ValueText.text);
            Assert.IsTrue(bar.AdButton.interactable);

            int before = _energy.Current;
            bar.AdButton.onClick.Invoke();
            Assert.IsTrue(popups.IsEnergyShortageOpen, "Refill options include alternatives to ads");
            Assert.AreEqual(before, _energy.Current, "확인 전에는 변화 없음");

            popups.ShortageAdButton.onClick.Invoke();
            WatchToEnd();
            Assert.AreEqual(before + 5, _energy.Current);
            bar.Refresh();
            Assert.AreEqual(CatMergeTown.Hud.HudFormat.EnergyCount(_energy), bar.ValueText.text);
        }

        [Test]
        public void EnergyBar_ShowsCurrentOverMax_AndRegenStopsAboveMax()
        {
            // 12-11: "현재/상한". 에너지 아이템으로 상한을 넘어도 그대로 오르고, 넘어 있는 동안 회복 시간이 돌지 않는다.
            var popups = NewPopups();
            var bar = NewEnergyBar(popups);
            SetEnergy(_config.energyMax - 1);
            bar.Refresh();
            Assert.AreEqual($"{_config.energyMax - 1}/{_config.energyMax}", bar.ValueText.text);
            Assert.IsNotEmpty(bar.TimerText.text, "상한 아래면 다음 회복 시간");

            _energy.Grant(6); // 에너지 조각
            bar.Refresh();
            int over = _config.energyMax + 5;
            Assert.AreEqual(over, _energy.Current, "상한을 넘어 오른다");
            Assert.AreEqual($"<color={CatMergeTown.Hud.HudFormat.EnergyOverMaxColor}>{over}</color>/{_config.energyMax}", bar.ValueText.text);
            Assert.IsEmpty(bar.TimerText.text, "넘어 있으면 회복 시간 표시 없음");

            _clock.UtcNowSeconds += _config.energyRegenSec * 10d;
            _energy.Refresh();
            Assert.AreEqual(over, _energy.Current, "넘어 있는 동안 회복이 돌지 않는다");
        }

        // ───────── 완료 기준 3: 쿨타임 광고 → 그 생산기만 즉시 가득 ─────────

        [Test]
        public void CooldownAd_WatchedToEnd_RefillsOnlyThatGenerator()
        {
            _gen.Unlock(ToolBox); // 공구 상자 해금 (섬 홈 목공소)
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(ToolBox));
            Assert.AreEqual(ProduceResult.Produced, _gen.Tap(ToolBox));
            ExhaustWheatBasket();
            int toolBefore = _gen.GetRemaining(ToolBox);
            int energyBefore = _energy.Current;

            AdWatchOutcome? outcome = null;
            _rewards.WatchCooldownReset(_gen, WheatBasket, o => outcome = o);
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket), "보는 중에는 아직 쿨타임");
            WatchToEnd();

            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.IsFalse(_gen.IsCoolingDown(WheatBasket));
            Assert.AreEqual(_gen.GetCapacity(WheatBasket), _gen.GetRemaining(WheatBasket), "생산량 즉시 가득");
            Assert.AreEqual(toolBefore, _gen.GetRemaining(ToolBox), "다른 생산기는 그대로");
            Assert.AreEqual(energyBefore, _energy.Current, "에너지는 바뀌지 않는다");
            Assert.AreEqual(4, _limits.GetRemaining(AdType.CooldownReset));
            Assert.AreEqual(5, _limits.GetRemaining(AdType.EnergyRefill), "종류별로 따로 센다");
        }

        [Test]
        public void CooldownAd_ViaConfirmPopup()
        {
            var popups = NewPopups();
            ExhaustWheatBasket();

            popups.HandleCooldownAdRequested(WheatBasket);
            Assert.IsTrue(popups.IsConfirmOpen);
            Assert.AreEqual(AdType.CooldownReset, popups.ConfirmType);
            Assert.IsTrue(popups.ConfirmWatchButton.interactable);

            popups.ConfirmWatchButton.onClick.Invoke();
            WatchToEnd();
            Assert.AreEqual(_gen.GetCapacity(WheatBasket), _gen.GetRemaining(WheatBasket));
        }

        [Test]
        public void CooldownAd_NotCoolingDown_DoesNotShowOrCount()
        {
            AdWatchOutcome? outcome = null;
            _rewards.WatchCooldownReset(_gen, WheatBasket, o => outcome = o);
            Assert.AreEqual(AdWatchOutcome.NotApplicable, outcome);
            Assert.IsFalse(_fake.IsShowing);
            Assert.AreEqual(5, _limits.GetRemaining(AdType.CooldownReset));
        }

        // ───────── 완료 기준 4: 3초 전에 닫으면 보상·남은 횟수 변화 없음 ─────────

        [Test]
        public void FakeAd_ClosedBefore3Sec_NoRewardNoCount()
        {
            int before = _energy.Current;
            AdWatchOutcome? outcome = null;
            _rewards.WatchEnergy(_energy, o => outcome = o);
            _fake.Tick(_config.fakeAdSeconds - 0.1f);
            _fake.Close();

            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.AreEqual(before, _energy.Current, "보상 없음");
            Assert.AreEqual(5, _limits.GetRemaining(AdType.EnergyRefill), "남은 횟수 그대로");
            Assert.AreEqual(0, _limits.GetCount(AdType.EnergyRefill));
        }

        [Test]
        public void FakeAd_CloseButtonBefore3Sec_CooldownStays()
        {
            var popups = NewPopups();
            ExhaustWheatBasket();
            popups.OpenAdConfirm(AdType.CooldownReset, WheatBasket);
            popups.ConfirmWatchButton.onClick.Invoke();
            Assert.IsTrue(popups.IsFakeAdOpen);

            _fake.Tick(1.5f);
            popups.FakeAdCloseButton.onClick.Invoke();
            Assert.IsFalse(popups.IsFakeAdOpen);
            Assert.IsTrue(_gen.IsCoolingDown(WheatBasket), "쿨타임 그대로");
            Assert.AreEqual(0, _gen.GetRemaining(WheatBasket));
            Assert.AreEqual(5, _limits.GetRemaining(AdType.CooldownReset));
        }

        [Test]
        public void FakeAd_ShortageCancelled_ReturnsToShortagePopup()
        {
            var popups = NewPopups();
            DrainEnergy();
            popups.OpenEnergyShortage();
            popups.ShortageAdButton.onClick.Invoke();
            popups.FakeAdCloseButton.onClick.Invoke();
            Assert.AreEqual(0, _energy.Current);
            Assert.AreEqual(5, _limits.GetRemaining(AdType.EnergyRefill));
            Assert.IsTrue(popups.IsEnergyShortageOpen, "에너지가 여전히 없으면 팝업으로 돌아온다");
        }

        [Test]
        public void FakeAd_Failed_NoRewardNoCount()
        {
            int before = _energy.Current;
            AdWatchOutcome? outcome = null;
            _rewards.WatchEnergy(_energy, o => outcome = o);
            _fake.Fail();
            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.AreEqual(before, _energy.Current);
            Assert.AreEqual(5, _limits.GetRemaining(AdType.EnergyRefill));
        }

        [Test]
        public void FakeAd_WhileShowing_SecondRequestIsBusy()
        {
            _rewards.WatchEnergy(_energy);
            AdWatchOutcome? outcome = null;
            _rewards.WatchEnergy(_energy, o => outcome = o);
            Assert.AreEqual(AdWatchOutcome.Busy, outcome);
            WatchToEnd();
            Assert.AreEqual(1, _limits.GetCount(AdType.EnergyRefill));
        }

        // ───────── 완료 기준 5: 하루 5회 뒤 그 종류 버튼 비활성 ─────────

        [Test]
        public void DailyLimit_After5_ButtonsOfThatTypeDisabled()
        {
            var popups = NewPopups();
            var bar = NewEnergyBar(popups);
            int before = _energy.Current;

            for (int i = 0; i < _config.adDailyLimit; i++)
            {
                _rewards.WatchEnergy(_energy);
                WatchToEnd();
            }
            Assert.AreEqual(before + 25, _energy.Current);
            Assert.AreEqual(0, _limits.GetRemaining(AdType.EnergyRefill));
            Assert.IsFalse(_rewards.CanWatch(AdType.EnergyRefill));

            bar.Refresh();
            Assert.IsTrue(bar.AdButton.interactable, "Refill options still available without ads");
            bar.AdButton.onClick.Invoke();
            Assert.IsTrue(popups.IsEnergyShortageOpen);
            Assert.IsFalse(popups.ShortageAdButton.interactable);

            popups.OpenAdConfirm(AdType.EnergyRefill);
            Assert.IsFalse(popups.ConfirmWatchButton.interactable, "광고 확인 팝업의 광고 버튼 비활성");

            DrainEnergy();
            popups.OpenEnergyShortage();
            Assert.IsFalse(popups.ShortageAdButton.interactable, "에너지 부족 팝업의 광고 버튼 비활성");
            popups.ShortageAdButton.onClick.Invoke();
            Assert.IsFalse(_fake.IsShowing, "눌러도 광고가 뜨지 않는다");

            AdWatchOutcome? outcome = null;
            _rewards.WatchEnergy(_energy, o => outcome = o);
            Assert.AreEqual(AdWatchOutcome.LimitReached, outcome);
            Assert.AreEqual(0, _energy.Current);

            // 다른 종류는 그대로 볼 수 있다
            ExhaustWheatBasketWithGrant();
            popups.OpenAdConfirm(AdType.CooldownReset, WheatBasket);
            Assert.IsTrue(popups.ConfirmWatchButton.interactable, "쿨타임 광고는 따로 센다");
        }

        private void ExhaustWheatBasketWithGrant()
        {
            _energy.Grant(_gen.GetCapacity(WheatBasket));
            ExhaustWheatBasket();
        }

        [Test]
        public void DailyLimit_CooldownAd_After5_ControllerPredicateFalse()
        {
            for (int i = 0; i < _config.adDailyLimit; i++)
            {
                _energy.Grant(_gen.GetCapacity(WheatBasket));
                ExhaustWheatBasket();
                _rewards.WatchCooldownReset(_gen, WheatBasket);
                WatchToEnd();
                Assert.IsFalse(_gen.IsCoolingDown(WheatBasket));
            }

            var popups = NewPopups();
            Assert.IsFalse(popups.CanWatch(AdType.CooldownReset));
            _energy.Grant(_gen.GetCapacity(WheatBasket));
            ExhaustWheatBasket();
            popups.OpenAdConfirm(AdType.CooldownReset, WheatBasket);
            Assert.IsFalse(popups.ConfirmWatchButton.interactable);
            Assert.IsTrue(popups.CanWatch(AdType.EnergyRefill), "에너지 광고는 남아 있다");
        }

        [Test]
        public void DailyLimit_ResetsOnNextDay_AndPersistsWithDate()
        {
            for (int i = 0; i < 3; i++)
            {
                _rewards.WatchEnergy(_energy);
                WatchToEnd();
            }
            Assert.AreEqual(3, _limits.GetCount(AdType.EnergyRefill));
            Assert.AreEqual("2026-11-28", _limits.Date);

            var reloaded = new AdDailyLimits(_config, () => _today, _adStore);
            Assert.AreEqual(3, reloaded.GetCount(AdType.EnergyRefill), "같은 날 다시 켜도 횟수 유지");
            Assert.AreEqual(2, reloaded.GetRemaining(AdType.EnergyRefill));

            _today = _today.AddDays(1).Date; // 다음 날 0시
            Assert.AreEqual(0, _limits.GetCount(AdType.EnergyRefill), "날짜가 바뀌면 초기화");
            Assert.AreEqual(5, _limits.GetRemaining(AdType.EnergyRefill));
            Assert.AreEqual("2026-11-29", _limits.Date);
        }

        [Test]
        public void DailyLimit_ReadsConfig()
        {
            _config.adDailyLimit = 1;
            _rewards.WatchEnergy(_energy);
            WatchToEnd();
            Assert.IsFalse(_rewards.CanWatch(AdType.EnergyRefill));
        }

        // ───────── 보상 2배 ─────────

        [Test]
        public void DoubleRewardAd_GivesStageRewardAgain()
        {
            var gold = new GoldWallet(50); // 스테이지 골드 50 을 이미 받은 상태
            int energyBefore = _energy.Current;
            AdWatchOutcome? outcome = null;
            _rewards.WatchDoubleStageReward(50, 10, gold, _energy, o => outcome = o);
            WatchToEnd();
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.AreEqual(100, gold.Amount, "합계 2배");
            Assert.AreEqual(energyBefore + 10, _energy.Current);
            Assert.AreEqual(4, _limits.GetRemaining(AdType.DoubleReward));
        }
    }
}
