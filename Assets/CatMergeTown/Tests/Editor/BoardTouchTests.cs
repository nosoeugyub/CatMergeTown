using System.Collections.Generic;
using System.IO;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Inventory;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 보드 입력:
    /// - 버그: 조각을 선택한 뒤 다른 조각을 끌어 놓으면 앞 조각의 선택 효과가 남았다 → 끄는 조각으로 선택이 옮겨 간다.
    /// - 두 손가락 동시 터치: 한 번에 한 조각만 끌고, 끄는 중에는 다른 조각 탭을 무시한다.
    /// </summary>
    public class BoardTouchTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            BoardPieceView.ResetTouchGuard();
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _cleanup.Add(_config);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            BoardPieceView.ResetTouchGuard();
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private (BoardModel model, BoardView view, VillageInventoryPanel panel) Setup()
        {
            var model = new BoardModel(_config.BoardSize) { MergeRules = new MergeRules(_db) };
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var boardGo = new GameObject("Board", typeof(RectTransform));
            boardGo.transform.SetParent(canvasGo.transform, false);
            ((RectTransform)boardGo.transform).sizeDelta = new Vector2(700, 700);
            var view = boardGo.AddComponent<BoardView>();
            var source = ScriptableObject.CreateInstance<GameDataSource>();
            source.config = _config;
            _cleanup.Add(source);
            view.DataSource = source;
            view.Bind(_db, model);

            var panelGo = new GameObject("Inventory", typeof(RectTransform));
            panelGo.SetActive(false);
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panel = panelGo.AddComponent<VillageInventoryPanel>();
            panel.Board = view;
            panelGo.SetActive(true);
            panel.ConnectToBoard();
            panel.BuildUi();
            panel.BindBoard(model);
            return (model, view, panel);
        }

        private static BoardPiece Place(BoardModel model, Vector2Int cell, ItemRef item)
        {
            var p = BoardPiece.CreateItem(item);
            Assert.IsTrue(model.TryPlace(p, cell));
            return p;
        }

        private static PointerEventData Pointer(int id = 0) => new PointerEventData(null) { pointerId = id, position = new Vector2(-9999, -9999) };

        private static bool Outlined(BoardView view, BoardPiece piece)
        {
            var o = view.PieceViews[piece.Id].GetComponent<Outline>();
            return o != null && o.enabled;
        }

        [Test]
        public void SelectThenDragOther_MovesSelection_NoLeftoverHighlight()
        {
            var (model, view, panel) = Setup();
            var a = Place(model, V(0, 0), new ItemRef("A", 1));
            var b = Place(model, V(3, 3), new ItemRef("B", 2));
            view.Refresh();

            panel.Actions.Select(a);
            Assert.AreSame(a, view.Highlighted);
            Assert.IsTrue(Outlined(view, a));

            var bView = view.PieceViews[b.Id];
            bView.OnBeginDrag(Pointer());
            bView.OnEndDrag(Pointer()); // 보드 밖에 놓음 → 제자리
            Assert.AreSame(b, panel.Actions.Selected, "끈 조각으로 선택이 옮겨 간다");
            Assert.AreSame(b, view.Highlighted);
            Assert.IsFalse(Outlined(view, a), "앞 조각의 선택 효과가 남지 않는다");
        }

        [Test]
        public void DragWithoutSelection_DoesNotSelect()
        {
            var (model, view, panel) = Setup();
            var b = Place(model, V(3, 3), new ItemRef("B", 2));
            view.Refresh();
            var bView = view.PieceViews[b.Id];
            bView.OnBeginDrag(Pointer());
            bView.OnEndDrag(Pointer());
            Assert.IsNull(panel.Actions.Selected);
            Assert.IsNull(view.Highlighted);
        }

        [Test]
        public void SelectedPieceMerged_SelectsResult()
        {
            var (model, view, panel) = Setup();
            var a = Place(model, V(0, 0), new ItemRef("A", 1));
            Place(model, V(1, 0), new ItemRef("A", 1));
            view.Refresh();
            panel.Actions.Select(a);
            Assert.AreEqual(BoardMoveResult.Merged, model.Drop(V(1, 0), V(0, 0)));
            Assert.AreEqual(new ItemRef("A", 2), panel.Actions.Selected.Item, "결과 조각이 선택된다");
            Assert.AreSame(model.Get(V(0, 0)), view.Highlighted);
        }

        [Test]
        public void SecondFinger_CannotDragAnotherPiece_OrTap()
        {
            var (model, view, _) = Setup();
            var a = Place(model, V(0, 0), new ItemRef("A", 1));
            var b = Place(model, V(3, 3), new ItemRef("B", 2));
            view.Refresh();
            var aView = view.PieceViews[a.Id];
            var bView = view.PieceViews[b.Id];
            int taps = 0;
            view.PieceTapped += _ => taps++;

            aView.OnBeginDrag(Pointer(0));
            Assert.IsTrue(aView.IsDragging);
            Assert.AreSame(aView, BoardPieceView.ActiveDrag);

            bView.OnBeginDrag(Pointer(1));
            Assert.IsFalse(bView.IsDragging, "두 번째 손가락은 다른 조각을 끌지 못한다");
            bView.OnPointerClick(Pointer(1));
            Assert.AreEqual(0, taps, "끄는 중에는 다른 조각 탭을 무시한다");

            aView.OnEndDrag(Pointer(1));
            Assert.IsTrue(aView.IsDragging, "다른 손가락을 떼도 끌기는 그대로");
            aView.OnEndDrag(Pointer(0));
            Assert.IsFalse(aView.IsDragging);
            Assert.IsNull(BoardPieceView.ActiveDrag);

            bView.OnPointerClick(Pointer(0));
            Assert.AreEqual(1, taps, "끌기가 끝나면 다시 탭된다");
        }
    }
}
