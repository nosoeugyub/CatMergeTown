using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Hud;
using CatMergeTown.Save;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-067 완료 기준: 머지 보드 화면 배경 이미지 (마을별 배경 연결·마을 전환 시 교체·맨 뒤·화면 전체·비율 유지)
    /// + 보드 기본 7×7 (성엽님 결정 11-29) 저장 복원.
    /// </summary>
    public class BoardBackgroundTests
    {
        private static readonly string[] Villages = { "V01", "V02" };

        private GameConfig _config;
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            // EditMode 에서는 OnDisable 이 불리지 않는다 → 집 고침 알림(HomeProgress.TaskDone)을 직접 끊는다
            foreach (var go in _cleanup.OfType<GameObject>().Where(g => g != null))
                foreach (var view in go.GetComponentsInChildren<BoardBackgroundView>(true)) view.Disconnect();
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            Object.DestroyImmediate(_config);
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private GameDatabase LoadDb() =>
            GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));

        private RectTransform NewUi(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent == null) _cleanup.Add(go);
            else go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static bool IsFullStretch(RectTransform rt) =>
            rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one &&
            rt.offsetMin == Vector2.zero && rt.offsetMax == Vector2.zero;

        // ───────── 완료 기준 1: 마을 1·2 모두 보드 배경이 연결되어 있다 ─────────

        [Test]
        public void BackgroundSet_Village1And2_HaveBackgroundSprites()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            Assert.IsNotNull(set, CatMergeTownBoardBackgroundSetup.BackgroundSetPath);
            Assert.AreEqual(CatMergeTownBoardBackgroundSetup.BackgroundSetPath, AssetDatabase.GetAssetPath(set));

            var db = LoadDb();
            foreach (var id in Villages)
            {
                Assert.IsNotNull(db.GetVillage(id), $"villages.csv 에 {id}");
                Assert.IsNotNull(set.GetBackground(id), $"{id} 보드 배경 스프라이트가 비어 있다");
            }
            Assert.AreNotSame(set.GetBackground("V01"), set.GetBackground("V02"), "마을마다 다른 배경 (공용 1장 아님)");
        }

        [Test]
        public void BackgroundSet_UsesDedicatedBoardBackgrounds_T068()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            foreach (var id in Villages)
            {
                var dedicated = CatMergeTownBoardBackgroundSetup.LoadBoardBackground(id);
                Assert.IsNotNull(dedicated, $"{id}: {CatMergeTownBoardBackgroundSetup.BoardBackgroundPath(id)} 가 없다");
                Assert.AreEqual(1080, dedicated.texture.width, $"{id} 배경 가로 (규격표 §5)");
                Assert.AreEqual(2400, dedicated.texture.height, $"{id} 배경 세로 (규격표 §5)");
                Assert.AreEqual(dedicated.name, set.GetBackgroundKey(id), $"{id}: 보드 전용 배경 주소가 연결되어 있어야 한다 (T-054)");
                Assert.AreSame(dedicated, set.Get(id).Background, $"{id}: 보드 전용 배경이 연결되어 있어야 한다");
            }
            Assert.AreNotSame(set.Get("V01").Background, set.Get("V02").Background, "마을마다 다른 배경");
        }

        [Test]
        public void BackgroundSet_EveryVillageInTable_HasBackground()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            foreach (var v in LoadDb().Villages)
                Assert.IsNotNull(set.GetBackground(v.VillageId), $"{v.VillageId} 보드 배경 없음");
        }

        // ───────── 완료 기준 2: 마을 1 → 마을 2 로 들어가면 배경이 바뀐다 ─────────

        [Test]
        public void EnteringVillage2_SwapsBackgroundSprite()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            var db = LoadDb();

            var boardRt = NewUi("MergeBoard");
            boardRt.sizeDelta = new Vector2(700f, 700f);
            var board = boardRt.gameObject.AddComponent<BoardView>();

            var bgRt = NewUi(CatMergeTownBoardBackgroundSetup.BackgroundObjectName);
            var bg = bgRt.gameObject.AddComponent<BoardBackgroundView>();
            bg.Board = board;
            bg.Backgrounds = set;
            bg.Connect();

            board.StartVillage(db, "V01");
            Assert.AreEqual("V01", bg.ShownVillageId);
            Assert.AreSame(set.GetBackground("V01"), bg.Art.sprite);
            Assert.IsTrue(bg.Art.enabled);

            board.StartVillage(db, "V02");
            Assert.AreEqual("V02", bg.ShownVillageId);
            Assert.AreSame(set.GetBackground("V02"), bg.Art.sprite, "마을 2 로 들어가면 마을 2 배경");
            Assert.AreNotSame(set.GetBackground("V01"), bg.Art.sprite);
        }

        [TestCase("V01", "roof", "crates", "bg_board_village01")]
        [TestCase("V02", "apple", "well", "bg_board_village02")]
        public void RepairingMainHouse_SwapsBoardBackground_A27(string village, string mainTask, string otherTask, string key)
        {
            var done = new System.Collections.Generic.HashSet<string>();
            var oldSource = CatMergeTown.Data.HomeProgress.BoardSource;
            var oldStore = CatMergeTown.Data.HomeProgress.Store;
            CatMergeTown.Data.HomeProgress.BoardSource = v => v == village ? done : null;
            CatMergeTown.Data.HomeProgress.Store = new CatMergeTown.Data.MemoryHomeProgressStore();
            BoardBackgroundView bg = null;
            try
            {
                var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
                var db = LoadDb();
                db.Homes = CatMergeTown.Data.HomeTable.FromCsv(db, ReadTable("homes.csv"));
                Assert.IsNotNull(db.Homes.Get(village, set.Get(village).restoredTaskId), "배경을 바꾸는 과제가 homes.csv 에 있다");
                var board = NewUi("MergeBoard").gameObject.AddComponent<BoardView>();
                bg = NewUi("BoardBackground").gameObject.AddComponent<BoardBackgroundView>();
                bg.Backgrounds = set;
                bg.Board = board;
                bg.Connect();
                board.StartVillage(db, village);
                Assert.AreEqual(key, bg.Art.sprite.name, "고치기 전");

                done.Add(otherTask);
                CatMergeTown.Data.HomeProgress.MarkDone(village, otherTask);
                Assert.AreEqual(key, bg.Art.sprite.name, "다른 과제로는 안 바뀐다");

                done.Add(mainTask);
                CatMergeTown.Data.HomeProgress.MarkDone(village, mainTask);
                Assert.AreEqual(key + "_restored", bg.Art.sprite.name, "큰 집을 고치면 바로 바뀐다");
                Assert.AreEqual(2400, bg.Art.sprite.texture.height);

                board.StartVillage(db, village);
                Assert.AreEqual(key + "_restored", bg.Art.sprite.name, "다시 들어와도 고친 모습");
            }
            finally
            {
                if (bg != null) bg.Disconnect();
                CatMergeTown.Data.HomeProgress.BoardSource = oldSource;
                CatMergeTown.Data.HomeProgress.Store = oldStore;
            }
        }

        [Test]
        public void Connect_AfterBoardStarted_ShowsCurrentVillage()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            var board = NewUi("MergeBoard").gameObject.AddComponent<BoardView>();
            board.StartVillage(LoadDb(), "V02");

            var bg = NewUi("BoardBackground").gameObject.AddComponent<BoardBackgroundView>();
            bg.Backgrounds = set;
            bg.Board = board;
            bg.Connect();
            Assert.AreSame(set.GetBackground("V02"), bg.Art.sprite);
        }

        [Test]
        public void MissingVillageBackground_HidesArt()
        {
            var set = ScriptableObject.CreateInstance<BoardBackgroundSet>();
            _cleanup.Add(set);
            var bg = NewUi("BoardBackground").gameObject.AddComponent<BoardBackgroundView>();
            bg.Backgrounds = set;
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("V09"));
            Assert.IsFalse(bg.Show("V09"));
            Assert.IsFalse(bg.Art.enabled);
        }

        // ───────── 완료 기준 3·4: 맨 뒤(형제 순서 0)·화면 전체·비율 유지·반투명 덮개 ─────────

        private static void AssertBackgroundLayout(BoardBackgroundView bg, Transform canvas, Transform safeRoot)
        {
            var rt = (RectTransform)bg.transform;
            Assert.AreSame(canvas, rt.parent, "배경은 UICanvas 바로 아래 (안전 영역 밖까지 화면 전체)");
            Assert.AreEqual(0, rt.GetSiblingIndex(), "배경은 형제 순서 0 (보드·HUD 보다 뒤)");
            Assert.Greater(safeRoot.GetSiblingIndex(), rt.GetSiblingIndex(), "보드·HUD 가 든 SafeAreaRoot 가 배경보다 뒤 순서(위에 그려짐)");
            Assert.IsTrue(IsFullStretch(rt), "배경 RectTransform 이 화면 전체에 늘어나 있다");

            // 그림: 비율 유지 + 부모(화면 전체)를 덮는다 → 카메라 배경색만 보이는 영역이 없다
            Assert.IsNotNull(bg.Art);
            Assert.AreSame(rt, bg.Art.transform.parent);
            Assert.AreEqual(0, bg.Art.transform.GetSiblingIndex());
            Assert.IsNotNull(bg.ArtFitter);
            Assert.AreEqual(AspectRatioFitter.AspectMode.EnvelopeParent, bg.ArtFitter.aspectMode, "Envelope Parent 로 화면을 꽉 채운다");
            Assert.IsTrue(bg.Art.preserveAspect, "Preserve Aspect");
            Assert.IsFalse(bg.Art.raycastTarget, "배경은 터치를 가로채지 않는다");
            if (bg.Art.sprite != null)
                Assert.AreEqual(bg.Art.sprite.rect.width / bg.Art.sprite.rect.height, bg.ArtFitter.aspectRatio, 0.001f, "그림 원래 비율");

            // 덮개: 화면 전체, 반투명, 그림 위
            Assert.IsNotNull(bg.Dim);
            Assert.AreSame(rt, bg.Dim.transform.parent);
            Assert.Greater(bg.Dim.transform.GetSiblingIndex(), bg.Art.transform.GetSiblingIndex(), "덮개는 그림 위");
            Assert.IsTrue(IsFullStretch((RectTransform)bg.Dim.transform));
            Assert.Greater(bg.Dim.color.a, 0f, "반투명 덮개");
            Assert.Less(bg.Dim.color.a, 1f, "배경이 비쳐야 한다");
            Assert.IsFalse(bg.Dim.raycastTarget);
        }

        [Test]
        public void AddToCanvas_IsFirstSibling_FullScreen_AspectKept()
        {
            var set = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            var canvas = NewUi("UICanvas");
            canvas.gameObject.AddComponent<Canvas>();
            var safeRoot = NewUi("SafeAreaRoot", canvas);
            var board = NewUi("MergeBoard", safeRoot).gameObject.AddComponent<BoardView>();
            NewUi("TopHud", safeRoot).gameObject.AddComponent<TopHudView>();

            var bg = CatMergeTownBoardBackgroundSetup.AddToCanvas(canvas, board, set);
            AssertBackgroundLayout(bg, canvas, safeRoot);
            Assert.AreSame(set.GetBackground("V01"), bg.Art.sprite, "에디터에서도 보드 시작 마을(V01) 배경이 보인다");

            // 다시 실행해도 1개만, 순서 유지
            NewUi("Later", canvas).SetAsFirstSibling();
            var again = CatMergeTownBoardBackgroundSetup.AddToCanvas(canvas, board, set);
            Assert.AreSame(bg, again);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<BoardBackgroundView>(true).Length);
            AssertBackgroundLayout(again, canvas, safeRoot);
        }

        [Test]
        public void MainScene_BackgroundBehindBoardAndHud()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 먼저 실행할 것.");
            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
            try
            {
                // 씬 조립 코드(저장하지 않음)로 배경을 넣거나 다시 맞춘다
                var bg = CatMergeTownBoardBackgroundSetup.AddToScene(scene);
                Assert.IsNotNull(bg);
                var fitter = CatMergeTownSceneBuilder.FindSafeAreaRoot(scene);
                Assert.IsNotNull(fitter, "SafeAreaRoot 없음");
                Assert.IsNull(bg.GetComponent<SafeAreaFitter>(), "전체 화면 배경에는 SafeAreaFitter 를 붙이지 않는다 (노치 아래까지 덮음)");
                var canvas = fitter.transform.parent;
                Assert.IsNotNull(canvas.GetComponent<Canvas>());
                Assert.IsTrue(canvas.GetComponent<Canvas>().isRootCanvas, "루트 캔버스 = 화면 전체");
                AssertBackgroundLayout(bg, canvas, fitter.transform);

                var board = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<BoardView>(true)).First(b => b != null);
                Assert.AreSame(board, bg.Board);
                Assert.IsTrue(board.transform.IsChildOf(fitter.transform), "보드는 SafeAreaRoot 안 (배경보다 뒤 순서)");
                var hud = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<TopHudView>(true)).FirstOrDefault(h => h != null);
                if (hud != null) Assert.IsTrue(hud.transform.IsChildOf(fitter.transform), "HUD 는 SafeAreaRoot 안 (배경보다 뒤 순서)");
            }
            finally
            {
                if (scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }

        // ───────── 보드 7×7: 저장 복원 ─────────

        [Test]
        public void BoardDefault_Is7x7()
        {
            Assert.AreEqual(new Vector2Int(7, 7), _config.BoardSize);
            var asset = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            Assert.IsNotNull(asset);
            Assert.AreEqual(new Vector2Int(7, 7), asset.BoardSize, "GameConfig.asset 보드 7×7");
            Assert.IsEmpty(DataValidator.Validate(LoadDb()).Where(i => i.Table == "GameConfig"), "7×7 이 범위 안");
        }

        [Test]
        public void SaveRestore_7x7_KeepsEveryCell()
        {
            var db = LoadDb();
            var board = BoardSetup.CreateStartBoard(db);
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), new Vector2Int(6, 6));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);

            var issues = new List<DataIssue>();
            var restored = save.RestoreBoard(db, "V01", issues);
            CollectionAssert.IsEmpty(issues);
            Assert.AreEqual(7, restored.Height);
            Assert.AreEqual(board.Pieces().Count(), restored.Pieces().Count());
            foreach (var p in board.Pieces())
                Assert.AreEqual(p.Value.IsGenerator ? p.Value.GenId : p.Value.Item.ToString(),
                    restored.Get(p.Key)?.IsGenerator == true ? restored.Get(p.Key).GenId : restored.Get(p.Key)?.Item.ToString(),
                    $"칸 {p.Key}");
        }

        [Test]
        public void SaveRestore_Old7x9Save_PiecesBelowRow6_AreKept()
        {
            // 예전 7×9 보드로 저장된 기기: 아래 두 줄(y=7·8)의 조각을 버리지 않고 가장 가까운 빈칸으로 옮긴다.
            var db = LoadDb();
            _config.boardHeight = 9;
            var old = new BoardModel(db.BoardSize);
            old.TryPlace(BoardPiece.CreateGenerator("wheat_basket"), new Vector2Int(3, 4));
            old.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), new Vector2Int(0, 8));
            old.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 3)), new Vector2Int(6, 7));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", old);

            _config.boardHeight = 7;
            var issues = new List<DataIssue>();
            var restored = save.RestoreBoard(db, "V01", issues);
            CollectionAssert.IsEmpty(issues, string.Join("\n", issues));
            Assert.AreEqual(new Vector2Int(7, 7), new Vector2Int(restored.Width, restored.Height));
            Assert.AreEqual(3, restored.Pieces().Count(), "조각을 잃지 않는다");
            Assert.AreEqual("wheat_basket", restored.Get(new Vector2Int(3, 4))?.GenId, "보드 안 칸은 그대로");
            Assert.AreEqual(new ItemRef("A", 1), restored.Get(new Vector2Int(0, 6))?.Item, "(0,8) → 가장 가까운 빈칸 (0,6)");
            Assert.AreEqual(new ItemRef("A", 3), restored.Get(new Vector2Int(6, 6))?.Item, "(6,7) → 가장 가까운 빈칸 (6,6)");
        }
    }
}
