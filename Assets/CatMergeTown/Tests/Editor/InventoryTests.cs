using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Inventory;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-011 완료 기준: 마을 인벤토리(M9) 4칸·5번째 거절, 생산기 보관 불가, 보드 빈칸으로 꺼내기,
    /// 확인 후 버리기(취소하면 남음), 생산기에는 버리기 없음, 마을 이동 시 내용물 삭제·구매 슬롯 유지.
    /// </summary>
    public class InventoryTests
    {
        private GameConfig _config;
        private readonly List<Object> _cleanup = new List<Object>();

        private static readonly ItemRef Wheat = new ItemRef("A", 1);
        private static readonly ItemRef Flour = new ItemRef("A", 2);

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private static string ReadTable(string file) =>
            System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private BoardModel NewBoard() => new BoardModel(_config.BoardSize);

        private static BoardPiece PlaceItem(BoardModel board, Vector2Int cell, ItemRef item)
        {
            var p = BoardPiece.CreateItem(item);
            Assert.IsTrue(board.TryPlace(p, cell));
            return p;
        }

        private static BoardPiece PlaceGen(BoardModel board, Vector2Int cell)
        {
            var p = BoardPiece.CreateGenerator("wheat_basket");
            Assert.IsTrue(board.TryPlace(p, cell));
            return p;
        }

        // ───────── 모델: 4칸, 구매 슬롯 0 ─────────

        [Test]
        public void Inventory_Default_4Slots_Purchased0()
        {
            var inv = new VillageInventory(_config);
            Assert.AreEqual(4, _config.villageInventoryBase, "§3 village_inventory_base 기본값 4");
            Assert.AreEqual(4, inv.BaseSlots);
            Assert.AreEqual(0, inv.PurchasedSlots, "첫 테스트 구매 수 0");
            Assert.AreEqual(4, inv.Capacity);
        }

        [Test]
        public void Inventory_BaseSlots_ReadFromConfig()
        {
            var inv = new VillageInventory(_config);
            _config.villageInventoryBase = 6;
            Assert.AreEqual(6, inv.Capacity, "설정 값을 매번 읽어야 한다 (하드코딩 금지)");
            inv.SetPurchasedSlots(2);
            Assert.AreEqual(8, inv.Capacity);
        }

        // ───────── 완료 기준 1: 4칸, 5번째는 들어가지 않는다 ─────────

        [Test]
        public void Inventory_FifthItem_Rejected()
        {
            var inv = new VillageInventory(_config);
            for (int i = 0; i < 4; i++)
                Assert.AreEqual(InventoryAddResult.Added, inv.TryAdd(BoardPiece.CreateItem(Wheat)));
            Assert.IsTrue(inv.IsFull);
            Assert.AreEqual(InventoryAddResult.Full, inv.TryAdd(BoardPiece.CreateItem(Wheat)));
            Assert.AreEqual(4, inv.Count);
        }

        [Test]
        public void BoardToInventory_FifthItem_StaysOnBoard()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            for (int i = 0; i < 4; i++)
            {
                PlaceItem(board, V(i, 0), Wheat);
                Assert.AreEqual(TransferResult.Moved, InventoryTransfer.BoardToInventory(board, V(i, 0), inv));
                Assert.IsTrue(board.IsEmpty(V(i, 0)));
            }
            var fifth = PlaceItem(board, V(4, 0), Flour);
            Assert.AreEqual(TransferResult.InventoryFull, InventoryTransfer.BoardToInventory(board, V(4, 0), inv));
            Assert.AreSame(fifth, board.Get(V(4, 0)), "5번째 아이템은 보드에 그대로 있다");
            Assert.AreEqual(4, inv.Count);
        }

        // ───────── 완료 기준 2: 생산기는 인벤토리로 옮겨지지 않는다 ─────────

        [Test]
        public void Generator_CannotMoveToInventory()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var gen = PlaceGen(board, V(3, 4));

            Assert.IsFalse(VillageInventory.CanStore(gen));
            Assert.AreEqual(TransferResult.Generator, InventoryTransfer.BoardToInventory(board, V(3, 4), inv));
            Assert.AreSame(gen, board.Get(V(3, 4)));
            Assert.AreEqual(0, inv.Count);
            Assert.AreEqual(InventoryAddResult.NotAllowed, inv.TryAdd(BoardPiece.CreateGenerator("tool_box")));
            Assert.AreEqual(0, inv.Count);

            var actions = new ItemActionController(board, inv);
            actions.Select(gen);
            Assert.IsFalse(actions.CanStoreSelected, "생산기를 고르면 보관 버튼이 없다");
            Assert.AreEqual(TransferResult.Generator, actions.StoreSelected());
            Assert.AreSame(gen, board.Get(V(3, 4)));
        }

        // ───────── 완료 기준 3: 인벤토리 아이템을 보드 빈칸으로 다시 꺼낸다 ─────────

        [Test]
        public void InventoryItem_CanBeTakenBackToEmptyCell()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var item = PlaceItem(board, V(0, 0), Flour);
            InventoryTransfer.BoardToInventory(board, V(0, 0), inv);

            Assert.AreEqual(TransferResult.Moved, InventoryTransfer.InventoryToBoard(inv, 0, board, V(5, 5)));
            Assert.AreSame(item, board.Get(V(5, 5)), "같은 아이템(체인·단계)이 지정한 빈칸에 나온다");
            Assert.AreEqual(Flour, board.Get(V(5, 5)).Item);
            Assert.AreEqual(0, inv.Count);
        }

        [Test]
        public void TakeOut_ToOccupiedCell_KeepsItemInInventory()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var stored = BoardPiece.CreateItem(Flour);
            inv.TryAdd(stored);
            var blocker = PlaceItem(board, V(2, 2), Wheat);

            Assert.AreEqual(TransferResult.CellNotEmpty, InventoryTransfer.InventoryToBoard(inv, 0, board, V(2, 2)));
            Assert.AreSame(blocker, board.Get(V(2, 2)));
            Assert.AreSame(stored, inv.Get(0));
            Assert.AreEqual(TransferResult.CellNotEmpty, InventoryTransfer.InventoryToBoard(inv, 0, board, V(-1, 0)), "보드 밖");
            Assert.AreSame(stored, inv.Get(0));
        }

        [Test]
        public void TakeOutButton_GoesToNearestEmpty_AndRefusesWhenBoardFull()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var stored = BoardPiece.CreateItem(Flour);
            inv.TryAdd(stored);
            var actions = new ItemActionController(board, inv);
            var center = BoardSetup.CenterCell(board);

            PlaceItem(board, center, Wheat);
            actions.Select(stored);
            Assert.IsTrue(actions.CanTakeOutSelected);
            Assert.AreEqual(TransferResult.Moved, actions.TakeOutSelected(center));
            Assert.IsTrue(board.TryFind(stored, out var cell));
            Assert.AreEqual(1, Mathf.Abs(cell.x - center.x) + Mathf.Abs(cell.y - center.y), "가운데 옆 가장 가까운 빈칸");

            // 보드가 가득 차면 꺼내지 않고 인벤토리에 남는다
            var full = NewBoard();
            foreach (var c in full.AllCells()) PlaceItem(full, c, Wheat);
            var inv2 = new VillageInventory(_config);
            var kept = BoardPiece.CreateItem(Flour);
            inv2.TryAdd(kept);
            Assert.AreEqual(TransferResult.BoardFull, InventoryTransfer.InventoryToNearestEmpty(inv2, 0, full, center));
            Assert.AreSame(kept, inv2.Get(0));
        }

        // ───────── 완료 기준 4: 확인을 누른 경우에만 사라지고, 취소하면 남는다 ─────────

        [Test]
        public void Discard_BoardItem_CancelKeeps_ConfirmRemoves()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var item = PlaceItem(board, V(1, 1), Wheat);
            var actions = new ItemActionController(board, inv);

            actions.Select(item);
            Assert.IsTrue(actions.CanDiscardSelected);
            Assert.IsTrue(actions.RequestDiscard());
            Assert.IsTrue(actions.IsConfirmingDiscard);
            Assert.AreSame(item, board.Get(V(1, 1)), "확인 전에는 사라지지 않는다");

            actions.CancelDiscard();
            Assert.IsFalse(actions.IsConfirmingDiscard);
            Assert.AreSame(item, board.Get(V(1, 1)), "취소하면 그대로 남는다");

            Assert.IsTrue(actions.RequestDiscard());
            Assert.IsTrue(actions.ConfirmDiscard());
            Assert.IsTrue(board.IsEmpty(V(1, 1)), "확인하면 사라진다");
            Assert.IsNull(actions.Selected);
        }

        [Test]
        public void Discard_InventoryItem_CancelKeeps_ConfirmRemoves()
        {
            var board = NewBoard();
            var inv = new VillageInventory(_config);
            var item = BoardPiece.CreateItem(Flour);
            inv.TryAdd(item);
            var actions = new ItemActionController(board, inv);

            actions.Select(item);
            Assert.AreEqual(ItemLocation.Inventory, actions.SelectedLocation);
            Assert.IsTrue(actions.RequestDiscard());
            actions.CancelDiscard();
            Assert.AreSame(item, inv.Get(0));

            Assert.IsTrue(actions.RequestDiscard());
            Assert.IsTrue(actions.ConfirmDiscard());
            Assert.AreEqual(0, inv.Count);
        }

        [Test]
        public void ConfirmWithoutRequest_RemovesNothing()
        {
            var board = NewBoard();
            var item = PlaceItem(board, V(0, 0), Wheat);
            var actions = new ItemActionController(board, new VillageInventory(_config));
            actions.Select(item);
            Assert.IsFalse(actions.ConfirmDiscard());
            Assert.AreSame(item, board.Get(V(0, 0)));
        }

        // ───────── 완료 기준 5: 생산기에는 버리기 기능이 없다 ─────────

        [Test]
        public void Generator_HasNoDiscard()
        {
            var board = NewBoard();
            var gen = PlaceGen(board, V(3, 4));
            var actions = new ItemActionController(board, new VillageInventory(_config));

            actions.Select(gen);
            Assert.AreSame(gen, actions.Selected);
            Assert.IsFalse(ItemActionController.CanDiscard(gen));
            Assert.IsFalse(actions.CanDiscardSelected, "생산기를 고르면 버리기 버튼이 없다");
            Assert.IsFalse(actions.RequestDiscard());
            Assert.IsFalse(actions.IsConfirmingDiscard);
            Assert.IsFalse(actions.ConfirmDiscard());
            Assert.AreSame(gen, board.Get(V(3, 4)));
        }

        // ───────── 마을 이동: 내용물 삭제, 구매 슬롯 유지 ─────────

        [Test]
        public void VillageChange_ClearsContents_KeepsPurchasedSlots()
        {
            var inv = new VillageInventory(_config, purchasedSlots: 2);
            inv.TryAdd(BoardPiece.CreateItem(Wheat));
            inv.TryAdd(BoardPiece.CreateItem(Flour));
            inv.ClearForVillageChange();
            Assert.AreEqual(0, inv.Count);
            Assert.AreEqual(2, inv.PurchasedSlots);
            Assert.AreEqual(6, inv.Capacity);
        }

        // ───────── 화면: 버리기 버튼·확인 팝업 ─────────

        private VillageInventoryPanel NewPanel(BoardModel model, out BoardView boardView)
        {
            var canvasGo = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            _cleanup.Add(canvasGo);
            var boardGo = new GameObject("Board", typeof(RectTransform));
            boardGo.transform.SetParent(canvasGo.transform, false);
            boardView = boardGo.AddComponent<BoardView>();

            var source = ScriptableObject.CreateInstance<GameDataSource>();
            source.config = _config;
            _cleanup.Add(source);
            boardView.DataSource = source;

            var panelGo = new GameObject("Inventory", typeof(RectTransform));
            panelGo.SetActive(false);
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panel = panelGo.AddComponent<VillageInventoryPanel>();
            panel.Board = boardView;
            panelGo.SetActive(true);
            panel.ConnectToBoard(); // EditMode 에서는 OnEnable 이 불리지 않으므로 직접 연결
            panel.BuildUi();
            panel.BindBoard(model);
            return panel;
        }

        [Test]
        public void Panel_DiscardButton_HiddenForGenerator_ShownForItem_PopupGates()
        {
            var board = NewBoard();
            var gen = PlaceGen(board, V(3, 4));
            var item = PlaceItem(board, V(0, 0), Wheat);
            var panel = NewPanel(board, out _);

            Assert.AreEqual(4, panel.SlotsRoot.GetComponentsInChildren<InventorySlotView>(true).Length, "칸 4개");
            Assert.IsFalse(panel.DiscardButtonObject.activeSelf, "선택 없음 → 버리기 없음");

            panel.Actions.Select(gen);
            Assert.IsFalse(panel.DiscardButtonObject.activeSelf, "생산기 → 버리기 버튼이 나타나지 않는다");

            panel.Actions.Select(item);
            Assert.IsTrue(panel.DiscardButtonObject.activeSelf, "아이템 → 버리기 버튼");

            panel.DiscardButtonObject.GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(panel.ConfirmPopup.activeSelf, "버리기 → 확인 팝업");
            Assert.AreSame(item, board.Get(V(0, 0)));

            ClickPopup(panel, "CancelButton");
            Assert.IsFalse(panel.ConfirmPopup.activeSelf);
            Assert.AreSame(item, board.Get(V(0, 0)), "취소 → 남는다");

            panel.DiscardButtonObject.GetComponent<Button>().onClick.Invoke();
            ClickPopup(panel, "ConfirmButton");
            Assert.IsFalse(panel.ConfirmPopup.activeSelf);
            Assert.IsTrue(board.IsEmpty(V(0, 0)), "확인 → 사라진다");
        }

        [Test]
        public void Panel_NewBoardBound_ClearsInventory()
        {
            var board = NewBoard();
            var panel = NewPanel(board, out var boardView);
            panel.Inventory.TryAdd(BoardPiece.CreateItem(Wheat));
            Assert.AreEqual(1, panel.Inventory.Count);

            var db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            boardView.Bind(db, board);          // 첫 연결 (이전 모델 없음) → 유지
            Assert.AreEqual(1, panel.Inventory.Count);
            boardView.Bind(db, NewBoard());     // 다른 보드 = 마을 이동 → 비움
            Assert.AreEqual(0, panel.Inventory.Count);
            Assert.AreEqual(4, panel.Inventory.Capacity);
        }

        // ───────── 12-11 5-7 다이아로 칸 늘리기 ─────────

        [Test]
        public void SlotShop_PriceGrows_UpToMax()
        {
            var prices = Enumerable.Range(0, _config.inventorySlotMaxBuy).Select(n => InventorySlotShop.PriceFor(_config, n)).ToList();
            CollectionAssert.AreEqual(new[] { 10, 16, 26, 41, 66, 105, 168, 268 }, prices);
            Assert.AreEqual(0, InventorySlotShop.PriceFor(_config, _config.inventorySlotMaxBuy), "최대면 더 못 산다");
        }

        [Test]
        public void SlotShop_Buy_SpendsDiamonds_AddsSlot_StopsWhenShortOrMaxed()
        {
            CatMergeTown.Economy.Diamonds.ResetForTests(30);
            var inv = new VillageInventory(_config);
            int baseCap = inv.Capacity;

            Assert.AreEqual(SlotBuyResult.Bought, InventorySlotShop.TryBuy(inv, _config));
            Assert.AreEqual(baseCap + 1, inv.Capacity);
            Assert.AreEqual(20, CatMergeTown.Economy.Diamonds.Amount);
            Assert.AreEqual(SlotBuyResult.Bought, InventorySlotShop.TryBuy(inv, _config)); // 16
            Assert.AreEqual(4, CatMergeTown.Economy.Diamonds.Amount);
            Assert.AreEqual(SlotBuyResult.NotEnoughDiamonds, InventorySlotShop.TryBuy(inv, _config), "26 이 필요");
            Assert.AreEqual(4, CatMergeTown.Economy.Diamonds.Amount, "모자라면 쓰지 않는다");
            Assert.AreEqual(baseCap + 2, inv.Capacity);

            inv.SetPurchasedSlots(_config.inventorySlotMaxBuy);
            CatMergeTown.Economy.Diamonds.ResetForTests(9999);
            Assert.AreEqual(SlotBuyResult.MaxReached, InventorySlotShop.TryBuy(inv, _config));
            Assert.AreEqual(9999, CatMergeTown.Economy.Diamonds.Amount);
        }

        [Test]
        public void ShelfPopup_BuySlotButton_ShowsPrice_AndAddsShelfSlot()
        {
            CatMergeTown.Economy.Diamonds.ResetForTests(100);
            var board = NewBoard();
            var panel = NewPanel(board, out _);
            panel.Open();
            var button = panel.ShelfPopup.GetComponentsInChildren<Button>(true).First(b => b.name == "BuySlotButton");
            StringAssert.Contains(CatMergeTown.Hud.CurrencyIcons.DiamondAmount(10), button.GetComponentInChildren<TMPro.TMP_Text>(true).text);
            int before = panel.Inventory.Capacity;

            panel.OnBuySlotClicked();

            Assert.AreEqual(before + 1, panel.Inventory.Capacity);
            Assert.AreEqual("선반 칸이 하나 늘었어요!", panel.LastSlotBuyMessage);
            StringAssert.Contains(CatMergeTown.Hud.CurrencyIcons.DiamondAmount(16), button.GetComponentInChildren<TMPro.TMP_Text>(true).text, "다음 값으로 바뀐다");
            Assert.AreEqual(before + 1, panel.ShelfPopup.GetComponentsInChildren<RectTransform>(true).Count(r => r.name.StartsWith("Slot_")));
        }

        // ───────── 12-10 선반형 팝업: 누르면 보드로, 보드가 꽉 차면 토스트 ─────────

        [Test]
        public void ShelfPopup_OpensAndCloses_FourPerShelf()
        {
            var board = NewBoard();
            var panel = NewPanel(board, out _);
            Assert.IsFalse(panel.ShelfPopup.activeSelf, "처음엔 닫혀 있다");
            panel.Open();
            Assert.IsTrue(panel.ShelfPopup.activeSelf, "[인벤토리] → 선반 팝업");
            Assert.GreaterOrEqual(panel.ShelfPopup.GetComponentsInChildren<RectTransform>(true).Count(r => r.name == VillageInventoryPanel.ShelfBoardName),
                VillageInventoryPanel.MinShelfRows, "선반 4줄 이상");
            Assert.AreEqual(0f, panel.CurrentLift, "하단 바는 띄우지 않는다");
            panel.Close();
            Assert.IsFalse(panel.ShelfPopup.activeSelf);
        }

        [Test]
        public void ShelfPopup_TapItem_GoesToBoard_BoardFullShowsToast()
        {
            var board = NewBoard();
            var panel = NewPanel(board, out _);
            var stored = BoardPiece.CreateItem(Flour);
            panel.Inventory.TryAdd(stored);
            panel.Open();

            panel.OnSlotClicked(0);
            Assert.AreEqual(0, panel.Inventory.Count, "누르면 인벤토리에서 빠진다");
            Assert.IsTrue(board.TryFind(stored, out _), "보드로 간다");

            foreach (var c in board.AllCells()) if (board.IsEmpty(c)) PlaceItem(board, c, Wheat);
            var kept = BoardPiece.CreateItem(Flour);
            panel.Inventory.TryAdd(kept);
            panel.OnSlotClicked(0);
            Assert.AreSame(kept, panel.Inventory.Get(0), "보드가 꽉 차면 인벤토리에 남는다");
            Assert.AreEqual("보드가 꽉 찼어요", panel.LastToast);
        }

        private static void ClickPopup(VillageInventoryPanel panel, string buttonName)
        {
            var button = panel.ConfirmPopup.GetComponentsInChildren<Button>(true).First(b => b.name == buttonName);
            button.onClick.Invoke();
        }
    }
}
