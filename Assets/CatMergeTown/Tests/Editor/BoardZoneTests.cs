using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Save;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 보드 구역 잠금 (QA/레벨시트_보드구역잠금.md): 구석 위쪽 6칸 = 구역 Z1·Z2.
    /// 옆 머지·봉인 칸 열기로는 안 열리고, homes.csv zone 건물(V01 부두·V02 헛간)을 고치면 구역째 열린다.
    /// </summary>
    public class BoardZoneTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private static readonly Vector2Int[] Z1 = { V(0, 0), V(1, 0), V(0, 1) };
        private static readonly Vector2Int[] Z2 = { V(5, 0), V(6, 0), V(6, 1) };

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = LoadDb(ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private GameDatabase LoadDb(string startBoard, string homes = null)
        {
            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), startBoard);
            db.Homes = HomeTable.FromCsv(db, homes ?? ReadTable("homes.csv"));
            return db;
        }

        private static HashSet<string> Set(params string[] ids) => new HashSet<string>(ids);

        // ───────── 데이터 ─────────

        [Test]
        public void Data_ZonesAndOpeners_FromTables()
        {
            Assert.AreEqual(2, _db.StartBoard.Zones.Count);
            CollectionAssert.AreEquivalent(Z1, _db.StartBoard.GetZone("Z1").Cells);
            CollectionAssert.AreEquivalent(Z2, _db.StartBoard.GetZone("Z2").Cells);
            Assert.AreEqual("pier", BoardZones.Opener(_db, "Z1").TaskId, "V01 부두");
            Assert.AreEqual("V01", BoardZones.Opener(_db, "Z1").VillageId);
            Assert.AreEqual("barn", BoardZones.Opener(_db, "Z2").TaskId, "V02 헛간");
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join(";", _db.Homes.Issues));
            var startIssues = DataValidator.Validate(_db).Where(i => i.Table == GameDatabase.StartBoardTable).ToList();
            CollectionAssert.IsEmpty(startIssues, string.Join("\n", startIssues));
        }

        [Test]
        public void Validator_ZoneOverlappingSeal_OrWithoutOpener_IsError()
        {
            string csv = ReadTable("start_board.csv").Replace("Z1=0,0;1,0;0,1|Z2=5,0;6,0;6,1", "Z1=0,0;1,1|Z9=3,0");
            var db = LoadDb(csv);
            var issues = DataValidator.Validate(db).Where(i => i.Table == GameDatabase.StartBoardTable).Select(i => i.ToString()).ToList();
            Assert.IsTrue(issues.Any(s => s.Contains("(1,1)") && s.Contains("lock_keys")), string.Join("\n", issues));
            Assert.IsTrue(issues.Any(s => s.Contains("Z9") && s.Contains("0개")), string.Join("\n", issues));
        }

        [Test]
        public void HomeTable_UnknownZone_IsError()
        {
            var homes = HomeTable.FromCsv(_db, ReadTable("homes.csv").Replace(",Z2,", ",Z7,"));
            Assert.IsTrue(homes.Issues.Any(i => i.ToString().Contains("Z7")), string.Join(";", homes.Issues));
        }

        // ───────── 시작 보드 ─────────

        [Test]
        public void StartBoard_TopCornersAreZones_OpenCellsUnchanged()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            foreach (var c in Z1) Assert.AreEqual("Z1", board.ZoneOf(c), $"{c}");
            foreach (var c in Z2) Assert.AreEqual("Z2", board.ZoneOf(c), $"{c}");
            Assert.IsNull(board.ZoneOf(V(0, 6)), "아래 구석은 아직 안개 칸 (마을 4·6 구역 후보)");
            Assert.AreEqual(40, board.LockedCount, "구역 6 + 안개 28 + 회색 아이템 6 (12-10 가십하버식 초반) → 열린 칸 9");
        }

        // ───────── 모델 ─────────

        [Test]
        public void ZoneCell_NotOpenedByNeighborMerge_OrSealedOpening()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            board.MergeRules = new MergeRules(_db);
            // (1,1) 봉인 칸(밀 1단계)을 열면 대각선까지 안개를 여는데, 구역 칸 (0,0)(1,0)(0,1) 은 그대로
            Assert.IsTrue(board.TryFindNearestEmpty(V(1, 1), out var free)); // 12-10: 시작 보드가 거의 꽉 차 빈칸을 찾아 쓴다
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), free));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(free, V(1, 1)));
            foreach (var c in Z1) Assert.IsTrue(board.IsLocked(c), $"{c} 구역 칸은 봉인 칸을 열어도 그대로");

            // 구역 칸 바로 옆 (1,1) 에서 머지해도 안 열린다
            Assert.IsTrue(board.TryFindNearestEmpty(V(1, 1), out var free2));
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), free2));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(free2, V(1, 1)));
            foreach (var c in Z1) Assert.IsTrue(board.IsLocked(c), $"{c} 구역 칸은 옆 머지로 안 열림");

            Assert.IsFalse(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 0)), "놓을 수 없다");
            Assert.IsFalse(board.LockThick(V(0, 0)), "짙은 안개로 바꿀 수 없다");
        }

        [Test]
        public void UnlockZone_OpensWholeZoneOnce()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var unlocked = new List<Vector2Int>();
            string zoneEvent = null;
            board.CellUnlocked += unlocked.Add;
            board.ZoneUnlocked += (id, cells) => zoneEvent = id;

            var opened = board.UnlockZone("Z1");
            CollectionAssert.AreEquivalent(Z1, opened);
            CollectionAssert.AreEquivalent(Z1, unlocked);
            Assert.AreEqual("Z1", zoneEvent);
            Assert.IsFalse(board.IsZoneLocked("Z1"));
            Assert.IsTrue(board.IsZoneLocked("Z2"));
            foreach (var c in Z1) Assert.IsTrue(board.Get(c)?.IsItem ?? false, "12-11 5-5: 구역 칸 속 아이템이 나온다");
            Assert.AreEqual(37, board.LockedCount);
            CollectionAssert.IsEmpty(board.UnlockZone("Z1"), "두 번째는 아무것도 안 함");
        }

        [Test]
        public void SyncWithHomes_OpensOnlyRepairedBuildingsZones()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var done = new Dictionary<string, HashSet<string>> { ["V01"] = Set("roof", "crates", "carp", "boat") };
            CollectionAssert.IsEmpty(BoardZones.SyncWithHomes(_db, board, v => done.TryGetValue(v, out var d) ? d : null), "부두 전");

            done["V01"].Add("pier");
            CollectionAssert.AreEqual(new[] { "Z1" }, BoardZones.SyncWithHomes(_db, board, v => done.TryGetValue(v, out var d) ? d : null));
            Assert.IsTrue(board.IsZoneLocked("Z2"), "헛간(V02)은 아직");

            done["V02"] = Set("barn");
            CollectionAssert.AreEqual(new[] { "Z2" }, BoardZones.SyncWithHomes(_db, board, v => done.TryGetValue(v, out var d) ? d : null));
            Assert.AreEqual(34, board.LockedCount, "안개 28 + 회색 아이템 6");
        }

        // ───────── 저장 ─────────

        [Test]
        public void Zones_SavedAndRestored()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            board.UnlockZone("Z1");
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            CollectionAssert.AreEquivalent(board.ZoneCells().ToList(), restored.ZoneCells().ToList());
            foreach (var c in Z1) Assert.IsFalse(restored.IsLocked(c), "연 구역은 열린 채");
            foreach (var c in Z2) Assert.AreEqual("Z2", restored.ZoneOf(c));
            Assert.AreEqual(board.LockedCount, restored.LockedCount);
        }

        [Test]
        public void LegacySave_LockedCornerFogBecomesZone_OpenedCellsStayOpen()
        {
            // 구역이 생기기 전 저장본: 위쪽 구석이 안개 칸이었고, (6,0) 은 플레이어가 이미 열었다
            var legacyCsv = ReadTable("start_board.csv")
                .Replace("\"0,6;1,6;", "\"0,0;1,0;0,1;5,0;6,0;6,1;0,6;1,6;")
                .Replace("\"Z1=0,0;1,0;0,1|Z2=5,0;6,0;6,1\"", "\"\"");
            var legacyBoard = BoardSetup.CreateStartBoard(LoadDb(legacyCsv));
            Assert.IsTrue(legacyBoard.Unlock(V(6, 0)));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", legacyBoard);
            var v = save.GetVillage("V01");
            v.hasZones = false;
            v.zoneCells = new List<string>();

            var restored = save.RestoreBoard(_db, "V01");
            foreach (var c in Z1) Assert.AreEqual("Z1", restored.ZoneOf(c), $"{c} 잠긴 안개 → 구역");
            Assert.AreEqual("Z2", restored.ZoneOf(V(5, 0)));
            Assert.AreEqual("Z2", restored.ZoneOf(V(6, 1)));
            Assert.IsFalse(restored.IsLocked(V(6, 0)), "이미 연 칸은 다시 막지 않는다");
            Assert.IsNull(restored.ZoneOf(V(0, 6)), "아래 구석은 안개 칸 그대로");
            Assert.IsTrue(restored.IsLocked(V(0, 6)));
        }

        // ───────── 보드 표시 ─────────

        [Test]
        public void View_ZoneCell_ShowsUnderConstructionWithBuilding_ClearedAfterUnlock()
        {
            var model = BoardSetup.CreateStartBoard(_db);
            var go = new GameObject("BoardZoneViewTest", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.CoverLookup = _ => null;
            view.Bind(_db, model);

            var cell = view.CellImages[0].transform; // (0,0) = Z1
            var mark = cell.Find(BoardView.ZoneObjectName);
            Assert.IsNotNull(mark, "구역 칸 안내");
            // 12-11: "공사 중 + 건물 이름" 글자 대신 망치 배지 (건물 이름은 칸을 누르면 안내)
            Assert.IsNull(mark.GetComponent<TMP_Text>(), "글자 없음");
            Assert.AreEqual(BoardBadgeIcons.Hammer(), mark.GetComponent<UnityEngine.UI.Image>().sprite, "망치 배지");
            Assert.IsNull(cell.Find("Lock"), "자물쇠 대신 구역 안내만");

            model.UnlockZone("Z1");
            Assert.IsNull(cell.Find(BoardView.ZoneObjectName), "열리면 안내가 사라진다");
            Assert.AreEqual(view.CellColor(V(0, 0)), view.CellImages[0].color, "바둑판 칸 색으로");
        }

        [TestCase("", "먼저 섬 홈에서 빵집부터!")]
        [TestCase("roof", "먼저 섬 홈에서 빵 상자부터!")]
        [TestCase("roof,crates", "먼저 섬 홈에서 목공소부터!")]
        [TestCase("roof,crates,carp", "먼저 섬 홈에서 돛단배부터!")]
        [TestCase("roof,crates,carp,boat", "이제 섬 홈에서 고칠 차례예요!")]
        public void GuideText_Pier_PointsToNextRepair(string doneIds, string secondLine)
        {
            var done = Set(doneIds.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries));
            Assert.AreEqual("부두를 고치면 열려요\n" + secondLine, BoardZones.GuideText(_db, "Z1", "V01", _ => done));
        }

        [Test]
        public void GuideText_LaterVillage_NamesVillage_ThenPointsToRepair()
        {
            string village2 = _db.GetVillage("V02").Name;
            Assert.AreEqual($"헛간을 고치면 열려요\n{village2}에 있어요", BoardZones.GuideText(_db, "Z2", "V01", _ => Set()));
            Assert.AreEqual("헛간을 고치면 열려요\n먼저 섬 홈에서 사과 할멈 집부터!", BoardZones.GuideText(_db, "Z2", "V02", _ => Set()));
            Assert.AreEqual("공사 중", BoardZones.GuideText(_db, "Z9", "V01", _ => Set()), "여는 건물을 모르면 예전 안내");
        }

        [Test]
        public void View_TapZoneCell_ShowsOpenerHintToast()
        {
            var model = BoardSetup.CreateStartBoard(_db);
            var go = new GameObject("BoardZoneTapTest", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.CoverLookup = _ => null;
            var ctrl = go.AddComponent<CatMergeTown.Generators.BoardGeneratorController>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var ctrlType = typeof(CatMergeTown.Generators.BoardGeneratorController);
            ctrlType.GetMethod("Awake", flags).Invoke(ctrl, null); // EditMode: 직접 부른다
            ctrlType.GetMethod("OnEnable", flags).Invoke(ctrl, null);
            view.Bind(_db, model);

            // 구역 칸만 탭을 받는다
            var zoneImg = view.CellImages[0];
            Assert.IsTrue(zoneImg.raycastTarget, "구역 칸은 탭을 받는다");
            var tap = zoneImg.GetComponent<BoardZoneCellTap>();
            Assert.IsNotNull(tap);
            Assert.AreEqual(V(0, 0), tap.Cell);
            Assert.IsFalse(view.CellImages[3 * model.Width + 3].raycastTarget, "보통 칸은 그대로 (레이캐스트 없음)");

            string tappedZone = null;
            view.ZoneCellTapped += (z, c) => tappedZone = z;
            Assert.IsTrue(view.TapZoneCell(V(0, 0)));
            Assert.AreEqual("Z1", tappedZone);
            Assert.IsTrue(ctrl.IsToastVisible, "안내 말풍선");
            var text = ((TMP_Text)ctrlType.GetField("_toastText", flags).GetValue(ctrl)).text;
            Assert.AreEqual(BoardZones.GuideText(_db, "Z1", view.VillageId, HomeProgress.DoneForBoard), text);
            StringAssert.Contains("부두", text);
            StringAssert.Contains("빵집", text, "아무것도 안 고쳤으면 첫 건물부터 안내");
            var toast = (RectTransform)ctrlType.GetField("_toast", flags).GetValue(ctrl);
            Assert.AreEqual(CatMergeTown.Generators.BoardGeneratorController.WideToastWidth, toast.sizeDelta.x, "두 줄 안내는 넓은 말풍선");
            ctrl.ShowNotice("한 줄 안내");
            Assert.AreEqual(CatMergeTown.Generators.BoardGeneratorController.ToastWidth, toast.sizeDelta.x, "한 줄 안내는 원래 크기로 돌아온다");
            StringAssert.Contains("고치면 열려요", text);

            Assert.IsFalse(view.TapZoneCell(V(3, 3)), "구역이 아닌 칸");
            model.UnlockZone("Z1");
            Assert.IsFalse(zoneImg.raycastTarget, "열리면 탭을 안 받는다");
            Assert.IsFalse(tap.enabled);
            Assert.IsFalse(view.TapZoneCell(V(0, 0)));
        }

        [Test]
        public void View_DeferredZone_StaysCoveredUntilReveal_ThenFiresUnlockFx()
        {
            var model = BoardSetup.CreateStartBoard(_db);
            var go = new GameObject("BoardZoneRevealTest", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.CoverLookup = _ => null;
            view.Bind(_db, model);
            var fx = new List<Vector2Int>();
            view.CellUnlocked += fx.Add;

            // 섬 홈에서 부두 수리 (보드는 안 보임): 모델은 열리고, 칸은 '공사 중' 그대로, 효과는 아직
            var opened = view.UnlockZoneDeferred("Z1");
            Assert.AreEqual(3, opened.Count);
            Assert.IsFalse(model.IsLocked(V(0, 0)), "모델은 바로 열린다 (저장·주문 계산용)");
            Assert.IsTrue(view.HasPendingZoneReveal);
            Assert.IsNotNull(view.CellImages[0].transform.Find(BoardView.ZoneObjectName), "보드로 돌아올 때까지 덮인 모습");
            var revealed = model.Get(V(0, 0));
            Assert.IsNotNull(revealed, "12-11 5-5: 구역 속 아이템은 모델에 바로 나온다");
            Assert.IsFalse(view.PieceViews[revealed.Id].gameObject.activeSelf, "덮여 있는 동안은 아이템도 안 보인다");
            CollectionAssert.IsEmpty(fx, "안 보일 때는 열림 효과를 내지 않는다");

            // 보드로 돌아옴: 걷히며 칸마다 열림 효과 한 번씩
            Assert.IsTrue(view.PlayPendingZoneReveal());
            Assert.IsFalse(view.HasPendingZoneReveal);
            Assert.IsNull(view.CellImages[0].transform.Find(BoardView.ZoneObjectName), "걷혔다");
            Assert.IsTrue(view.PieceViews[revealed.Id].gameObject.activeSelf, "걷히면 아이템이 나타난다");
            Assert.AreEqual(view.CellColor(V(0, 0)), view.CellImages[0].color);
            CollectionAssert.AreEquivalent(opened, fx, "열린 칸마다 효과");
            Assert.IsFalse(view.PlayPendingZoneReveal(), "두 번째는 아무것도 안 함");
            Assert.AreEqual(3, fx.Count);

            // 이미 열린 구역은 기다릴 것이 없다
            CollectionAssert.IsEmpty(view.UnlockZoneDeferred("Z1"));
            Assert.IsFalse(view.HasPendingZoneReveal);
        }
    }
}
