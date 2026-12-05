using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Timing;
using CatMergeTown.Tutorial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-084 완료 기준: 오프닝 컷 5 = 마을 1 보드 배경(같은 에셋), 두 번째 실행부터는 오프닝 없음.
    /// T-095 로 흐름이 바뀜: 터치 시작 → (첫 실행) 인트로 → 로비. 끝까지 봐도·SKIP 해도 로비, 인트로를 본 뒤 재실행하면 바로 로비.
    /// 컷 5 끝은 로비가 드러나는 전환이고 첫 생산기 반짝임은 로비가 없는 구성에서만 (대본에서 켰을 때) 동작한다.
    /// 실제 데이터 테이블 + 메모리 저장소로 보드 화면·기기 저장·로비·튜토리얼 안내·오프닝을 묶는다.
    /// </summary>
    public partial class OpeningBoardHandoffTests // T-085 스킵 버튼 테스트: OpeningBoardHandoffTests.Skip.cs
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
        }

        private const string Village1 = "V01";
        private const string BoardBackgroundSetPath = "Assets/CatMergeTown/Data/BoardBackgroundSet.asset";
        private const string OpeningScriptPath = "Assets/CatMergeTown/Data/OpeningScript.asset";
        private const string Village1BackgroundPath = "Assets/CatMergeTown/Art/Backgrounds/bg_board_village01.png";

        /// <summary>안 A 대본: 컷 1~4 = 4+5+5+6 = 20초 → 컷 5 는 20~23초.</summary>
        private const float Cut5Start = 20f;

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
            _cleanup.AddRange(new Object[] { _config, timeConfig, _source, _layout });
            GameTime.SetService(new GameTimeService(timeConfig, false, new FakeClock(), new MemoryTimeStateStore()));
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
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
            public TutorialGuideView Guide;
            public BoardBackgroundView Background;
            public OpeningView Opening;
            public TitleScreenView Title;
            public NpcDialogueView Dialogue; // T-099: withDialogue 일 때만 (메인 씬처럼 주민 대사 창)
        }

        private static void CallPrivate(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(target, null);

        private Sprite NewSprite(string name)
        {
            var tex = new Texture2D(4, 4);
            _cleanup.Add(tex);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
            sprite.name = name;
            _cleanup.Add(sprite);
            return sprite;
        }

        private OpeningScript NewScript(BoardBackgroundSet backgrounds, bool withSparkle = true)
        {
            var script = ScriptableObject.CreateInstance<OpeningScript>();
            _cleanup.Add(script);
            script.pages = OpeningScript.DefaultPages();
            script.boardBackgrounds = backgrounds;
            if (withSparkle) script.sparkleSprite = NewSprite("fx_sparkle");
            return script;
        }

        private static BoardBackgroundSet LoadShippedBackgrounds()
        {
            var set = AssetDatabase.LoadAssetAtPath<BoardBackgroundSet>(BoardBackgroundSetPath);
            Assert.IsNotNull(set, "BoardBackgroundSet.asset (T-067)");
            Assert.IsNotNull(set.GetBackground(Village1), "마을 1 보드 배경");
            return set;
        }

        /// <summary>앱 실행: 보드 배경 + 보드 화면 + 기기 저장 + 로비 + 튜토리얼 안내 + 오프닝 (메인 씬 구성을 흉내 낸다).</summary>
        private Session Launch(ISaveStorage storage, OpeningScript script) => Launch(storage, script, false);

        /// <summary>withTitle = 타이틀 화면을 띄운 채 시작한다 (T-066: 화면 터치로 닫힘, 시작 버튼 없음).</summary>
        private Session Launch(ISaveStorage storage, OpeningScript script, bool withTitle) =>
            Launch(storage, script, withTitle, false);

        /// <summary>withDialogue = 실제 대사 표(npcs·order_dialogues)로 주민 대사 창을 붙인다 (마을 시작 시 주문 요청 대사).</summary>
        private Session Launch(ISaveStorage storage, OpeningScript script, bool withTitle, bool withDialogue)
        {
            var s = new Session { Root = new GameObject("Canvas", typeof(RectTransform)) };
            _cleanup.Add(s.Root);

            var bgGo = new GameObject("BoardBackground", typeof(RectTransform));
            bgGo.transform.SetParent(s.Root.transform, false);
            s.Background = bgGo.AddComponent<BoardBackgroundView>();
            s.Background.Backgrounds = script != null ? script.boardBackgrounds : null;

            var safe = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safe.transform.SetParent(s.Root.transform, false);

            var viewGo = new GameObject("MergeBoard", typeof(RectTransform));
            viewGo.transform.SetParent(safe.transform, false);
            s.View = viewGo.AddComponent<BoardView>();
            s.View.DataSource = _source;
            var gens = viewGo.AddComponent<BoardGeneratorController>();
            CallPrivate(gens, "Awake");
            CallPrivate(gens, "OnEnable");
            s.Background.Board = s.View;
            s.Background.Connect();

            s.Screen = safe.AddComponent<BoardScreenController>();
            s.Screen.Board = s.View;
            s.Screen.PlaytestLog = null;
            if (withDialogue)
            {
                var dlgGo = new GameObject("NpcDialogue", typeof(RectTransform));
                dlgGo.transform.SetParent(safe.transform, false);
                s.Dialogue = dlgGo.AddComponent<NpcDialogueView>();
                s.Dialogue.SetDatabase(DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv")));
                s.Screen.Dialogue = s.Dialogue;
            }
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

            var guideGo = new GameObject("TutorialGuide", typeof(RectTransform));
            guideGo.transform.SetParent(s.Root.transform, false);
            s.Guide = guideGo.AddComponent<TutorialGuideView>();
            s.Guide.Controller = s.Screen;
            s.Guide.Subscribe();

            var openingGo = new GameObject("Opening", typeof(RectTransform));
            openingGo.transform.SetParent(s.Root.transform, false);
            var ort = (RectTransform)openingGo.transform;
            ort.anchorMin = Vector2.zero;
            ort.anchorMax = Vector2.one;
            ort.offsetMin = ort.offsetMax = Vector2.zero;
            s.Opening = openingGo.AddComponent<OpeningView>();
            s.Opening.Boot = s.Boot;
            s.Opening.Title = null; // 타이틀 없음 = 바로 재생
            if (withTitle)
            {
                var titleGo = new GameObject("Title", typeof(RectTransform));
                titleGo.transform.SetParent(s.Root.transform, false);
                s.Title = titleGo.AddComponent<TitleScreenView>();
                s.Title.Layout = _layout;
                s.Title.Show();
                s.Opening.Title = s.Title; // 타이틀 화면 터치 뒤 재생
            }
            s.Opening.Script = script;
            s.Opening.Config = _config;
            s.Opening.Lobby = s.Lobby;
            s.Opening.Tutorial = s.Guide;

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

        private static void TickUntil(OpeningView view, float seconds, float step = 0.1f)
        {
            float t = 0f;
            while (t + step <= seconds + 1e-4f)
            {
                view.Tick(step);
                t += step;
            }
            if (seconds - t > 1e-4f) view.Tick(seconds - t);
        }

        private static void PlayToEnd(OpeningView view)
        {
            float t = 0f;
            while (view.IsPlaying && t < 60f)
            {
                view.Tick(0.1f);
                t += 0.1f;
            }
            Assert.IsFalse(view.IsPlaying, "오프닝이 스스로 끝난다");
        }

        // ───────── 화면 흐름 ─────────

        [Test]
        public void FirstLaunch_OpeningEnds_NextScreenIsLobby()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()));
            Assert.AreEqual(StartLocation.Village, s.Boot.Plan.Location, "첫 실행 = 마을 1 보드를 뒤에 열어 둔다");
            Assert.IsFalse(s.Lobby.IsShown);

            Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow(), "첫 실행 → 오프닝");
            Assert.IsTrue(s.Opening.IsPlaying);
            Assert.IsFalse(s.Lobby.IsShown, "오프닝 중에는 아직 로비가 아니다");
            Assert.AreEqual(OpeningExitScreen.None, s.Opening.ExitScreen, "재생 중에는 아직 다음 화면이 없다");

            PlayToEnd(s.Opening);

            Assert.IsFalse(s.Opening.IsShown, "오프닝 화면 닫힘");
            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "T-095: 다음 화면 = 로비");
            Assert.IsTrue(s.Lobby.IsShown, "로비 월드맵이 보인다");
            Assert.AreEqual(Village1, s.Lobby.TargetVillageId, "로비 카메라가 마을 1 핀을 비춘다");

            // 로비에서 마을 1 핀 → 뒤에 열려 있던 마을 1 보드 + 튜토리얼 1단계
            Assert.IsTrue(s.Lobby.TapPin(Village1), "마을 1 입장");
            Assert.IsFalse(s.Lobby.IsShown);
            Assert.AreEqual(Village1, s.View.VillageId, "마을 1 보드");
            Assert.IsNotNull(s.View.Model);
            Assert.IsNotNull(s.Guide.Flow);
            Assert.IsTrue(s.Guide.Flow.IsActive, "튜토리얼 진행 중");
            Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, "튜토리얼 1단계");
            Quit(s);
        }

        [Test]
        public void FirstLaunch_SkippedOpening_NextScreenIsLobby()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()));
            Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow());
            s.Opening.Tick(2f);
            Assert.IsTrue(s.Opening.Skip(), "SKIP");
            Assert.IsTrue(s.Opening.Player.WasSkipped);
            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "T-095: SKIP 해도 다음 화면 = 로비");
            Assert.IsTrue(s.Lobby.IsShown);
            Assert.IsTrue(s.Lobby.TapPin(Village1));
            Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, "마을 1 입장 → 튜토리얼 1단계");
            Quit(s);
        }

        [Test]
        public void SecondLaunch_NoOpening_GoesToLobby()
        {
            var storage = new MemorySaveStorage();
            var first = Launch(storage, NewScript(LoadShippedBackgrounds()));
            Assert.AreEqual(StartFlowScreen.Opening, first.Opening.RunStartFlow());
            PlayToEnd(first.Opening);
            Quit(first);

            var second = Launch(storage, NewScript(LoadShippedBackgrounds()));
            Assert.IsTrue(second.Boot.Save.Data.openingSeen, "저장 값: 오프닝 봤음");
            Assert.AreEqual(StartFlowScreen.Lobby, second.Opening.RunStartFlow(), "두 번째 실행 → 인트로 없이 로비");
            Assert.IsFalse(second.Opening.IsShown, "오프닝 없음");
            Assert.AreEqual(OpeningExitScreen.None, second.Opening.ExitScreen, "오프닝을 재생하지 않았다");
            Assert.IsTrue(second.Lobby.IsShown, "로비");
            Assert.AreEqual(Village1, second.Lobby.TargetVillageId, "다음 마을 = 마을 1");

            Assert.IsTrue(second.Lobby.TapPin(Village1), "마을 1 핀 → 저장된 마을 1 로 이어 한다");
            Assert.AreEqual(Village1, second.View.VillageId);
            Assert.IsNotNull(second.View.Model);
            Quit(second);
        }

        // ───────── 흐름 결정 규칙 (T-095) ─────────

        [Test]
        public void Rules_StartFlow_FirstRunOpeningThenLobby_SeenGoesStraightToLobby()
        {
            var firstPlan = new StartPlan(StartLocation.Village, Village1, false, null);
            var fresh = new SaveData();
            Assert.AreEqual(StartFlowScreen.Opening, StartFlowRules.AfterTouch(fresh, firstPlan, true), "첫 실행 → 인트로");
            Assert.AreEqual(StartFlowScreen.Lobby, StartFlowRules.AfterOpening(false, true), "인트로 끝 → 로비");
            Assert.AreEqual(StartFlowScreen.Lobby, StartFlowRules.AfterOpening(true, true), "SKIP → 로비");

            var seen = new SaveData { openingSeen = true };
            Assert.AreEqual(StartFlowScreen.Lobby, StartFlowRules.AfterTouch(seen, firstPlan, true), "인트로 본 뒤 → 바로 로비");
            Assert.AreEqual(StartFlowScreen.Lobby,
                StartFlowRules.AfterTouch(seen, new StartPlan(StartLocation.Village, Village1, true, null), true), "마을 저장본이 있어도 로비");
            Assert.AreEqual(StartFlowScreen.Lobby,
                StartFlowRules.AfterTouch(seen, new StartPlan(StartLocation.Lobby, "V02", false, null), true), "마을 완료 뒤 → 로비");

            Assert.AreEqual(StartFlowScreen.Board, StartFlowRules.AfterOpening(false, false), "로비 화면이 없는 구성 → 보드 (예전 흐름)");
            Assert.AreEqual(StartFlowScreen.Board, StartFlowRules.AfterTouch(seen, firstPlan, false));
            Assert.AreEqual(StartFlowScreen.None, StartFlowRules.AfterTouch(null, firstPlan, true), "저장 없음");
        }

        [Test]
        public void NoLobbyConnected_OpeningEnds_FallsBackToVillage1Tutorial()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()));
            s.Opening.Lobby = null; // 로비 화면이 없는 구성
            Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow());
            PlayToEnd(s.Opening);
            Assert.AreEqual(OpeningExitScreen.VillageBoardTutorial, s.Opening.ExitScreen, "로비가 없으면 예전처럼 마을 1 + 튜토리얼");
            Quit(s);
        }

        // ───────── 타이틀 화면 터치 뒤 분기 (T-066: 시작 버튼 없음) ─────────

        [Test]
        public void TitleTouch_FirstLaunch_PlaysOpening()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()), withTitle: true);
            Assert.IsTrue(s.Title.IsShown, "타이틀이 먼저 뜬다");
            Assert.IsEmpty(s.Title.GetComponentsInChildren<UnityEngine.UI.Button>(true), "타이틀에 시작 버튼 없음");

            Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow(), "첫 실행 → 오프닝 예약");
            Assert.IsFalse(s.Opening.IsPlaying, "타이틀을 터치하기 전에는 재생하지 않는다");

            s.Title.TapArea.Tap(); // 화면 아무 곳 터치
            Assert.IsFalse(s.Title.IsShown, "터치 → 타이틀 닫힘");
            Assert.IsTrue(s.Opening.IsPlaying, "첫 실행 → 오프닝 재생");

            PlayToEnd(s.Opening);
            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "터치 시작 → 인트로 → 로비 (T-095)");
            Assert.IsTrue(s.Lobby.IsShown);
            Quit(s);
        }

        [Test]
        public void TitleTouch_SecondLaunch_NoOpening_Lobby()
        {
            var storage = new MemorySaveStorage();
            var first = Launch(storage, NewScript(LoadShippedBackgrounds()));
            Assert.AreEqual(StartFlowScreen.Opening, first.Opening.RunStartFlow());
            PlayToEnd(first.Opening);
            Quit(first);

            var second = Launch(storage, NewScript(LoadShippedBackgrounds()), withTitle: true);
            Assert.AreEqual(StartFlowScreen.Lobby, second.Opening.RunStartFlow(), "두 번째 실행 → 인트로 없이 로비");
            Assert.IsFalse(second.Lobby.IsShown, "타이틀을 터치하기 전에는 로비를 열지 않는다");
            second.Title.TapArea.Tap();
            Assert.IsFalse(second.Title.IsShown, "터치 → 타이틀 닫힘");
            Assert.IsFalse(second.Opening.IsPlaying, "터치해도 오프닝을 재생하지 않는다");
            Assert.IsFalse(second.Opening.IsShown);
            Assert.IsTrue(second.Lobby.IsShown, "터치 시작 다음 = 로비 (T-095)");
            Assert.AreEqual(Village1, second.View.VillageId, "마을 1 보드는 뒤에 이어 하기 상태로 열려 있다");
            Quit(second);
        }

        [Test]
        public void Rules_ExitScreen_FromScreenState()
        {
            Assert.AreEqual(OpeningExitScreen.VillageBoardTutorial,
                OpeningRules.ExitScreen(false, "V01", true, "V01", TutorialStep.OrderIntro));
            Assert.AreEqual(OpeningExitScreen.VillageBoard,
                OpeningRules.ExitScreen(false, "V01", true, "V01", TutorialStep.Done), "튜토리얼 끝남");
            Assert.AreEqual(OpeningExitScreen.VillageBoard,
                OpeningRules.ExitScreen(false, "V02", true, "V01", TutorialStep.OrderIntro), "튜토리얼 마을이 아님");
            Assert.AreEqual(OpeningExitScreen.Lobby,
                OpeningRules.ExitScreen(true, "V01", true, "V01", TutorialStep.OrderIntro));
            Assert.AreEqual(OpeningExitScreen.None,
                OpeningRules.ExitScreen(false, "V01", false, "V01", TutorialStep.OrderIntro), "보드 없음");
        }

        // ───────── 컷 5 = 마을 1 보드 배경 ─────────

        [Test]
        public void Cut5_DrawsSameSpriteAsVillage1BoardBackground()
        {
            var set = LoadShippedBackgrounds();
            var village1 = set.GetBackground(Village1);
            Assert.AreEqual(Village1BackgroundPath, AssetDatabase.GetAssetPath(village1), "마을 1 보드 배경 = bg_board_village01");

            var pages = OpeningScript.DefaultPages();
            Assert.IsTrue(pages[pages.Count - 1].useBoardBackground, "마지막 컷은 보드 배경 컷");

            var s = Launch(new MemorySaveStorage(), NewScript(set));
            Assert.AreSame(village1, s.Background.Art.sprite, "보드 화면 배경");
            Assert.IsTrue(s.Opening.TryAutoPlay());

            TickUntil(s.Opening, Cut5Start + 1.1f); // 디졸브(1초) 끝, 보드 드러나기 전
            Assert.AreEqual(4, s.Opening.Player.PageIndex, "컷 5");
            Assert.AreSame(village1, s.Opening.CurrentCutSprite, "컷 5 그림 = 마을 1 보드 배경과 같은 에셋");
            Assert.AreSame(s.Background.Art.sprite, s.Opening.CurrentCutSprite, "보드 화면 첫 프레임과 같은 그림");
            Assert.IsTrue(s.Opening.IsShowingBoardBackground, "보드 화면과 같은 방식(꽉 채움 + 덮개)");
            Assert.AreEqual(s.Background.Dim.color, s.Opening.CurrentDimColor, "같은 덮개 색");
            Assert.AreEqual(1f, s.Opening.CoverAlpha, 1e-4f, "아직 오프닝이 덮고 있다");
            Quit(s);
        }

        [Test]
        public void Cut5_FallsBackToPageCut_WhenNoBackgroundSet()
        {
            var script = NewScript(null);
            var own = NewSprite("own_cut");
            script.pages[4].cut = own;
            var s = Launch(new MemorySaveStorage(), script);
            Assert.AreSame(own, s.Opening.CutSpriteFor(script.pages[4]), "배경 세트가 없으면 컷 그림");
            Quit(s);
        }

        [Test]
        public void ShippedOpeningScript_IfUpgraded_Cut5IsVillage1BoardBackground()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(OpeningScriptPath);
            if (asset == null) Assert.Ignore("OpeningScript.asset 아직 없음 (에디터를 열면 셋업이 만든다)");
            if (asset.scriptVersion < OpeningScript.CurrentScriptVersion)
                Assert.Ignore("OpeningScript.asset 이 아직 예전 대본 (에디터를 열면 셋업이 T-084 대본으로 바꾼다)");

            var set = LoadShippedBackgrounds();
            var last = asset.pages[asset.pages.Count - 1];
            Assert.IsTrue(last.useBoardBackground);
            Assert.AreSame(set, asset.boardBackgrounds, "보드 화면과 같은 BoardBackgroundSet 에셋");
            // T-054: 보드 배경은 Addressables(마을 그룹)에서 불러오므로 컷 5 는 그림을 직접 들지 않고 BoardBackgroundSet 주소로 그린다
            Assert.IsNull(last.cut, "컷 5 cut 은 비어 있다 (보드 배경 그림을 직접 참조하면 번들과 중복 포함)");
            Assert.AreEqual(Village1BackgroundPath, AssetDatabase.GetAssetPath(set.GetBackground(Village1)), "마을 1 보드 배경 = bg_board_village01");
            Assert.IsNotNull(asset.sparkleSprite, "fx_sparkle 연결");
            StringAssert.Contains("fx_sparkle", AssetDatabase.GetAssetPath(asset.sparkleSprite));
        }

        // ───────── 보드 드러남·첫 생산기 반짝임 ─────────

        [Test]
        public void DefaultScript_Cut5_RevealsWithoutSparkle()
        {
            // T-095: 컷 5 끝은 로비 전환 → 아래 화면 드러남은 남기고 첫 생산기 반짝임은 뺐다.
            var page = OpeningScript.DefaultPages()[4];
            Assert.IsTrue(page.useBoardBackground, "마을 1 풍경 컷");
            Assert.IsTrue(page.revealBoard, "아래 화면(로비) 드러남");
            Assert.IsFalse(page.sparkle, "첫 생산기 반짝임 없음");
            var tl = new OpeningTimeline(OpeningScript.DefaultPages(), 30f, new OpeningScript.Playback());
            for (float t = 0f; t <= tl.Duration; t += 0.1f)
                Assert.IsFalse(tl.Evaluate(t).IsSparkling, $"{t}초: 반짝임 없음");
        }

        /// <summary>반짝임 기능 자체(T-084)는 대본에서 켜면 그대로 동작한다.</summary>
        private static List<OpeningScript.Page> PagesWithCut5Sparkle()
        {
            var pages = OpeningScript.DefaultPages();
            pages[4].sparkle = true;
            return pages;
        }

        [Test]
        public void Timeline_Cut5_RevealsBoardThenSparkles_BeforeEnd()
        {
            var settings = new OpeningScript.Playback();
            var tl = new OpeningTimeline(PagesWithCut5Sparkle(), 30f, settings);
            Assert.AreEqual(23f, tl.Duration, 1e-4f);

            for (float t = 0f; t < Cut5Start; t += 0.5f)
            {
                var f = tl.Evaluate(t);
                Assert.AreEqual(1f, f.CoverAlpha, 1e-4f, $"{t}초: 컷 1~4 는 오프닝이 덮는다");
                Assert.IsFalse(f.IsSparkling, $"{t}초: 반짝임 없음");
            }

            var page = PagesWithCut5Sparkle()[4];
            float revealStart = Cut5Start + page.revealBoardAt;
            float sparkleStart = Cut5Start + page.sparkleAt;
            Assert.AreEqual(1f, tl.Evaluate(revealStart - 0.01f).CoverAlpha, 1e-3f);
            Assert.AreEqual(0.5f, tl.Evaluate(revealStart + settings.boardRevealSec * 0.5f).CoverAlpha, 1e-3f, "드러나는 중");
            Assert.AreEqual(0f, tl.Evaluate(revealStart + settings.boardRevealSec).CoverAlpha, 1e-3f, "보드가 다 보인다");
            Assert.LessOrEqual(revealStart + settings.boardRevealSec, sparkleStart + 1e-4f, "보드(첫 생산기)가 보인 뒤 반짝임");

            Assert.IsFalse(tl.Evaluate(sparkleStart - 0.01f).IsSparkling);
            var mid = tl.Evaluate(sparkleStart + 0.1f);
            Assert.IsTrue(mid.IsSparkling, "컷 5 끝 무렵 반짝임");
            Assert.AreEqual(4, mid.CutIndex);
            Assert.LessOrEqual(sparkleStart + settings.sparkleDurationSec, tl.Duration + 1e-4f, "반짝임을 다 보여 준 뒤 끝난다");
            Assert.IsFalse(tl.Evaluate(sparkleStart + settings.sparkleDurationSec + 0.01f).IsSparkling);
        }

        [Test]
        public void View_Cut5_RevealsLobbyBeneath_NoSparkle_ThenLobby()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds()));
            Assert.IsTrue(s.Opening.TryAutoPlay());
            var page = OpeningScript.DefaultPages()[4];
            TickUntil(s.Opening, Cut5Start + page.revealBoardAt - 0.1f);
            Assert.AreEqual(1f, s.Opening.CoverAlpha, 1e-4f, "드러나기 전에는 오프닝이 덮는다");
            Assert.IsFalse(s.Lobby.IsShown, "아직 로비를 열지 않는다");

            TickUntil(s.Opening, 0.4f);
            Assert.Less(s.Opening.CoverAlpha, 1f, "드러나는 중");
            Assert.IsTrue(s.Lobby.IsShown, "드러나기 시작할 때 오프닝 아래에 로비를 연다 (로비 전환 연출)");
            Assert.IsTrue(s.Opening.IsPlaying);

            TickUntil(s.Opening, 0.5f);
            Assert.AreEqual(0f, s.Opening.CoverAlpha, 1e-3f, "로비 지도가 다 드러났다");
            Assert.IsFalse(s.Opening.IsSparkleVisible, "보드가 보이지 않으므로 반짝임 없음");

            PlayToEnd(s.Opening);
            Assert.AreEqual(0, s.Opening.SparklePlayCount);
            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen);
            Quit(s);
        }

        [Test]
        public void View_Cut5_SparklesOnFirstGenerator_ThenCloses_WhenNoLobby()
        {
            var script = NewScript(LoadShippedBackgrounds());
            script.pages = PagesWithCut5Sparkle();
            var s = Launch(new MemorySaveStorage(), script);
            s.Opening.Lobby = null; // 로비가 없는 구성에서만 보드가 드러나고 반짝인다 (T-084 기능 유지)
            var generator = s.Opening.FindFirstGenerator();
            Assert.IsNotNull(generator, "마을 1 보드에 첫 생산기가 있다");
            Assert.IsTrue(generator.GetComponent<BoardPieceView>().Piece.IsGenerator);

            Assert.IsTrue(s.Opening.TryAutoPlay());
            var page = OpeningScript.DefaultPages()[4];
            TickUntil(s.Opening, Cut5Start + page.sparkleAt - 0.1f);
            Assert.IsFalse(s.Opening.IsSparkleVisible, "반짝임 전");
            Assert.Less(s.Opening.CoverAlpha, 1f, "보드가 드러나는 중");

            TickUntil(s.Opening, 0.3f);
            Assert.AreEqual(0f, s.Opening.CoverAlpha, 1e-3f, "보드(첫 생산기)가 다 드러났다");
            Assert.IsTrue(s.Opening.IsSparkleVisible, "반짝임 재생 중");
            Assert.AreSame(generator, s.Opening.SparkleTarget, "첫 생산기 자리");
            Assert.AreEqual(1, s.Opening.SparklePlayCount);
            Vector3 expected = generator.TransformPoint(generator.rect.center);
            Assert.Less(Vector3.Distance(expected, s.Opening.SparkleRect.position), 0.01f, "생산기 가운데에 그린다");
            Assert.IsTrue(s.Opening.IsPlaying, "반짝임 중에는 아직 오프닝");

            PlayToEnd(s.Opening);
            Assert.IsFalse(s.Opening.IsSparkleVisible);
            Assert.AreEqual(1, s.Opening.SparklePlayCount, "반짝임 1회");
            Assert.AreEqual(OpeningExitScreen.VillageBoardTutorial, s.Opening.ExitScreen);
            Quit(s);
        }

        [Test]
        public void View_WithoutSparkleSprite_SkipsSparkleWithoutErrors()
        {
            var s = Launch(new MemorySaveStorage(), NewScript(LoadShippedBackgrounds(), withSparkle: false));
            Assert.IsTrue(s.Opening.TryAutoPlay());
            PlayToEnd(s.Opening);
            Assert.AreEqual(0, s.Opening.SparklePlayCount);
            Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen);
            Quit(s);
        }
    }
}
