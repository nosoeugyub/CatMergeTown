using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CatMergeTown.Audio;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using CatMergeTown.Save;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-026 완료 기준: 머지·생산·납품·복구 단계 전환·증강 선택·버튼 탭마다 지정 SFX 1회,
    /// 머지 성공 시 결과 칸에 머지 팝, 로비 = 로비 BGM / 마을 = 마을 BGM 이고 화면 전환 시 바뀐다.
    /// 실제 데이터 테이블(마을 1·2)과 실제 아트(Art/Audio·Art/Effects)로 만든 설정을 쓴다.
    /// </summary>
    public class AudioFxTests
    {
        private const string Village1 = "V01";
        private const string Village2 = "V02";
        private const string WheatBasket = "wheat_basket";
        private static readonly ItemRef Wheat = new ItemRef("A", 1);

        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        private GameConfig _config;
        private GameDatabase _db;
        private AudioFxConfig _fxConfig;
        private double _now = 1_800_000_000d;
        private readonly List<Object> _cleanup = new List<Object>();
        private GameAudioDirector _director;
        private FakeSoundPlayer _player; // T-046: 재생 요청을 가짜 재생기로 확인

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            var timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _fxConfig = ScriptableObject.CreateInstance<AudioFxConfig>();
            CatMergeTownAudioSetup.Fill(_fxConfig, overwrite: true);
            _cleanup.AddRange(new Object[] { _config, timeConfig, _fxConfig });
            GameTime.SetService(new GameTimeService(timeConfig, false, new FakeClock(), new MemoryTimeStateStore()));
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null) _director.Shutdown();
            _director = null;
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            GameTime.SetService(null);
            Assert.IsNull(GameAudio.Active, "디렉터를 끄면 효과음 입구도 비워진다");
        }

        private T NewUi<T>(string name, Transform parent = null) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            else _cleanup.Add(go);
            var existing = go.GetComponent<T>();
            return existing != null ? existing : go.AddComponent<T>();
        }

        private GameAudioDirector NewDirector(BoardScreenController screen)
        {
            var go = new GameObject("GameAudio");
            _cleanup.Add(go);
            _director = go.AddComponent<GameAudioDirector>();
            _director.Config = _fxConfig;
            _director.Screen = screen;
            _director.HookAllButtons = false;
            _director.Settings = new SoundSettings(new MemorySoundSettingsStore());
            _player = new FakeSoundPlayer();
            _director.Player = _player;
            _director.Initialize(); // EditMode 에서는 OnEnable 이 돌지 않는다
            return _director;
        }

        // ───────── 보드 화면 묶음 (EditMode) ─────────

        private sealed class BoardScreen
        {
            public RectTransform Canvas;
            public BoardView Board;
            public BoardScreenController Controller;
            public GeneratorService Generators;
            public RestoreSceneView Restore;
            public AugmentSelectionView Augment;
        }

        private BoardScreen NewBoardScreen(bool withRestoreView)
        {
            var s = new BoardScreen();
            s.Canvas = NewUi<RectTransform>("Canvas");
            var root = NewUi<RectTransform>("SafeAreaRoot", s.Canvas);
            s.Board = NewUi<BoardView>("MergeBoard", root);
            ((RectTransform)s.Board.transform).sizeDelta = new Vector2(700, 900); // 7×7 → 칸 100
            var energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            s.Board.gameObject.AddComponent<BoardGeneratorController>().Energy = energy;
            s.Board.VillageId = Village1;
            s.Board.Bind(_db, BoardSetup.CreateForVillage(_db, Village1));

            s.Controller = root.gameObject.AddComponent<BoardScreenController>();
            s.Controller.Board = s.Board;
            s.Controller.Hud = NewUi<TopHudView>("TopHud", root);
            s.Controller.OrderPanel = NewUi<OrderPanelView>("OrderPanel", root);
            s.Controller.AugmentStore = new MemoryAugmentStateStore();
            s.Controller.PlaytestLog = null;
            if (withRestoreView)
            {
                s.Restore = NewUi<RestoreSceneView>("RestoreArea", root);
                ((RectTransform)s.Restore.transform).sizeDelta = new Vector2(1000, 600);
                s.Controller.RestoreView = s.Restore;
            }
            s.Controller.Connect();
            s.Generators = new GeneratorService(_db, s.Board.Model, energy, () => _now, Village1, new MemoryGeneratorStateStore());

            // 증강 선택 화면 (AugmentSelectionView 의 컨트롤러 연결을 흉내 낸다)
            s.Augment = NewUi<AugmentSelectionView>("AugmentSelection", s.Canvas);
            var c = s.Controller;
            System.Action<AugmentRequest> open = r =>
            {
                s.Augment.Bind(_db, c.Orders, c.Augments, c.AugmentTriggers, new SeededRandom(5));
                s.Augment.HandleRequest(r);
            };
            c.AugmentSelectionRequested += open;
            c.RefreshAugmentBoardBlock();
            if (c.AugmentTriggers.TryGetCurrent(out var pending)) open(pending);
            return s;
        }

        private static Vector2Int Put(BoardModel board, ItemRef item)
        {
            Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(item), cell));
            return cell;
        }

        private static void PutRequirements(OrderService orders, BoardModel board, int orderNo)
        {
            foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(orderNo)))
                for (int i = 0; i < r.Count; i++)
                    Put(board, r.Item);
        }

        /// <summary>증강 선택 화면이 열려 있으면 첫 카드를 고르고 획득 연출을 끝낸다 (다음 납품 진행용).</summary>
        private void ResolveAugment(BoardScreen s)
        {
            if (!s.Augment.IsOpen) return;
            Assert.AreEqual(AugmentSelectResult.Selected, s.Augment.ChooseCard(0));
            s.Augment.Tick(100f);
        }

        private Dictionary<SfxEvent, int> Flush()
        {
            var notified = new Dictionary<SfxEvent, int>();
            System.Action<SfxEvent> h = e => notified[e] = (notified.TryGetValue(e, out var n) ? n : 0) + 1;
            int before = _player.Sfx.Count;
            _director.SfxPlayed += h;
            _director.FlushSfx();
            _director.SfxPlayed -= h;

            // 사운드 서비스(가짜 재생기)가 실제로 받은 재생 요청
            var played = new Dictionary<SfxEvent, int>();
            for (int i = before; i < _player.Sfx.Count; i++)
            {
                var e = _player.Sfx[i];
                played[e] = (played.TryGetValue(e, out var n) ? n : 0) + 1;
                Assert.AreSame(_fxConfig.GetSfx(e).Clip, _player.SfxClips[i], $"{e}: 연결표의 클립으로 요청");
            }
            CollectionAssert.AreEquivalent(notified, played, "알림과 재생 요청이 같다");
            return played;
        }

        private static void AssertOnly(Dictionary<SfxEvent, int> played, params SfxEvent[] expected)
        {
            Assert.AreEqual(expected.Length, played.Count,
                $"재생된 효과음: {string.Join(", ", played.Keys)} / 기대: {string.Join(", ", expected)}");
            foreach (var e in expected)
            {
                Assert.IsTrue(played.TryGetValue(e, out var n), $"{e} 효과음이 나지 않았다");
                Assert.AreEqual(1, n, $"{e} 효과음은 1회");
            }
        }

        // ───────── 설정 (ART-13·ART-14 결과물 연결) ─────────

        [Test]
        public void Config_HasClipForEverySfxEvent_AndBothBgm_AndFxArt()
        {
            foreach (SfxEvent e in System.Enum.GetValues(typeof(SfxEvent)))
            {
                var entry = _fxConfig.GetSfx(e);
                Assert.IsNotNull(entry, $"{e} 설정 없음");
                Assert.AreEqual(CatMergeTownAudioSetup.SfxFiles[e], entry.clipKey, $"{e} 주소");
                Assert.IsNotNull(entry.Clip, $"{e} 클립 없음 (Art/Audio/{CatMergeTownAudioSetup.SfxFiles[e]}.wav)");
            }
            Assert.IsNotNull(_fxConfig.LobbyBgm, "로비 BGM");
            Assert.IsNotNull(_fxConfig.VillageBgm, "마을 공용 BGM");
            Assert.AreNotSame(_fxConfig.LobbyBgm, _fxConfig.VillageBgm);
            foreach (FxEvent e in System.Enum.GetValues(typeof(FxEvent)))
            {
                var fx = _fxConfig.GetFx(e);
                Assert.IsNotNull(fx, $"{e} 이펙트 설정 없음");
                Assert.IsTrue(fx.sprites.Count > 0 && fx.sprites.TrueForAll(sp => sp != null), $"{e} 이펙트 그림 없음");
                Assert.Greater(fx.durationSec, 0f);
            }
        }

        // ───────── 효과음 정리 규칙 ─────────

        [Test]
        public void SfxQueue_SameEventOncePerFrame_ButtonYieldsToEventSfx()
        {
            var q = new SfxQueue();
            q.Request(SfxEvent.Merge);
            q.Request(SfxEvent.Merge);
            CollectionAssert.AreEqual(new[] { SfxEvent.Merge }, q.Flush(), "같은 프레임 같은 효과음은 1회");

            q.Request(SfxEvent.Button);
            CollectionAssert.AreEqual(new[] { SfxEvent.Button }, q.Flush(), "버튼만 눌렀으면 버튼음");

            q.Request(SfxEvent.Button);
            q.Request(SfxEvent.Deliver);
            CollectionAssert.AreEqual(new[] { SfxEvent.Deliver }, q.Flush(), "납품 버튼 → 납품음만");
            Assert.AreEqual(1, q.PlayCount(SfxEvent.Button));
            Assert.AreEqual(1, q.PlayCount(SfxEvent.Deliver));
            CollectionAssert.IsEmpty(q.Flush(), "요청이 없으면 아무것도 안 난다");
        }

        // ───────── 완료 기준 1·2: 머지 → 머지음 1회 + 결과 칸 머지 팝 ─────────

        [Test]
        public void Merge_PlaysMergeSfxOnce_AndPopAtResultCell()
        {
            var s = NewBoardScreen(false);
            var d = NewDirector(s.Controller);
            Flush();

            var a = Put(s.Board.Model, Wheat);
            var b = Put(s.Board.Model, Wheat);
            Assert.AreEqual(BoardMoveResult.Merged, s.Board.Model.Drop(a, b));

            AssertOnly(Flush(), SfxEvent.Merge);
            Assert.AreEqual(1, d.Fx.SpawnCount(FxEvent.MergePop), "머지 팝 1회");
            var pop = d.Fx.Active[d.Fx.Active.Count - 1];
            Assert.AreEqual(FxEvent.MergePop, pop.Event);
            Assert.AreSame(s.Board.BoardRect, pop.Root.parent, "보드 위에 그린다");
            Assert.AreEqual(s.Board.BoardRect.childCount - 1, pop.Root.GetSiblingIndex(), "조각보다 앞");
            var layout = s.Board.Layout;
            Assert.Less(Vector2.Distance(layout.CellCenter(b), pop.Root.anchoredPosition), 0.01f, "결과 칸(놓은 칸) 위치");
            Assert.AreEqual(layout.CellSize * _fxConfig.GetFx(FxEvent.MergePop).sizeScale, pop.Root.sizeDelta.x, 0.01f);
            foreach (var img in pop.Images) Assert.IsFalse(img.raycastTarget, "이펙트가 드래그를 막지 않는다");

            // 재생 시간이 지나면 사라진다.
            d.Fx.Tick(_fxConfig.GetFx(FxEvent.MergePop).durationSec + 0.01f);
            Assert.AreEqual(0, d.Fx.Active.Count);
            Assert.IsNull(s.Board.BoardRect.Find("Fx_MergePop"));
        }

        [Test]
        public void FailedDrop_NoMergeSfx()
        {
            var s = NewBoardScreen(false);
            NewDirector(s.Controller);
            Flush();
            var a = Put(s.Board.Model, Wheat);
            Assert.IsTrue(s.Board.Model.TryFindNearestEmpty(a, out var empty));
            Assert.AreEqual(BoardMoveResult.Moved, s.Board.Model.Drop(a, empty));
            CollectionAssert.IsEmpty(Flush().Keys, "이동만 하면 머지음 없음");
        }

        // ───────── 완료 기준 1: 생산 ─────────

        [Test]
        public void Produce_PlaysProduceSfxOnce_AndFxAtProducedCell()
        {
            var s = NewBoardScreen(false);
            var d = NewDirector(s.Controller);
            d.GeneratorsOverride = s.Generators;
            d.Sync();
            Flush();

            Vector2Int produced = default;
            s.Generators.Produced += (g, cell, item) => produced = cell;
            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            AssertOnly(Flush(), SfxEvent.Produce);
            Assert.AreEqual(1, d.Fx.SpawnCount(FxEvent.Produce));
            var fx = d.Fx.Active[d.Fx.Active.Count - 1];
            Assert.Less(Vector2.Distance(s.Board.Layout.CellCenter(produced), fx.Root.anchoredPosition), 0.01f);

            Assert.AreEqual(ProduceResult.Produced, s.Generators.Tap(WheatBasket));
            AssertOnly(Flush(), SfxEvent.Produce);
        }

        // ───────── 완료 기준 1: 납품(버튼 탭 포함) → 납품음 1회 + 주민 반응 ─────────

        [Test]
        public void DeliverButton_PlaysDeliverOnce_NotButtonSfx()
        {
            var s = NewBoardScreen(false);
            var d = NewDirector(s.Controller);
            Flush();

            var button = NewUi<Button>("DeliverButton", s.Canvas);
            button.onClick.AddListener(() => s.Controller.Orders.TryDeliver(1));
            Assert.IsTrue(d.HookButton(button));
            Assert.IsFalse(d.HookButton(button), "같은 버튼에 두 번 붙이지 않는다");

            Put(s.Board.Model, new ItemRef("A", 2)); // 주문 1: 밀가루 ×1
            button.onClick.Invoke();
            AssertOnly(Flush(), SfxEvent.Deliver);
            Assert.AreEqual(1, d.Fx.SpawnCount(FxEvent.Deliver), "납품 시 주민 반응 이펙트");
            Assert.AreSame(s.Controller.OrderPanel.transform, d.Fx.Active[d.Fx.Active.Count - 1].Root.parent,
                "대사 창이 없으면 주문 패널 위");
        }

        [Test]
        public void ButtonTap_PlaysButtonSfxOnce()
        {
            var s = NewBoardScreen(false);
            var d = NewDirector(s.Controller);
            Flush();
            var button = NewUi<Button>("AnyButton", s.Canvas);
            d.ScanButtons();
            button.onClick.Invoke();
            AssertOnly(Flush(), SfxEvent.Button);
            button.onClick.Invoke();
            button.onClick.Invoke(); // 같은 프레임 연타
            AssertOnly(Flush(), SfxEvent.Button);
        }

        // ───────── 완료 기준 1: 복구 단계 전환 · 증강 선택 ─────────

        [Test]
        public void RestoreStageChange_PlaysRestoreSfxOncePerStage_WithFxOnRestoreArea()
        {
            var s = NewBoardScreen(true);
            var d = NewDirector(s.Controller);
            Flush();

            int stageChanges = 0;
            s.Controller.Restore.StageChanged += _ => stageChanges++;
            int restoreSfx = 0;
            d.SfxPlayed += e => { if (e == SfxEvent.RestoreStage) restoreSfx++; };

            var orders = s.Controller.Orders;
            int guard = 0;
            while (orders.OpenOrders.Count > 0 && guard++ < 20)
            {
                ResolveAugment(s);
                Flush();
                int no = orders.OpenOrders[0].OrderNo;
                int before = stageChanges;
                PutRequirements(orders, s.Board.Model, no);
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(no), $"주문 {no}");
                var played = Flush();
                Assert.AreEqual(1, played[SfxEvent.Deliver], $"주문 {no} 납품음 1회");
                if (stageChanges > before)
                {
                    Assert.AreEqual(1, played[SfxEvent.RestoreStage], $"주문 {no}: 복구 단계 전환음 1회");
                    s.Restore.Presentation.Tick(100f); // 연출 끝
                    s.Restore.Presentation.Tick(100f);
                }
                else Assert.IsFalse(played.ContainsKey(SfxEvent.RestoreStage), $"주문 {no}: 단계 그대로면 복구음 없음");
            }
            Assert.AreEqual(2, stageChanges, "마을 1 복구 0→40→100% (단계 전환 2회)");
            Assert.AreEqual(stageChanges, restoreSfx, "단계 전환마다 1회");
            Assert.AreEqual(stageChanges, d.Fx.SpawnCount(FxEvent.RestoreStage), "대표 장소 이펙트");
        }

        [Test]
        public void AugmentCardTap_PlaysAugmentSfxOnce_NotButtonSfx()
        {
            var s = NewBoardScreen(false);
            var d = NewDirector(s.Controller);
            Put(s.Board.Model, new ItemRef("A", 2));
            Assert.AreEqual(DeliverResult.Delivered, s.Controller.Orders.TryDeliver(1));
            Assert.IsTrue(s.Augment.IsOpen, "튜토리얼 주문 1 → 첫 증강 화면");
            Flush();

            d.ScanButtons();
            s.Augment.CardViews[0].Button.onClick.Invoke();
            Assert.IsFalse(s.Augment.IsPlayingAcquire, "첫 탭 = 카드 선택(확대)만");
            s.Augment.CardViews[0].Button.onClick.Invoke();
            Assert.IsTrue(s.Augment.IsPlayingAcquire, "같은 카드 두 번째 탭 → 확정");
            AssertOnly(Flush(), SfxEvent.AugmentSelect);
        }

        [Test]
        public void GameAudio_WithoutDirector_DoesNothing()
        {
            Assert.IsFalse(GameAudio.Play(SfxEvent.Merge));
            var d = NewDirector(null);
            Assert.AreSame(d, GameAudio.Active);
            Assert.IsTrue(GameAudio.Play(SfxEvent.AugmentSelect));
            AssertOnly(Flush(), SfxEvent.AugmentSelect);
        }

        // ───────── 완료 기준 3: 로비 BGM ↔ 마을 BGM ─────────

        [Test]
        public void BgmSelector_LobbyScreensWin_VillageOtherwise_KeepWhenNeither()
        {
            Assert.AreEqual(BgmTrack.Lobby, BgmSelector.Decide(true, false));
            Assert.AreEqual(BgmTrack.Lobby, BgmSelector.Decide(true, true), "로비가 보드 위에 열려 있으면 로비 곡");
            Assert.AreEqual(BgmTrack.Village, BgmSelector.Decide(false, true));
            Assert.AreEqual(BgmTrack.None, BgmSelector.Decide(false, false));
        }

        private static void CallPrivate(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        [Test]
        public void Bgm_VillageThenLobbyThenVillage_SwitchesOnScreenChange()
        {
            // 앱 실행: 보드 화면 + 기기 저장 + 로비 (LobbyTests 와 같은 묶음)
            var source = ScriptableObject.CreateInstance<GameDataSource>();
            source.config = _config;
            var layout = ScriptableObject.CreateInstance<LobbyLayout>();
            _cleanup.Add(source);
            _cleanup.Add(layout);

            var canvas = NewUi<RectTransform>("Canvas");
            var safe = NewUi<RectTransform>("SafeAreaRoot", canvas);
            var view = NewUi<BoardView>("MergeBoard", safe);
            view.DataSource = source;
            var gens = view.gameObject.AddComponent<BoardGeneratorController>();
            CallPrivate(gens, "Awake");
            CallPrivate(gens, "OnEnable");
            var screen = safe.gameObject.AddComponent<BoardScreenController>();
            screen.Board = view;
            screen.PlaytestLog = null;
            screen.AugmentStore = new MemoryAugmentStateStore();
            screen.Connect();

            var bootGo = new GameObject("GameSave");
            _cleanup.Add(bootGo);
            var boot = bootGo.AddComponent<GameSaveBootstrap>();
            boot.Board = view;
            boot.Screen = screen;
            boot.StartNextVillageWithoutLobby = false;
            var lobby = NewUi<LobbyScreenView>("Lobby", canvas);
            lobby.Boot = boot;
            lobby.Screen = screen;
            lobby.Layout = layout;
            lobby.Attach();

            var d = NewDirector(screen);
            d.Lobby = lobby;
            var changes = new List<BgmTrack>();
            d.BgmChanged += t => changes.Add(t);

            boot.Boot(new GameSaveService(new MemorySaveStorage()), _db, () => GameTime.Now);
            d.Sync();
            Assert.AreEqual(BgmTrack.Village, d.RefreshBgm(), "처음 실행 = 마을 1 보드 → 마을 BGM");
            Assert.AreSame(_fxConfig.VillageBgm, _player.LastBgmClip);

            // 마을 1 완료 → 로비
            var orders = screen.Orders;
            int guard = 0;
            while (orders.OpenOrders.Count > 0 && guard++ < 50)
            {
                int no = orders.OpenOrders[0].OrderNo;
                PutRequirements(orders, view.Model, no);
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(no));
            }
            Assert.AreEqual(BgmTrack.Village, d.RefreshBgm(), "복구 완료 연출 중에는 아직 마을");
            Assert.IsTrue(screen.LeaveCompletedVillage());
            Assert.IsTrue(lobby.IsShown);
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm(), "로비 → 로비 BGM");
            Assert.AreSame(_fxConfig.LobbyBgm, _player.LastBgmClip, "로비 BGM 클립");

            // 로비에서 마을 2 입장
            lobby.TapSkip();
            Assert.IsTrue(lobby.TapPin(Village2));
            d.Sync();
            Assert.AreEqual(BgmTrack.Village, d.RefreshBgm(), "마을 2 → 마을 공용 BGM");
            Assert.AreEqual(BgmTrack.Village, d.RefreshBgm(), "같은 화면이면 다시 바꾸지 않는다");

            CollectionAssert.AreEqual(new[] { BgmTrack.Village, BgmTrack.Lobby, BgmTrack.Village }, changes);
            Assert.AreEqual(3, d.BgmChangeCount);
            CollectionAssert.AreEqual(changes, _player.Bgm, "재생기도 바뀔 때만 1번씩 (같은 BGM 겹쳐 틀지 않음)");
            lobby.Detach();
        }

        [Test]
        public void Bgm_TitleShown_PlaysLobbyBgm()
        {
            var title = NewUi<TitleScreenView>("Title");
            var d = NewDirector(null);
            d.Title = title;
            Assert.AreEqual(BgmTrack.None, d.RefreshBgm(), "아무 화면도 없으면 정하지 않는다");
            title.Show();
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm(), "타이틀 = 로비 BGM");
        }
    }
}
