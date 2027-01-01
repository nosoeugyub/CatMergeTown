using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-005 완료 기준: 머지 보드(M1) 7×7 칸 (T-067: 7×9 → 7×7), 마을 데이터 시작 배치, 드래그 이동·자리 바꾸기·보드 밖 복귀, 잠긴 칸 없음.
    /// </summary>
    public class BoardTests
    {
        private const string StartHeader = "board_layout,start_items\n";

        private GameConfig _config;
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private GameDatabase Load(string startBoard = null) =>
            GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), startBoard ?? ReadTable("start_board.csv"));

        private BoardModel StartVillage1(out List<DataIssue> issues)
        {
            issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(Load(), issues);
            Assert.IsNotNull(board);
            return board;
        }

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        [Test]
        public void MergeAssist_PrefersAssemblyThenReturnsRealMerge()
        {
            var model = new BoardModel(4, 3) { MergeRules = new MergeRules(_ => 3) };
            model.TryPlace(BoardPiece.CreateItem(new ItemRef("A",1)), V(0,0));
            model.TryPlace(BoardPiece.CreateItem(new ItemRef("A",1)), V(1,0));
            model.TryPlace(BoardPiece.CreateGeneratorFragment("wheat_basket"), V(0,1));
            model.TryPlace(BoardPiece.CreateGeneratorFragment("wheat_basket"), V(1,1));
            Assert.IsTrue(model.TryFindMergePair(out var from, out var to));
            Assert.IsTrue(BoardPiece.AreMatchingFragments(model.Get(from), model.Get(to)));
            Assert.AreEqual(BoardMoveResult.Merged, model.Drop(from,to));
            Assert.IsTrue(model.TryFindMergePair(out from, out to));
            Assert.AreEqual(BoardMoveResult.Merged, model.Drop(from,to));
            Assert.IsFalse(model.TryFindMergePair(out _,out _));
        }

        [Test]
        public void MergeAssist_ExcludesBubblesMaxAndClosedZoneButOffersSealedPair()
        {
            var model = new BoardModel(4, 3) { MergeRules = new MergeRules(_ => 3) };
            model.TryPlace(BoardPiece.CreateItem(new ItemRef("A",1)), V(0,0));
            model.TryPlace(BoardPiece.CreateBubble(new ItemRef("A",1), 100), V(1,0));
            model.TryPlace(BoardPiece.CreateItem(new ItemRef("A",3)), V(2,0));
            model.TryPlace(BoardPiece.CreateItem(new ItemRef("A",3)), V(3,0));
            Assert.IsFalse(model.TryFindMergePair(out _, out _));
            model.Seal(V(0,1), new ItemRef("A",1));
            Assert.IsTrue(model.TryFindMergePair(out var from,out var to));
            Assert.AreEqual(V(0,0),from);
            Assert.AreEqual(V(0,1),to);
            Assert.AreEqual(BoardMoveResult.Merged,model.Drop(from,to));
        }

        // ───────── 완료 기준 1: 마을 1 시작 = 49칸 + 밀 바구니 1 + 밀 2 ─────────

        [Test]
        public void Village1_BoardIs7x7_49Cells()
        {
            var board = StartVillage1(out var issues);
            CollectionAssert.IsEmpty(issues, string.Join("\n", issues));
            Assert.AreEqual(7, board.Width);
            Assert.AreEqual(7, board.Height);
            Assert.AreEqual(49, board.CellCount);
            Assert.AreEqual(49, board.AllCells().Count());
        }

        [Test]
        public void Village1_StartPieces_WheatBasket1_Wheat2()
        {
            var board = StartVillage1(out _);
            var pieces = board.Pieces().Select(p => p.Value).ToList();
            Assert.AreEqual(5, pieces.Count);

            var gens = pieces.Where(p => p.IsGenerator).ToList();
            CollectionAssert.AreEquivalent(new[] { "wheat_basket", "wheat_basket", "tool_box" }, gens.Select(g => g.GenId),
                "12-05: 잠긴 공구 상자도 처음부터 자리에. 12-10: 밀 바구니는 조각 2개");

            var items = pieces.Where(p => p.IsItem).ToList();
            Assert.AreEqual(2, items.Count);
            Assert.IsTrue(items.All(i => i.Item.Equals(new ItemRef("A", 1))), "시작 아이템은 밀(A:1) 2개");
            Assert.AreEqual(4, board.EmptyCount); // 49 - 조각 5 - 잠긴 칸 40 (12-10 가십하버식 초반)
        }

        [Test]
        public void Village1_StartPositions_FollowDataPlacementRule()
        {
            // 12-10 가십하버식 초반: 밀 바구니 조각 (0,3)·(1,3), tool_box@6,3 (잠김).
            // start_items = A:1x2 → 잠긴 칸을 다 정한 뒤 첫 조각에서 가장 가까운 빈칸 = (2,3), (3,3).
            var board = StartVillage1(out _);
            Assert.IsTrue(board.Get(V(0, 3))?.IsFragment ?? false);
            Assert.IsTrue(board.Get(V(1, 3))?.IsFragment ?? false);
            Assert.AreEqual(new ItemRef("A", 1), board.Get(V(2, 3))?.Item);
            Assert.AreEqual(new ItemRef("A", 1), board.Get(V(3, 3))?.Item);
        }

        [Test]
        public void ExplicitPosition_InBoardLayout_IsUsed()
        {
            var db = Load(StartHeader + "\"wheat_basket@0,6\",A:1x2\n");
            CollectionAssert.IsEmpty(db.LoadIssues);
            var issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(db, issues);
            CollectionAssert.IsEmpty(issues);
            Assert.AreEqual("wheat_basket", board.Get(V(0, 6))?.GenId);
            Assert.IsTrue(board.Get(V(0, 5))?.IsItem ?? false);
            Assert.IsTrue(board.Get(V(1, 6))?.IsItem ?? false);
        }

        [Test]
        public void PositionOnOldBottomRow_IsOutsideTheNew7x7Board()
        {
            // 7×9 시절 맨 아래 줄(y=8)은 7×7 보드 밖이다 → 데이터 오류로 알린다.
            var db = Load(StartHeader + "\"wheat_basket@0,8\",\n");
            var issues = new List<DataIssue>();
            BoardSetup.CreateStartBoard(db, issues);
            Assert.AreEqual(1, issues.Count);
            StringAssert.Contains("밖", issues[0].Message);
        }

        [Test]
        public void PositionOutsideBoard_IsReported()
        {
            var db = Load(StartHeader + "\"wheat_basket@7,0\",\n");
            var issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(db, issues);
            Assert.AreEqual(1, issues.Count);
            StringAssert.Contains("밖", issues[0].Message);
            Assert.AreEqual(49, board.EmptyCount);
        }

        [Test]
        public void StartBoard_HasNoVillage2Generators()
        {
            // 12-06: 보드는 게임 전체 1개. 마을 2 생산기(과일 바구니·실타래)는 마을 2 건물을 고쳐야 gen_spots 자리에 생긴다.
            var db = Load();
            var board = BoardSetup.CreateStartBoard(db, new List<DataIssue>());
            var gens = board.Pieces().Select(p => p.Value).Where(p => p.IsGenerator).Select(p => p.GenId).ToList();
            CollectionAssert.DoesNotContain(gens, "fruit_basket");
            CollectionAssert.DoesNotContain(gens, "yarn");
            Assert.AreEqual(V(6, 2), db.StartBoard.CellOf("fruit_basket"));
            Assert.AreEqual(V(0, 2), db.StartBoard.CellOf("yarn"));
        }

        [Test]
        public void BoardSize_IsReadFromConfig()
        {
            _config.boardWidth = 6;
            _config.boardHeight = 8;
            var board = StartVillage1(out _);
            Assert.AreEqual(48, board.CellCount);
            Assert.AreEqual("wheat_basket", board.Get(V(0, 3))?.GenId);
        }

        // ───────── 완료 기준 2: 빈칸 → 이동, 아이템 위 → 자리 바꾸기 ─────────

        [Test]
        public void Drop_OnEmptyCell_Moves()
        {
            var board = StartVillage1(out _);
            var wheat = board.Get(V(2, 3));
            Assert.AreEqual(BoardMoveResult.Moved, board.Drop(V(2, 3), V(3, 2)));
            Assert.AreSame(wheat, board.Get(V(3, 2)));
            Assert.IsTrue(board.IsEmpty(V(2, 3)));
            Assert.AreEqual(4, board.EmptyCount); // 49 - 조각 5 - 잠긴 칸 40 (12-10 가십하버식 초반)
        }

        [Test]
        public void Drop_OnOtherPiece_Swaps()
        {
            var board = StartVillage1(out _);
            board.Drop(V(2, 3), V(3, 2));
            var a = board.Get(V(3, 2));
            var basket = board.Get(V(0, 3));
            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(3, 2), V(0, 3)));
            Assert.AreSame(a, board.Get(V(0, 3)));
            Assert.AreSame(basket, board.Get(V(3, 2)));
        }

        [Test]
        public void Drop_ItemOnItem_Swaps()
        {
            var board = new BoardModel(7, 7);
            var bread = BoardPiece.CreateItem(new ItemRef("A", 2));
            var wood = BoardPiece.CreateItem(new ItemRef("B", 1));
            board.TryPlace(bread, V(1, 1));
            board.TryPlace(wood, V(5, 5));
            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(1, 1), V(5, 5)));
            Assert.AreSame(wood, board.Get(V(1, 1)));
            Assert.AreSame(bread, board.Get(V(5, 5)));
        }

        [Test]
        public void Drop_RaisesChanged()
        {
            var board = StartVillage1(out _);
            int n = 0;
            board.Changed += () => n++;
            board.Drop(V(2, 3), V(4, 3)); // 12-10: 가운데 줄 빈칸
            Assert.AreEqual(1, n);
        }

        // ───────── 완료 기준 3: 보드 밖 → 원래 칸 ─────────

        [Test]
        public void Drop_OutsideBoard_Returns()
        {
            var board = StartVillage1(out _);
            var wheat = board.Get(V(2, 3));
            int changed = 0;
            board.Changed += () => changed++;

            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(2, 3), (Vector2Int?)null));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(2, 3), V(-1, 0)));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(2, 3), V(7, 0)));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(2, 3), V(0, 7)));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(2, 3), V(2, 3)));

            Assert.AreSame(wheat, board.Get(V(2, 3)));
            Assert.AreEqual(0, changed);
        }

        [Test]
        public void Drop_FromEmptyCell_Returns()
        {
            var board = StartVillage1(out _);
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(3, 2), V(4, 2)));
        }

        // ───────── 완료 기준 4: 잠긴 칸 없음 ─────────

        [Test]
        public void NoLockedCells_EveryEmptyCellAcceptsAPiece()
        {
            var board = StartVillage1(out _);
            var start = V(2, 3);
            var piece = board.Get(start);
            int visited = 0;
            foreach (var cell in board.AllCells().Where(board.IsEmpty).ToList())
            {
                board.TryFind(piece, out var from);
                Assert.AreEqual(BoardMoveResult.Moved, board.Drop(from, cell), $"{cell} 에 놓을 수 없다");
                visited++;
            }
            Assert.AreEqual(4, visited, "열린 빈칸 4개 모두 사용 가능해야 한다 (안개·구역·회색 칸 40칸은 잠김)");
            Assert.AreEqual(4, board.EmptyCount); // 49 - 조각 5 - 잠긴 칸 40 (12-10 가십하버식 초반)
        }

        // ───────── 보조: 가장 가까운 빈칸, 화면 좌표 변환 ─────────

        [Test]
        public void NearestEmpty_FullBoard_ReturnsFalse()
        {
            var board = new BoardModel(2, 2);
            foreach (var c in board.AllCells()) board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), c);
            Assert.IsFalse(board.TryFindNearestEmpty(V(0, 0), out _));
        }

        [Test]
        public void GridLayout_CellCenterRoundTrips_AndTopRowIsY0()
        {
            var layout = new BoardGridLayout(new Vector2(1000f, 1000f), 7, 9);
            Assert.AreEqual(1000f / 9f, layout.CellSize, 0.001f);
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 7; x++)
                    Assert.AreEqual(V(x, y), layout.CellAt(layout.CellCenter(V(x, y))));

            Assert.Greater(layout.CellCenter(V(0, 0)).y, layout.CellCenter(V(0, 8)).y, "y=0 이 위 줄");
            Assert.Less(layout.CellCenter(V(0, 0)).x, layout.CellCenter(V(6, 0)).x, "x=0 이 왼쪽");
        }

        [Test]
        public void GridLayout_OutsideGrid_IsNull()
        {
            var layout = new BoardGridLayout(new Vector2(700f, 900f), 7, 9); // 칸 100
            Assert.IsNull(layout.CellAt(new Vector2(-351f, 0f)));
            Assert.IsNull(layout.CellAt(new Vector2(351f, 0f)));
            Assert.IsNull(layout.CellAt(new Vector2(0f, 451f)));
            Assert.IsNull(layout.CellAt(new Vector2(0f, -451f)));
            Assert.AreEqual(V(3, 4), layout.CellAt(Vector2.zero));
        }

        // ───────── 뷰: 칸·조각 생성과 놓기 ─────────

        private BoardView CreateView(BoardModel model, GameDatabase db)
        {
            var go = new GameObject("BoardViewTest", typeof(RectTransform));
            _cleanup.Add(go);
            ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
            var view = go.AddComponent<BoardView>();
            view.Bind(db, model);
            return view;
        }

        [Test]
        public void View_Builds49Cells_And3Pieces()
        {
            var db = Load();
            var view = CreateView(BoardSetup.CreateStartBoard(db, new List<DataIssue>()), db);
            Assert.AreEqual(49, view.CellImages.Count);
            Assert.AreEqual(5, view.PieceViews.Count);
        }

        [Test]
        public void View_DropOnCell_Moves_DropOutside_SnapsBack()
        {
            var db = Load();
            var model = BoardSetup.CreateStartBoard(db, new List<DataIssue>());
            var view = CreateView(model, db);
            var layout = view.Layout;
            var wheat = model.Get(V(2, 3));
            var wheatRt = (RectTransform)view.PieceViews[wheat.Id].transform;

            // 보드 밖 → 원래 칸 위치로
            wheatRt.anchoredPosition = new Vector2(5000f, 5000f);
            Assert.AreEqual(BoardMoveResult.Returned, view.DropPiece(wheat, new Vector2(5000f, 5000f)));
            Assert.AreEqual(layout.CellCenter(V(2, 3)), wheatRt.anchoredPosition);
            Assert.AreEqual(BoardMoveResult.Returned, view.DropPiece(wheat, null));

            // 빈칸 (0,0) → 이동, 표시도 그 칸으로
            Assert.AreEqual(BoardMoveResult.Moved, view.DropPiece(wheat, layout.CellCenter(V(3, 2))));
            Assert.AreSame(wheat, model.Get(V(3, 2)));
            Assert.AreEqual(layout.CellCenter(V(3, 2)), wheatRt.anchoredPosition);

            // 생산기 위 → 자리 바꾸기
            var basket = model.Get(V(0, 3));
            Assert.AreEqual(BoardMoveResult.Swapped, view.DropPiece(wheat, layout.CellCenter(V(0, 3))));
            Assert.AreEqual(layout.CellCenter(V(3, 2)), ((RectTransform)view.PieceViews[basket.Id].transform).anchoredPosition);
            Assert.AreEqual(layout.CellCenter(V(0, 3)), wheatRt.anchoredPosition);
        }

        [Test]
        public void View_RemovedPiece_GoesToPool_AndIsReusedClean()
        {
            var db = Load();
            var model = BoardSetup.CreateStartBoard(db, new List<DataIssue>());
            var view = CreateView(model, db);
            var wheat = model.Get(V(2, 3));
            var oldView = view.PieceViews[wheat.Id];
            new GameObject("Badge", typeof(RectTransform)).transform.SetParent(oldView.transform, false); // 다른 화면이 붙인 표시
            oldView.transform.localScale = Vector3.one * 1.4f;

            // 지우면 뷰는 꺼져서 풀로 (붙어 있던 표시는 지워짐)
            model.Remove(V(2, 3));
            Assert.AreEqual(4, view.PieceViews.Count);
            Assert.AreEqual(1, view.PooledPieceCount);
            Assert.IsFalse(oldView.gameObject.activeSelf);
            Assert.IsNull(oldView.Piece);
            Assert.AreEqual(0, oldView.transform.childCount);

            // 새 조각은 같은 뷰를 다시 쓴다
            var fresh = BoardPiece.CreateItem(wheat.Item);
            Assert.IsTrue(model.TryPlace(fresh, V(3, 2)));
            Assert.AreEqual(0, view.PooledPieceCount);
            Assert.AreSame(oldView, view.PieceViews[fresh.Id]);
            Assert.IsTrue(oldView.gameObject.activeSelf);
            Assert.AreSame(fresh, oldView.Piece);
            Assert.AreEqual(Vector3.one, oldView.transform.localScale);
            Assert.AreEqual(view.Layout.CellCenter(V(3, 2)), ((RectTransform)oldView.transform).anchoredPosition);
        }

        [Test]
        public void View_Rebind_ReusesPooledViews()
        {
            var db = Load();
            var view = CreateView(BoardSetup.CreateStartBoard(db, new List<DataIssue>()), db);
            Assert.AreEqual(5, view.PieceViews.Count);

            view.Bind(db, BoardSetup.CreateStartBoard(db, new List<DataIssue>()));
            Assert.AreEqual(5, view.PieceViews.Count);
            Assert.AreEqual(0, view.PooledPieceCount, "새 보드 조각 5개가 풀의 뷰 5개를 그대로 다시 쓴다");
            foreach (var pv in view.PieceViews.Values) Assert.IsTrue(pv.gameObject.activeSelf);
        }
    }
}
