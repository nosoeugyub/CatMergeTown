using CatMergeTown.Data;

namespace CatMergeTown.Board
{
    public enum BoardPieceKind
    {
        /// <summary>생산기 (generators.csv gen_id).</summary>
        Generator,

        /// <summary>아이템 (items.csv 체인:단계).</summary>
        Item,
    }

    /// <summary>
    /// 보드 칸 하나에 놓이는 것 (생산기 또는 아이템). 위치는 BoardModel 이 관리한다.
    /// Id 는 보드 안에서 유일한 번호 (뷰가 같은 조각을 추적할 때 쓴다).
    /// </summary>
    public sealed class BoardPiece
    {
        public int Id { get; internal set; }
        public BoardPieceKind Kind { get; }

        /// <summary>생산기일 때 gen_id, 아이템이면 null.</summary>
        public string GenId { get; }

        /// <summary>아이템일 때 체인:단계. 생산기면 default.</summary>
        public ItemRef Item { get; }

        private BoardPiece(BoardPieceKind kind, string genId, ItemRef item)
        {
            Kind = kind;
            GenId = genId;
            Item = item;
        }

        public static BoardPiece CreateGenerator(string genId) =>
            new BoardPiece(BoardPieceKind.Generator, genId, default);

        public static BoardPiece CreateItem(ItemRef item) =>
            new BoardPiece(BoardPieceKind.Item, null, item);

        public bool IsGenerator => Kind == BoardPieceKind.Generator;
        public bool IsItem => Kind == BoardPieceKind.Item;

        public override string ToString() => IsGenerator ? $"gen:{GenId}" : $"item:{Item}";
    }
}
