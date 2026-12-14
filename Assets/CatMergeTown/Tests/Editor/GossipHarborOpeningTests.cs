using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Orders;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 가십하버식 초반 (1~3단계): 꽉 찬 시작 보드, 밀 바구니 조각 2개 조립, 첫 마을 손님 칸 1→2→3.
    /// </summary>
    public class GossipHarborOpeningTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        // ───── 1단계: 꽉 찬 시작 보드 ─────

        [Test]
        public void StartBoard_IsAlmostFull_LikeGossipHarbor()
        {
            var issues = new List<DataIssue>();
            var board = BoardSetup.CreateStartBoard(_db, issues);
            CollectionAssert.IsEmpty(issues, string.Join(";", issues));
            Assert.LessOrEqual(board.EmptyCount, 4, "빈칸은 가운데 몇 칸만");
            Assert.Greater(board.EmptyCount, 0, "생산기 첫 탭이 들어갈 자리는 있다");
            int fog = board.LockedCount - _db.StartBoard.LockKeys.Count - _db.StartBoard.Zones.Sum(z => z.Cells.Count);
            Assert.GreaterOrEqual(fog, 20, "가십하버처럼 대부분 덮여 있다");
            Assert.AreEqual(fog, board.HiddenCount - _db.StartBoard.ZoneItems.Count(z => _db.HasItem(z.Item)), "12-10 가십하버식: 빈 안개 없음 — 안개 칸마다 무언가 들어 있다");
        }

        // ───── 2단계: 생산기 조각 조립 ─────

        [Test]
        public void StartBoard_HasWheatBasketPieces_NotTheGenerator()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var gens = board.Pieces().Where(p => p.Value.IsGenerator && p.Value.GenId == "wheat_basket").ToList();
            Assert.AreEqual(2, gens.Count);
            Assert.IsTrue(gens.All(p => p.Value.IsFragment), "밀 바구니는 조각 2개로 시작");
            Assert.AreEqual(2, board.Pieces().Count(p => p.Value.IsItem && p.Value.Item.Equals(new ItemRef("A", 1))), "시작 밀 2개");
        }

        [Test]
        public void MergingTwoPieces_MakesGenerator_AndOpensFog()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var cells = board.Pieces().Where(p => p.Value.IsFragment).Select(p => p.Key).ToList();
            MergeEvent? seen = null;
            board.Merged += e => seen = e;
            int FogCount() => board.LockedCount - board.SealedCells().Count(); // 12-10 묶인 재료(봉인)는 빼고 안개만
            int lockedBefore = FogCount();

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(cells[1], cells[0]));

            var gen = board.Get(cells[0]);
            Assert.IsTrue(gen.IsGenerator && !gen.IsFragment && gen.GenId == "wheat_basket");
            Assert.IsNull(board.Get(cells[1]), "끌어 온 조각 자리는 빈다");
            Assert.IsTrue(seen.HasValue && seen.Value.IsAssembly);
            Assert.Less(FogCount(), lockedBefore, "조립도 머지처럼 옆 안개 칸을 연다");
        }

        [Test]
        public void PieceView_LooksLikeFragment_ThenAssemblyCounts()
        {
            // 12-10 4-6c: 조각 그림 전에는 생산기 그림을 기울이고 비치게. 합치면 똑바른 생산기 + 조립 연출 1번
            var board = BoardSetup.CreateStartBoard(_db);
            var go = new GameObject("BoardViewTest", typeof(RectTransform));
            try
            {
                ((RectTransform)go.transform).sizeDelta = new Vector2(700f, 900f);
                var view = go.AddComponent<CatMergeTown.Board.BoardView>();
                view.Bind(_db, board);
                var cells = board.Pieces().Where(p => p.Value.IsFragment).Select(p => p.Key).ToList();
                foreach (var c in cells)
                {
                    var pv = view.PieceViews[board.Get(c).Id];
                    Assert.AreEqual(CatMergeTown.Board.BoardView.FragmentTilt, Mathf.DeltaAngle(0f, pv.transform.localEulerAngles.z), 0.01f, "조각은 기울어져 있다");
                    Assert.AreEqual(CatMergeTown.Board.BoardView.FragmentAlpha, pv.GetComponent<UnityEngine.UI.Graphic>().color.a, 0.01f, "조각은 조금 비친다");
                }
                Assert.AreEqual(0, view.AssemblyCount);
                // 12-10 4-6d: 아이템이 든 안개 칸만 실루엣 힌트 (빈 안개 칸은 없음)
                int Hints() => view.CellImages.Count(img => img != null && img.transform.Find(CatMergeTown.Board.BoardView.FogHintObjectName) != null);
                Assert.AreEqual(board.HiddenCount, Hints(), "속에 아이템이 있는 안개 칸 수만큼 힌트");

                Assert.AreEqual(BoardMoveResult.Merged, board.Drop(cells[1], cells[0]));
                view.Refresh();
                Assert.AreEqual(1, view.AssemblyCount, "조각 2개 → 생산기 조립 1번");
                Assert.AreEqual(board.HiddenCount, Hints(), "열린 칸의 힌트는 사라진다");
                var gen = view.PieceViews[board.Get(cells[0]).Id];
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, gen.transform.localEulerAngles.z), 0.01f, "완성 생산기는 똑바로");
                Assert.AreEqual(1f, gen.GetComponent<UnityEngine.UI.Graphic>().color.a, 0.01f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Piece_DoesNotMergeWithItem_OrDifferentGenerator()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            board.TryPlace(BoardPiece.CreateGeneratorFragment("wheat_basket"), V(0, 0));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 0));
            board.TryPlace(BoardPiece.CreateGeneratorFragment("tool_box"), V(2, 0));
            Assert.AreNotEqual(BoardMoveResult.Merged, board.Drop(V(0, 0), V(1, 0)));
            Assert.AreNotEqual(BoardMoveResult.Merged, board.Drop(V(1, 0), V(2, 0)));
            Assert.AreEqual(2, board.Pieces().Count(p => p.Value.IsFragment));
        }

        [Test]
        public void Pieces_SurviveSaveAndRestore()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            Assert.AreEqual(2, restored.Pieces().Count(p => p.Value.IsFragment && p.Value.GenId == "wheat_basket"));
        }

        // ───── 3단계: 손님 칸 1→2→3 ─────

        [Test]
        public void FirstVillage_OrderSlotsGrow_OneTwoThree()
        {
            var p = new OrderProgress(_config, "V01", _db.GetOrders("V01"));
            p.StartVillage();
            Assert.AreEqual(1, p.OpenOrdersMax, "튜토리얼 동안 손님 1명");
            Assert.AreEqual(1, p.OpenOrderNos.Count);

            p.Complete(p.OpenOrderNos[0]);
            Assert.AreEqual(2, p.OpenOrdersMax, "첫 납품 뒤 2명");
            Assert.LessOrEqual(p.OpenOrderNos.Count, 2);

            while (p.DeliveredCount < _config.orderSlot3AfterDeliveries && p.OpenOrderNos.Count > 0) p.Complete(p.OpenOrderNos[0]);
            Assert.AreEqual(3, p.OpenOrdersMax, "몇 번 납품하면 3명");

            // 12-14 손님 줄: 그 뒤 orderSlotMoreEvery 번마다 1명씩, 최대 open_orders_max(10)
            int guard = 0;
            while (p.OpenOrdersMax < _config.openOrdersMax && p.OpenOrderNos.Count > 0 && guard++ < 200) p.Complete(p.OpenOrderNos[0]);
            Assert.AreEqual(_config.openOrdersMax, p.OpenOrdersMax, "계속 납품하면 손님 줄이 최대까지 는다");
            Assert.AreEqual(10, _config.openOrdersMax, "12-14 성엽님: 최대 손님 10명");
        }

        [Test]
        public void OtherVillages_StartWithThreeSlots_ThenGrow()
        {
            var p = new OrderProgress(_config, "V02", _db.GetOrders("V02"));
            Assert.AreEqual(_config.orderSlotsAtStart, p.OpenOrdersMax, "12-14: 다른 마을은 3명부터");
            p.StartVillage();
            for (int i = 0; i < _config.orderSlotMoreEvery && p.OpenOrderNos.Count > 0; i++) p.Complete(p.OpenOrderNos[0]);
            Assert.AreEqual(_config.orderSlotsAtStart + 1, p.OpenOrdersMax);
        }
    }
}
