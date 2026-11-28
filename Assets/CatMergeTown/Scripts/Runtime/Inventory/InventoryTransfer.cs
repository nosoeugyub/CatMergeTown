using CatMergeTown.Board;
using UnityEngine;

namespace CatMergeTown.Inventory
{
    /// <summary>보드 ↔ 마을 인벤토리 이동 결과.</summary>
    public enum TransferResult
    {
        Moved,

        /// <summary>옮길 조각이 없다 (빈칸 / 없는 인벤토리 칸).</summary>
        Nothing,

        /// <summary>생산기는 인벤토리로 옮길 수 없다.</summary>
        Generator,

        /// <summary>인벤토리가 가득 찼다.</summary>
        InventoryFull,

        /// <summary>꺼낼 칸이 보드 밖이거나 차 있다.</summary>
        CellNotEmpty,

        /// <summary>보드에 빈칸이 없다.</summary>
        BoardFull,
    }

    /// <summary>보드 ↔ 마을 인벤토리 이동 (M9). 실패하면 아무것도 바뀌지 않는다.</summary>
    public static class InventoryTransfer
    {
        /// <summary>보드 칸의 아이템을 인벤토리에 넣는다. 생산기·가득 참이면 그대로 둔다.</summary>
        public static TransferResult BoardToInventory(BoardModel board, Vector2Int cell, VillageInventory inventory)
        {
            var piece = board?.Get(cell);
            if (piece == null || inventory == null) return TransferResult.Nothing;
            if (!VillageInventory.CanStore(piece)) return TransferResult.Generator;
            if (inventory.IsFull) return TransferResult.InventoryFull;

            board.Remove(cell);
            inventory.TryAdd(piece);
            return TransferResult.Moved;
        }

        public static TransferResult BoardToInventory(BoardModel board, BoardPiece piece, VillageInventory inventory) =>
            board != null && board.TryFind(piece, out var cell)
                ? BoardToInventory(board, cell, inventory)
                : TransferResult.Nothing;

        /// <summary>인벤토리 칸의 아이템을 보드의 지정한 빈칸으로 꺼낸다.</summary>
        public static TransferResult InventoryToBoard(VillageInventory inventory, int index, BoardModel board, Vector2Int cell)
        {
            var piece = inventory?.Get(index);
            if (piece == null || board == null) return TransferResult.Nothing;
            if (!board.IsEmpty(cell)) return TransferResult.CellNotEmpty;

            inventory.RemoveAt(index);
            board.TryPlace(piece, cell);
            return TransferResult.Moved;
        }

        /// <summary>인벤토리 칸의 아이템을 origin 에서 가장 가까운 빈칸으로 꺼낸다 (탭/버튼으로 꺼낼 때).</summary>
        public static TransferResult InventoryToNearestEmpty(VillageInventory inventory, int index, BoardModel board, Vector2Int origin)
        {
            if (inventory?.Get(index) == null || board == null) return TransferResult.Nothing;
            if (!board.TryFindNearestEmpty(origin, out var cell)) return TransferResult.BoardFull;
            return InventoryToBoard(inventory, index, board, cell);
        }
    }
}
