using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Lobby;
using CatMergeTown.Orders;
using CatMergeTown.Save;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-021 완료 기준: 타이틀·로비 화면과 로비 카메라 연출.
    /// 실제 데이터 테이블(마을 1·2) + 메모리 저장소로 보드 화면·기기 저장·로비를 묶어 마을 완료 → 로비 → 다음 마을을 진행한다.
    /// </summary>
    public partial class LobbyTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        private const string Village1 = "V01";
        private const string Village2 = "V02";
        private static readonly Vector2 Pin1 = new Vector2(0.17f, 0.36f);
        private static readonly Vector2 Pin2 = new Vector2(0.41f, 0.52f);

        private GameConfig _config;
        private GameDataSource _source;
        private GameDatabase _db;
        private LobbyLayout _layout;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            var timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _source = ScriptableObject.CreateInstance<GameDataSource>();
            _source.config = _config;
            _layout = ScriptableObject.CreateInstance<LobbyLayout>();
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = Village1, mapPosition = Pin1 });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = Village2, mapPosition = Pin2 });
            _cleanup.AddRange(new Object[] { _config, timeConfig, _source, _layout });
            GameTime.SetService(new GameTimeService(timeConfig, false, new FakeClock(), new MemoryTimeStateStore()));
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            GameTime.SetService(null);
        }

        // ───────── 화면 묶음 ─────────

        private sealed class Session
        {
            public GameObject Root, BootObject;
            public BoardView View;
            public BoardScreenController Screen;
            public GameSaveBootstrap Boot;
            public LobbyScreenView Lobby;
        }

        private static void CallPrivate(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        /// <summary>앱 실행: 보드 화면 + 기기 저장 + 로비 (로비는 저장 연결 전에 LobbyRequested 를 구독한다).</summary>
        private Session Launch(ISaveStorage storage)
        {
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
            var ads = adsGo.AddComponent<AdPopupController>();
            ads.Config = _config;
            ads.GeneratorController = gens;

            s.BootObject = new GameObject("GameSave");
            _cleanup.Add(s.BootObject);
            s.Boot = s.BootObject.AddComponent<GameSaveBootstrap>();
            s.Boot.Board = s.View;
            s.Boot.Screen = s.Screen;
            s.Boot.InventoryPanel = panel;
            s.Boot.AdPopups = ads;
            s.Boot.StartNextVillageWithoutLobby = false;

            var lobbyGo = new GameObject("Lobby", typeof(RectTransform));
            lobbyGo.transform.SetParent(s.Root.transform, false);
            s.Lobby = lobbyGo.AddComponent<LobbyScreenView>();
            s.Lobby.Boot = s.Boot;
            s.Lobby.Screen = s.Screen;
            s.Lobby.Layout = _layout;
            s.Lobby.Attach();

            s.Boot.Boot(new GameSaveService(storage), _db, () => GameTime.Now);
            return s;
        }

        private void Quit(Session s)
        {
            s.Boot.FlushNow();
            s.Lobby.Detach();
            Object.DestroyImmediate(s.BootObject);
            Object.DestroyImmediate(s.Root);
        }

        private static void Deliver(OrderService orders, BoardModel board, int orderNo)
        {
            foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(orderNo)))
                for (int i = 0; i < r.Count; i++)
                {
                    Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                    Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                }
            Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(orderNo), $"주문 {orderNo} 납품");
        }

        /// <summary>현재 마을 주문을 한 바퀴 납품 + 섬 홈 해금 건물 → 복구 완료 연출이 끝난 것처럼 마을을 떠난다 (M6 순서 2→4).</summary>
        private static void CompleteVillage(Session s, string villageId)
        {
            Assert.AreEqual(villageId, s.Screen.Orders.VillageId);
            int guard = 0;
            while (!s.Screen.Orders.Progress.AllCompleted && guard++ < 50)
                Deliver(s.Screen.Orders, s.View.Model, s.Screen.Orders.Progress.PreferredOpenOrder.OrderNo);
            Assert.IsFalse(s.Screen.IsAwaitingLeave, "주문만으로는 끝나지 않는다 (12-04)");
            Assert.IsTrue(s.Screen.CompleteVillageFromHome(villageId), "섬 홈 해금 건물");
            Assert.IsTrue(s.Screen.IsAwaitingLeave, $"{villageId} 완료 기록");
            Assert.IsFalse(s.Lobby.IsShown, "복구 완료 연출이 끝나기 전에는 로비가 아니다");
            Assert.IsTrue(s.Screen.LeaveCompletedVillage(), "연출 끝 → 마을 데이터 삭제 → 로비");
        }

        private static void AssertNear(Vector2 expected, Vector2 actual, string msg) =>
            Assert.Less(Vector2.Distance(expected, actual), 0.0001f, $"{msg}: 기대 {expected}, 실제 {actual}");

        // ───────── 카메라 이동 (순수 로직) ─────────

        [Test]
        public void CameraMove_DefaultConfig_IsOneSecondEaseOut()
        {
            Assert.AreEqual(1f, _config.lobbyCameraSec, "12-08 피드백: 로비 카메라 이동 1초 (빠르게 출발, 천천히 도착)");
            Assert.IsTrue(_config.lobbyCameraSkippable, "콘텐츠 §2-5 스킵 가능");

            var move = new LobbyCameraMove(Pin1, Pin2, _config.lobbyCameraSec, _config.lobbyCameraSkippable);
            int finished = 0;
            move.Finished += () => finished++;
            AssertNear(Pin1, move.Position, "시작 = 출발 핀");
            move.Tick(0.5f);
            Assert.IsTrue(move.IsPlaying);
            AssertNear(Vector2.Lerp(Pin1, Pin2, 0.875f), move.Position, "절반 시간에 거리 87.5% (감속 곡선)");
            move.Tick(0.49f);
            Assert.IsTrue(move.IsPlaying, "1초 전에는 끝나지 않는다");
            move.Tick(0.02f);
            Assert.IsTrue(move.IsFinished);
            AssertNear(Pin2, move.Position, "1초 = 도착 핀");
            Assert.AreEqual(1, finished);
            Assert.IsFalse(move.Skip(), "끝난 뒤 스킵 없음");
        }

        [Test]
        public void CameraMove_NotSkippable_IgnoresTap()
        {
            var move = new LobbyCameraMove(Pin1, Pin2, 3f, false);
            Assert.IsFalse(move.Skip());
            Assert.IsTrue(move.IsPlaying);
        }

        // ───────── 완료 기준 1: 마을 1 완료 → 로비 자동 이동, 3초 카메라가 과수원 언덕 마을 핀으로 ─────────

        [Test]
        public void Village1Complete_AutoLobby_CameraMovesToVillage2PinIn3Seconds()
        {
            var s = Launch(new MemorySaveStorage());
            Assert.AreEqual(StartLocation.Village, s.Boot.Plan.Location);
            Assert.IsFalse(s.Lobby.IsShown, "처음 실행 = 마을 1 보드");

            CompleteVillage(s, Village1);

            Assert.IsTrue(s.Lobby.IsShown, "마을 데이터 삭제 직후 로비로 자동 이동");
            Assert.AreEqual(Village2, s.Lobby.TargetVillageId);
            Assert.AreEqual("과수원 언덕 마을", _db.GetVillage(s.Lobby.TargetVillageId).Name);
            Assert.IsTrue(s.Lobby.IsCameraMoving);
            Assert.AreEqual(1f, s.Lobby.CameraMove.Duration, 0.0001f);
            AssertNear(Pin1, s.Lobby.CameraPosition, "완료한 마을 1 핀에서 출발");

            s.Lobby.Tick(0.9f);
            Assert.IsTrue(s.Lobby.IsCameraMoving, "0.9초: 아직 이동 중");
            Assert.IsFalse(s.Lobby.IsPinInteractable(Village2), "이동 중에는 핀을 누를 수 없다");
            s.Lobby.Tick(0.11f);
            Assert.IsFalse(s.Lobby.IsCameraMoving, "1초: 도착");
            AssertNear(Pin2, s.Lobby.CameraPosition, "과수원 언덕 마을(V02) 핀");
            Assert.IsFalse(s.Lobby.IsComingSoonShown);
        }

        // ───────── 완료 기준 2: 연출 중 탭 → 즉시 이동 끝 ─────────

        [Test]
        public void TapDuringCamera_FinishesImmediately()
        {
            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            s.Lobby.Tick(0.3f);
            Assert.IsTrue(s.Lobby.IsCameraMoving);

            Assert.IsTrue(s.Lobby.TapSkip(), "탭 스킵");
            Assert.IsFalse(s.Lobby.IsCameraMoving);
            AssertNear(Pin2, s.Lobby.CameraPosition, "즉시 도착 위치");
            Assert.IsTrue(s.Lobby.IsPinInteractable(Village2), "스킵 뒤 바로 입장 가능");
            Assert.IsFalse(s.Lobby.TapSkip(), "이미 끝났으면 스킵 없음");
        }

        // ───────── 완료 기준 3: 해금된 마을 2 핀 → 입장, 완료한 마을 1 핀 → 입장 불가 ─────────

        [Test]
        public void Pins_Village2EntersAndVillage1CompletedCannotEnter()
        {
            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            s.Lobby.TapSkip();

            Assert.AreEqual(LobbyPinState.Completed, s.Lobby.GetPinState(Village1));
            Assert.AreEqual(LobbyPinState.Open, s.Lobby.GetPinState(Village2));
            Assert.IsFalse(s.Lobby.IsPinInteractable(Village1), "완료 핀 버튼 꺼짐");
            Assert.IsTrue(s.Lobby.IsPinInteractable(Village2), "해금 핀 버튼 켜짐");

            Assert.IsFalse(s.Lobby.TapPin(Village1), "완료한 마을 1 은 입장 불가");
            Assert.IsTrue(s.Lobby.IsShown);
            Assert.IsNull(s.Screen.Orders, "마을 1 다시 시작 안 함");

            string entered = null;
            s.Lobby.VillageEntered += id => entered = id;
            Assert.IsTrue(s.Lobby.TapPin(Village2), "마을 2 입장");
            Assert.AreEqual(Village2, entered);
            Assert.IsFalse(s.Lobby.IsShown, "입장하면 로비를 닫는다");
            Assert.AreEqual(Village2, s.View.VillageId);
            Assert.IsNotNull(s.Screen.Orders);
            Assert.AreEqual(Village2, s.Screen.Orders.VillageId);
            Assert.AreEqual(0, s.Screen.Orders.Progress.CompletedCount, "마을 2 처음 상태");
        }

        [Test]
        public void LockedPin_BeforeVillage1Complete_IsNotEnterable()
        {
            var s = Launch(new MemorySaveStorage());
            Assert.AreEqual(LobbyPinState.Open, s.Lobby.GetPinState(Village1));
            Assert.AreEqual(LobbyPinState.Locked, s.Lobby.GetPinState(Village2), "마을 1 완료 전 마을 2 잠김");
        }

        // ───────── 완료 기준 4: 마을 2 완료 → "다음 마을 준비 중" ─────────

        [Test]
        public void LastVillageComplete_ShowsNextVillageComingSoon()
        {
            const string village3 = "V03", village4 = "V04", village5 = "V05", village6 = "V06", village7 = "V07", village8 = "V08", village9 = "V09", last = "V10"; // 12-14 마을 10 이 마지막 (소프트 런칭)
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village3, mapPosition = new Vector2(0.7f, 0.4f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village4, mapPosition = new Vector2(0.5f, 0.5f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village5, mapPosition = new Vector2(0.45f, 0.55f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village6, mapPosition = new Vector2(0.35f, 0.5f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village7, mapPosition = new Vector2(0.55f, 0.45f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village8, mapPosition = new Vector2(0.75f, 0.45f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = village9, mapPosition = new Vector2(0.2f, 0.55f) });
            _layout.pins.Add(new LobbyLayout.VillagePin { villageId = last, mapPosition = new Vector2(0.4f, 0.6f) });
            var s = Launch(new MemorySaveStorage());
            CompleteVillage(s, Village1);
            s.Lobby.TapSkip();
            Assert.IsFalse(s.Lobby.IsComingSoonShown, "마을 1 완료 뒤에는 준비 중 문구 없음");
            Assert.IsTrue(s.Lobby.TapPin(Village2));

            CompleteVillage(s, Village2);
            Assert.AreEqual(village3, s.Lobby.TargetVillageId, "마을 2 완료 → 마을 3");
            s.Lobby.TapSkip();
            Assert.IsFalse(s.Lobby.IsComingSoonShown, "마을 2 완료 뒤에도 준비 중 문구 없음");
            Assert.IsTrue(s.Lobby.TapPin(village3));

            CompleteVillage(s, village3);
            Assert.AreEqual(village4, s.Lobby.TargetVillageId, "마을 3 완료 → 마을 4");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village4));

            CompleteVillage(s, village4);
            Assert.AreEqual(village5, s.Lobby.TargetVillageId, "마을 4 완료 → 마을 5");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village5));

            CompleteVillage(s, village5);
            Assert.AreEqual(village6, s.Lobby.TargetVillageId, "마을 5 완료 → 마을 6");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village6));

            CompleteVillage(s, village6);
            Assert.AreEqual(village7, s.Lobby.TargetVillageId, "마을 6 완료 → 마을 7");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village7));

            CompleteVillage(s, village7);
            Assert.AreEqual(village8, s.Lobby.TargetVillageId, "마을 7 완료 → 마을 8");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village8));

            CompleteVillage(s, village8);
            Assert.AreEqual(village9, s.Lobby.TargetVillageId, "마을 8 완료 → 마을 9");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(village9));

            CompleteVillage(s, village9);
            Assert.AreEqual(last, s.Lobby.TargetVillageId, "마을 9 완료 → 마을 10");
            s.Lobby.TapSkip();
            Assert.IsTrue(s.Lobby.TapPin(last));

            CompleteVillage(s, last);

            Assert.IsTrue(s.Lobby.IsShown, "마을 10 완료 → 로비");
            Assert.IsNull(s.Lobby.TargetVillageId, "들어갈 마을 없음");
            Assert.IsTrue(s.Lobby.IsComingSoonShown);
            Assert.AreEqual("다음 마을 준비 중", s.Lobby.ComingSoonMessage);
            Assert.IsFalse(s.Lobby.IsCameraMoving, "옮겨 갈 마을이 없으면 카메라 이동 없음");
            AssertNear(new Vector2(0.4f, 0.6f), s.Lobby.CameraPosition, "완료한 마을 10 을 비춘다");
            Assert.AreEqual(LobbyPinState.Completed, s.Lobby.GetPinState(Village1));
            Assert.AreEqual(LobbyPinState.Completed, s.Lobby.GetPinState(Village2));
            Assert.AreEqual(LobbyPinState.Completed, s.Lobby.GetPinState(village3));
            Assert.AreEqual(LobbyPinState.Completed, s.Lobby.GetPinState(last));
            Assert.IsFalse(s.Lobby.TapPin(last), "완료한 마을 10 재입장 불가");
        }

        // ───────── 앱 재시작: 로비에서 시작 (T-019 LobbyRequested) ─────────

        [Test]
        public void Restart_InLobby_ShowsLobbyAtNextVillageWithoutCamera()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            CompleteVillage(s, Village1);
            Quit(s);

            var r = Launch(storage);
            Assert.AreEqual(StartLocation.Lobby, r.Boot.Plan.Location);
            Assert.IsTrue(r.Lobby.IsShown, "LobbyRequested → 로비 화면");
            Assert.IsNull(r.View.Model, "로비 화면이 있으면 다음 마을을 바로 시작하지 않는다");
            Assert.IsFalse(r.Lobby.IsCameraMoving);
            AssertNear(Pin2, r.Lobby.CameraPosition, "다음 마을 2 를 비춘다");
            Assert.IsTrue(r.Lobby.TapPin(Village2));
            Assert.AreEqual(Village2, r.Screen.Orders.VillageId);
        }

        // ───────── 타이틀 화면 터치 (T-066: 시작 버튼 없음) ─────────

        [Test]
        public void Restart_InLobby_TitleTouch_ShowsLobby_NoOpening()
        {
            var storage = new MemorySaveStorage();
            var s = Launch(storage);
            CompleteVillage(s, Village1);
            Quit(s);

            var r = Launch(storage);
            var titleGo = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(titleGo);
            var title = titleGo.AddComponent<TitleScreenView>();
            title.Layout = _layout;
            title.Show();
            Assert.IsEmpty(titleGo.GetComponentsInChildren<UnityEngine.UI.Button>(true), "타이틀에 시작 버튼 없음");

            Assert.AreEqual(StartLocation.Lobby, r.Boot.Plan.Location, "첫 실행이 아님 → 로비");
            Assert.IsFalse(CatMergeTown.Opening.OpeningRules.ShouldAutoPlay(r.Boot.Save.Data, r.Boot.Plan), "오프닝 자동 재생 안 함");

            title.TapArea.Tap(); // 화면 아무 곳 터치
            Assert.IsFalse(title.IsShown, "터치 → 타이틀 닫힘");
            Assert.IsTrue(r.Lobby.IsShown, "타이틀 아래 로비가 보인다 (기존 분기 그대로)");
        }

        // ───────── 타이틀 ─────────

        [Test]
        public void Title_StartHidesTitle()
        {
            var go = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(go);
            var title = go.AddComponent<TitleScreenView>();
            title.Layout = _layout;
            Assert.IsFalse(title.IsShown);
            title.Show();
            Assert.IsTrue(title.IsShown);
            int started = 0;
            title.Started += () => started++;
            Assert.IsTrue(title.StartGame());
            Assert.IsFalse(title.IsShown);
            Assert.AreEqual(1, started);
            Assert.IsFalse(title.StartGame(), "이미 닫혔으면 다시 시작하지 않는다");
        }
    }
}
