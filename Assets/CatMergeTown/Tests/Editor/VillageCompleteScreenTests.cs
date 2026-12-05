using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Lobby;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using CatMergeTown.Save;
using CatMergeTown.Timing;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-022 완료 기준: 마을 완료 화면과 보상 2배 광고 (메커닉 M6·M8).
    /// 실제 데이터 테이블(villages.csv 마을 1 stage_gold 50·stage_energy 10)과 GameConfig 기본값(광고 하루 5회, 배수 2)을 쓴다.
    /// </summary>
    public class VillageCompleteScreenTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        private const string Village1 = "V01";
        private const string Village2 = "V02";

        private GameConfig _config;
        private TimeScaleConfig _timeConfig;
        private GameDataSource _source;
        private GameDatabase _db;
        private double _now = 1_800_000_000d;
        private readonly List<Object> _cleanup = new List<Object>();

        // 서비스 묶음 (화면 없음)
        private MemoryVillageProgressStore _progressStore;
        private VillageProgressService _progress;
        private GoldWallet _gold;
        private EnergyService _energy;
        private AdDailyLimits _limits;
        private FakeAdService _fake;
        private AdRewardService _rewards;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _source = ScriptableObject.CreateInstance<GameDataSource>();
            _source.config = _config;
            _cleanup.AddRange(new Object[] { _config, _timeConfig, _source });
            GameTime.SetService(new GameTimeService(_timeConfig, false, new FakeClock(), new MemoryTimeStateStore()));
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));

            _progressStore = new MemoryVillageProgressStore();
            _progress = new VillageProgressService(_db, _progressStore);
            _gold = new GoldWallet();
            _energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            _limits = new AdDailyLimits(_config, () => new DateTime(2026, 11, 29, 10, 0, 0), new MemoryAdDailyStore());
            _fake = new FakeAdService(() => _config.fakeAdSeconds);
            _rewards = new AdRewardService(_config, _fake, _limits);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            GameTime.SetService(null);
        }

        /// <summary>M6 처리 순서 1 (스테이지 보상 지급·완료 기록)을 실제 데이터 값으로 실행한다.</summary>
        private VillageCompletionResult CompleteWithData(string villageId)
        {
            var v = _db.GetVillage(villageId);
            var completion = new VillageCompletionService(_progress, _gold, _energy);
            Assert.IsTrue(completion.TryComplete(new VillageCompletedEvent(villageId, v.StageGold, v.StageEnergy), out var result));
            return result;
        }

        private VillageCompleteRewardModel NewModel(VillageCompletionResult r) =>
            new VillageCompleteRewardModel(r, _progress, _rewards, _gold, _energy);

        // ───────── 완료 기준 1: 스테이지 보상 골드 50, 에너지 10 표시 ─────────

        [Test]
        public void CompleteScreen_ShowsStageReward_Gold50_Energy10()
        {
            int e0 = _energy.Current;
            var model = NewModel(CompleteWithData(Village1));
            Assert.AreEqual(50, model.BaseGold);
            Assert.AreEqual(10, model.BaseEnergy);
            Assert.AreEqual(50, model.TotalGold);
            Assert.AreEqual(10, model.TotalEnergy);
            Assert.AreEqual(50, _gold.Amount, "스테이지 골드는 완료 처리에서 이미 지급");
            Assert.AreEqual(e0 + 10, _energy.Current);

            // 화면 표시
            var view = NewView(out _);
            Assert.IsTrue(view.Show(model.Result));
            Assert.IsTrue(view.IsShown);
            StringAssert.Contains("골드 50", view.GoldText.text);
            StringAssert.Contains("에너지 10", view.EnergyText.text);
            StringAssert.DoesNotContain("+", view.GoldText.text, "2배 전에는 추가분 표시 없음");
            Assert.IsTrue(view.DoubleButton.gameObject.activeSelf);
            Assert.IsTrue(view.DoubleButton.interactable, "보상 2배 광고 버튼 켜짐");
            StringAssert.Contains($"5/{_config.adDailyLimit}", view.RemainingText.text);
        }

        // ───────── 완료 기준 2: 끝까지 보면 골드 +50, 에너지 +10 → 합계 100 / 20 ─────────

        [Test]
        public void WatchToEnd_GivesExtra50Gold10Energy_Total100And20()
        {
            int e0 = _energy.Current;
            var model = NewModel(CompleteWithData(Village1));
            Assert.IsTrue(model.CanWatchDouble);

            AdWatchOutcome? outcome = null;
            model.WatchDouble(o => outcome = o);
            Assert.IsTrue(_fake.IsShowing, "가짜 광고 화면");
            Assert.IsTrue(model.IsWatching);
            Assert.IsFalse(model.CanWatchDouble, "재생 중에는 다시 누를 수 없다");
            _fake.Tick(_config.fakeAdSeconds);

            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.AreEqual(100, _gold.Amount, "스테이지 골드 합계 100");
            Assert.AreEqual(e0 + 20, _energy.Current, "스테이지 에너지 합계 20 (상한을 넘어도 유지)");
            Assert.AreEqual(100, model.TotalGold);
            Assert.AreEqual(20, model.TotalEnergy);
            Assert.IsTrue(model.IsDoubleClaimed);
            Assert.AreEqual(_config.adDailyLimit - 1, model.RemainingAds, "끝까지 본 광고만 횟수를 쓴다");
        }

        // ───────── 완료 기준 3: 중간에 닫으면 추가 지급 없음, 남은 횟수 그대로 ─────────

        [Test]
        public void CloseMidway_NoExtra_RemainingUnchanged()
        {
            int e0 = _energy.Current;
            var model = NewModel(CompleteWithData(Village1));
            int remaining = model.RemainingAds;

            AdWatchOutcome? outcome = null;
            model.WatchDouble(o => outcome = o);
            _fake.Tick(_config.fakeAdSeconds * 0.5f);
            _fake.Close();

            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.AreEqual(50, _gold.Amount, "추가 골드 없음");
            Assert.AreEqual(e0 + 10, _energy.Current, "추가 에너지 없음");
            Assert.AreEqual(remaining, model.RemainingAds, "남은 횟수 그대로");
            Assert.IsFalse(model.IsDoubleClaimed);
            Assert.IsTrue(model.CanWatchDouble, "다시 시도할 수 있다");

            // 광고 실패도 같다.
            model.WatchDouble(o => outcome = o);
            _fake.Fail();
            Assert.AreEqual(AdWatchOutcome.Cancelled, outcome);
            Assert.AreEqual(50, _gold.Amount);
            Assert.AreEqual(remaining, model.RemainingAds);

            // 그 뒤 끝까지 보면 정상 지급.
            model.WatchDouble(o => outcome = o);
            _fake.Tick(_config.fakeAdSeconds);
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.AreEqual(100, _gold.Amount);
        }

        // ───────── 완료 기준 4: 마을 1개당 1회 ─────────

        [Test]
        public void DoubleReward_OncePerVillage_EvenAfterRestart()
        {
            int e0 = _energy.Current;
            var r1 = CompleteWithData(Village1);
            var model = NewModel(r1);
            model.WatchDouble();
            _fake.Tick(_config.fakeAdSeconds);
            Assert.AreEqual(100, _gold.Amount);
            int remaining = model.RemainingAds;

            // 같은 마을에서 다시: 광고를 띄우지 않고, 지급·횟수 변화 없음.
            Assert.IsFalse(model.CanWatchDouble);
            AdWatchOutcome? outcome = null;
            model.WatchDouble(o => outcome = o);
            Assert.AreEqual(AdWatchOutcome.NotApplicable, outcome);
            Assert.IsFalse(_fake.IsShowing);
            Assert.AreEqual(100, _gold.Amount);
            Assert.AreEqual(e0 + 20, _energy.Current);
            Assert.AreEqual(remaining, model.RemainingAds);

            // 앱 재시작 (저장본에서 다시 읽음): 여전히 받은 상태.
            _progress = new VillageProgressService(_db, _progressStore);
            Assert.IsTrue(_progress.IsDoubleRewardClaimed(Village1));
            var again = NewModel(r1);
            Assert.IsFalse(again.CanWatchDouble);
            Assert.AreEqual(100, again.TotalGold);
            Assert.AreEqual(20, again.TotalEnergy);

            // 다른 마을(마을 2)은 따로 1회 받을 수 있다.
            var model2 = NewModel(CompleteWithData(Village2));
            Assert.IsTrue(model2.CanWatchDouble);
            model2.WatchDouble(o => outcome = o);
            _fake.Tick(_config.fakeAdSeconds);
            Assert.AreEqual(AdWatchOutcome.Rewarded, outcome);
            Assert.AreEqual(200, _gold.Amount, "마을 2: 스테이지 50 + 2배 50");
            Assert.IsFalse(model2.CanWatchDouble);
        }

        [Test]
        public void MarkDoubleRewardClaimed_RequiresCompletedVillage()
        {
            Assert.IsFalse(_progress.MarkDoubleRewardClaimed(Village1), "완료하지 않은 마을");
            CompleteWithData(Village1);
            Assert.IsTrue(_progress.MarkDoubleRewardClaimed(Village1));
            Assert.IsFalse(_progress.MarkDoubleRewardClaimed(Village1), "두 번째는 안 된다");
        }

        [Test]
        public void DailyLimitReached_ButtonDisabled_NoReward()
        {
            for (int i = 0; i < _config.adDailyLimit; i++) _limits.Record(AdType.DoubleReward);
            var model = NewModel(CompleteWithData(Village1));
            Assert.IsFalse(model.CanWatchDouble);
            AdWatchOutcome? outcome = null;
            model.WatchDouble(o => outcome = o);
            Assert.AreEqual(AdWatchOutcome.LimitReached, outcome);
            Assert.AreEqual(50, _gold.Amount);
        }

        // ───────── 화면: 버튼·표시 ─────────

        [Test]
        public void View_PressDouble_WatchToEnd_ShowsTotals_HidesButton()
        {
            var view = NewView(out var ads);
            var r = CompleteWithData(Village1);
            Assert.IsTrue(view.Show(r));

            view.PressDouble();
            Assert.IsTrue(ads.FakeAds.IsShowing);
            Assert.IsFalse(view.ConfirmButton.interactable, "광고 재생 중에는 닫지 않는다");
            Assert.IsFalse(view.Confirm());
            ads.FakeAds.Tick(_config.fakeAdSeconds);

            view.RefreshUi();
            StringAssert.Contains("골드 100", view.GoldText.text);
            StringAssert.Contains("(+50)", view.GoldText.text);
            StringAssert.Contains("에너지 20", view.EnergyText.text);
            StringAssert.Contains("(+10)", view.EnergyText.text);
            Assert.IsFalse(view.DoubleButton.gameObject.activeSelf, "받은 뒤에는 버튼을 숨긴다");
            Assert.IsTrue(view.ClaimedText.gameObject.activeSelf);
            Assert.IsTrue(view.ConfirmButton.interactable);

            string closed = null;
            view.Closed += id => closed = id;
            Assert.IsTrue(view.Confirm());
            Assert.IsFalse(view.IsShown);
            Assert.AreEqual(Village1, closed);
        }

        [Test]
        public void View_CloseAdMidway_TextsAndRemainingUnchanged()
        {
            var view = NewView(out var ads);
            Assert.IsTrue(view.Show(CompleteWithData(Village1)));
            string remaining = view.RemainingText.text;

            view.PressDouble();
            ads.FakeAds.Tick(1f);
            ads.FakeAds.Close();
            view.RefreshUi();

            StringAssert.Contains("골드 50", view.GoldText.text);
            StringAssert.DoesNotContain("100", view.GoldText.text);
            Assert.AreEqual(remaining, view.RemainingText.text, "남은 횟수 그대로");
            Assert.IsTrue(view.DoubleButton.interactable, "다시 볼 수 있다");
        }

        /// <summary>완료 화면 단독 (보드 화면은 진행·지갑·에너지 연결만).</summary>
        private VillageCompleteScreenView NewView(out AdPopupController ads)
        {
            var root = new GameObject("Canvas", typeof(RectTransform));
            _cleanup.Add(root);
            var screen = root.AddComponent<BoardScreenController>();
            screen.VillageProgress = _progress;
            screen.SetGold(_gold);
            screen.Energy = _energy;

            var adsGo = new GameObject("AdPopups", typeof(RectTransform));
            adsGo.transform.SetParent(root.transform, false);
            ads = adsGo.AddComponent<AdPopupController>();
            ads.Config = _config;
            ads.Initialize(_rewards, _fake);

            var go = new GameObject("VillageComplete", typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var view = go.AddComponent<VillageCompleteScreenView>();
            view.Screen = screen;
            view.AdPopups = ads;
            return view;
        }

        // ───────── 통합: 마을 1 완료 → 완료 화면 → 2배 → 확인 → 로비, 저장 ─────────

        private sealed class Session
        {
            public GameObject Root, BootObject;
            public BoardView View;
            public BoardScreenController Screen;
            public GameSaveBootstrap Boot;
            public LobbyScreenView Lobby;
            public VillageCompleteScreenView Complete;
            public AdPopupController Ads;
        }

        private static void CallPrivate(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        private Session Launch(ISaveStorage storage)
        {
            var layout = ScriptableObject.CreateInstance<LobbyLayout>();
            layout.pins.Add(new LobbyLayout.VillagePin { villageId = Village1, mapPosition = new Vector2(0.17f, 0.36f) });
            layout.pins.Add(new LobbyLayout.VillagePin { villageId = Village2, mapPosition = new Vector2(0.41f, 0.52f) });
            _cleanup.Add(layout);

            var s = new Session { Root = new GameObject("Canvas", typeof(RectTransform)) };
            _cleanup.Add(s.Root);
            var safe = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safe.transform.SetParent(s.Root.transform, false);

            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(safe.transform, false);
            s.View = viewGo.AddComponent<BoardView>();
            s.View.DataSource = _source;
            var gens = viewGo.AddComponent<BoardGeneratorController>();
            CallPrivate(gens, "Awake");
            CallPrivate(gens, "OnEnable");

            s.Screen = safe.AddComponent<BoardScreenController>();
            s.Screen.Board = s.View;
            s.Screen.PlaytestLog = null;
            s.Screen.Connect();

            var panelGo = new GameObject("Inventory", typeof(RectTransform));
            panelGo.transform.SetParent(safe.transform, false);
            var panel = panelGo.AddComponent<VillageInventoryPanel>();
            panel.Board = s.View;
            panel.ConnectToBoard();

            var adsGo = new GameObject("AdPopups", typeof(RectTransform));
            adsGo.transform.SetParent(s.Root.transform, false);
            s.Ads = adsGo.AddComponent<AdPopupController>();
            s.Ads.Config = _config;
            s.Ads.GeneratorController = gens;

            s.BootObject = new GameObject("GameSave");
            _cleanup.Add(s.BootObject);
            s.Boot = s.BootObject.AddComponent<GameSaveBootstrap>();
            s.Boot.Board = s.View;
            s.Boot.Screen = s.Screen;
            s.Boot.InventoryPanel = panel;
            s.Boot.AdPopups = s.Ads;
            s.Boot.StartNextVillageWithoutLobby = false;

            var completeGo = new GameObject("VillageComplete", typeof(RectTransform));
            completeGo.transform.SetParent(s.Root.transform, false);
            s.Complete = completeGo.AddComponent<VillageCompleteScreenView>();
            s.Complete.Screen = s.Screen;
            s.Complete.AdPopups = s.Ads;
            s.Complete.Attach();

            var lobbyGo = new GameObject("Lobby", typeof(RectTransform));
            lobbyGo.transform.SetParent(s.Root.transform, false);
            s.Lobby = lobbyGo.AddComponent<LobbyScreenView>();
            s.Lobby.Boot = s.Boot;
            s.Lobby.Screen = s.Screen;
            s.Lobby.Layout = layout;
            s.Lobby.CompleteScreen = s.Complete;
            s.Lobby.Attach();

            s.Boot.Boot(new GameSaveService(storage), _db, () => GameTime.Now);
            return s;
        }

        private static void CompleteVillage(Session s)
        {
            int guard = 0;
            while (!s.Screen.Orders.Progress.AllCompleted && guard++ < 50)
            {
                var orders = s.Screen.Orders;
                int orderNo = orders.Progress.PreferredOpenOrder.OrderNo;
                foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(orderNo)))
                    for (int i = 0; i < r.Count; i++)
                    {
                        Assert.IsTrue(s.View.Model.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                        Assert.IsTrue(s.View.Model.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                    }
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(orderNo));
            }
            Assert.IsTrue(s.Screen.CompleteVillageFromHome(s.Screen.Orders.VillageId), "섬 홈 해금 건물 (12-04)");
            Assert.IsTrue(s.Screen.IsAwaitingLeave);
            Assert.IsTrue(s.Screen.LeaveCompletedVillage(), "복구 완료 연출 끝 → 마을 데이터 삭제");
        }

        [Test]
        public void Flow_Village1Complete_CompleteScreenBeforeLobby_DoubleReward_Saved()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            CompleteVillage(s);

            Assert.IsTrue(s.Complete.IsShown, "마을 완료 화면");
            Assert.IsFalse(s.Lobby.IsShown, "완료 화면을 닫기 전에는 로비를 열지 않는다");
            Assert.IsTrue(s.Lobby.IsWaitingForCompleteScreen);
            StringAssert.Contains("골드 50", s.Complete.GoldText.text);
            StringAssert.Contains("에너지 10", s.Complete.EnergyText.text);

            int gold0 = s.Screen.Gold.Amount;
            int energy0 = s.Screen.Energy.Current;
            s.Complete.PressDouble();
            Assert.IsTrue(s.Ads.FakeAds.IsShowing);
            s.Ads.FakeAds.Tick(_config.fakeAdSeconds);
            Assert.AreEqual(gold0 + 50, s.Screen.Gold.Amount);
            Assert.AreEqual(energy0 + 10, s.Screen.Energy.Current);
            Assert.AreEqual(_config.adDailyLimit - 1, s.Ads.Rewards.GetRemaining(AdType.DoubleReward));

            Assert.IsTrue(s.Complete.Confirm());
            Assert.IsTrue(s.Lobby.IsShown, "확인 → 로비");
            Assert.IsTrue(s.Lobby.IsCameraMoving, "로비 카메라가 다음 마을로 이동");
            Assert.AreEqual(Village2, s.Lobby.TargetVillageId);

            // 저장 → 다시 켜기: 골드·에너지·2배 수령 기록이 남는다.
            int goldSaved = s.Screen.Gold.Amount;
            s.Boot.FlushNow();
            s.Lobby.Detach();
            s.Complete.Detach();
            Object.DestroyImmediate(s.BootObject);
            Object.DestroyImmediate(s.Root);

            var s2 = Launch(storage);
            Assert.IsTrue(s2.Boot.Progress.IsDoubleRewardClaimed(Village1), "2배 수령 기록 저장");
            Assert.AreEqual(goldSaved, s2.Screen.Gold.Amount);
            Assert.IsFalse(s2.Complete.IsShown, "다시 켜면 로비 (완료 화면 다시 안 띄움)");
        }
    }
}
