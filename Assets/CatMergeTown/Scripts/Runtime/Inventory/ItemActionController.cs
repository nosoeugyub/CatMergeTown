using System;
using CatMergeTown.Board;
using UnityEngine;

namespace CatMergeTown.Inventory
{
    /// <summary>선택한 조각이 있는 곳.</summary>
    public enum ItemLocation
    {
        None,
        Board,
        Inventory,
    }

    /// <summary>
    /// 선택한 조각(보드·인벤토리)에 대한 동작: 인벤토리에 보관, 보드로 꺼내기, 확인 후 버리기 (M9).
    /// 순수 C# — 화면(VillageInventoryPanel)은 이 상태를 보고 버튼·팝업을 켜고 끈다.
    ///
    /// 버리기 흐름: RequestDiscard → (확인 팝업) → ConfirmDiscard 를 눌러야만 사라진다. CancelDiscard 면 그대로 남는다.
    /// 생산기는 버릴 수 없다 → CanDiscardSelected 가 false 라 버리기 버튼이 나타나지 않고, RequestDiscard 도 거절한다.
    /// </summary>
    public sealed class ItemActionController
    {
        public BoardModel Board { get; }
        public VillageInventory Inventory { get; }

        /// <summary>선택한 조각 (없으면 null).</summary>
        public BoardPiece Selected { get; private set; }

        /// <summary>버리기 확인을 기다리는 조각 (확인 팝업이 떠 있는 동안만 null 이 아니다).</summary>
        public BoardPiece PendingDiscard { get; private set; }

        public bool IsConfirmingDiscard => PendingDiscard != null;

        /// <summary>선택·확인 대기 상태가 바뀌면 호출된다.</summary>
        public event Action Changed;

        public ItemActionController(BoardModel board, VillageInventory inventory)
        {
            Board = board ?? throw new ArgumentNullException(nameof(board));
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }

        // ───────── 선택 ─────────

        public ItemLocation LocationOf(BoardPiece piece)
        {
            if (piece == null) return ItemLocation.None;
            if (Board.TryFind(piece, out _)) return ItemLocation.Board;
            if (Inventory.Contains(piece)) return ItemLocation.Inventory;
            return ItemLocation.None;
        }

        public ItemLocation SelectedLocation => LocationOf(Selected);

        public void Select(BoardPiece piece)
        {
            if (IsConfirmingDiscard) return; // 팝업이 떠 있는 동안은 선택을 바꾸지 않는다
            if (LocationOf(piece) == ItemLocation.None) piece = null;
            if (Selected == piece) return;
            Selected = piece;
            Changed?.Invoke();
        }

        public void ClearSelection() => Select(null);

        /// <summary>보관 버튼: 보드 위 아이템만 (생산기 제외).</summary>
        public bool CanStoreSelected =>
            SelectedLocation == ItemLocation.Board && VillageInventory.CanStore(Selected);

        /// <summary>꺼내기 버튼: 인벤토리 안 아이템.</summary>
        public bool CanTakeOutSelected => SelectedLocation == ItemLocation.Inventory;

        /// <summary>버리기 가능 = 생산기가 아닌 아이템.</summary>
        public static bool CanDiscard(BoardPiece piece) => piece != null && piece.IsItem;

        /// <summary>버리기 버튼 표시 여부. 생산기를 선택하면 false.</summary>
        public bool CanDiscardSelected => SelectedLocation != ItemLocation.None && CanDiscard(Selected);

        // ───────── 보관 / 꺼내기 ─────────

        public TransferResult StoreSelected()
        {
            if (SelectedLocation != ItemLocation.Board) return TransferResult.Nothing;
            var piece = Selected;
            var result = InventoryTransfer.BoardToInventory(Board, piece, Inventory);
            Changed?.Invoke();
            return result;
        }

        /// <summary>선택한 인벤토리 아이템을 origin 에서 가장 가까운 빈칸으로 꺼낸다.</summary>
        public TransferResult TakeOutSelected(Vector2Int origin)
        {
            if (SelectedLocation != ItemLocation.Inventory) return TransferResult.Nothing;
            var result = InventoryTransfer.InventoryToNearestEmpty(Inventory, Inventory.IndexOf(Selected), Board, origin);
            Changed?.Invoke();
            return result;
        }

        // ───────── 버리기 (확인 필요) ─────────

        /// <summary>선택한 조각의 버리기 확인을 연다. 생산기·선택 없음이면 false.</summary>
        public bool RequestDiscard() => RequestDiscard(Selected);

        public bool RequestDiscard(BoardPiece piece)
        {
            if (IsConfirmingDiscard) return false;
            if (!CanDiscard(piece) || LocationOf(piece) == ItemLocation.None) return false;
            PendingDiscard = piece;
            Changed?.Invoke();
            return true;
        }

        /// <summary>확인: 대기 중인 아이템을 보드/인벤토리에서 없앤다. 없앴으면 true.</summary>
        public bool ConfirmDiscard()
        {
            var piece = PendingDiscard;
            if (piece == null) return false;
            PendingDiscard = null;

            bool removed = false;
            if (CanDiscard(piece))
            {
                if (Board.TryFind(piece, out var cell)) removed = Board.Remove(cell) != null;
                else removed = Inventory.Remove(piece);
            }
            if (removed && Selected == piece) Selected = null;
            Changed?.Invoke();
            return removed;
        }

        /// <summary>취소: 아무것도 지우지 않는다.</summary>
        public void CancelDiscard()
        {
            if (PendingDiscard == null) return;
            PendingDiscard = null;
            Changed?.Invoke();
        }
    }
}
