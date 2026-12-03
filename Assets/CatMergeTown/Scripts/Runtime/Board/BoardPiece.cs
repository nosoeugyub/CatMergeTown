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

        /// <summary>소멸형 생산기 (temp_generators.csv temp_gen_id) — uses 번 생산하면 사라진다 (12-03).</summary>
        public static BoardPiece CreateTempGenerator(string tempGenId, int uses) =>
            new BoardPiece(BoardPieceKind.Generator, tempGenId, default) { UsesLeft = uses };

        /// <summary>버블에 담긴 아이템 (12-03) — expireAt(게임 시각)까지 터뜨리면 일반 아이템, 아니면 골드로 바뀐다.</summary>
        public static BoardPiece CreateBubble(ItemRef item, double expireAt) =>
            new BoardPiece(BoardPieceKind.Item, null, item) { BubbleExpireAt = expireAt };

        public bool IsGenerator => Kind == BoardPieceKind.Generator;
        public bool IsItem => Kind == BoardPieceKind.Item;

        /// <summary>소멸형 생산기의 남은 생산 횟수 (일반 생산기·아이템은 0).</summary>
        public int UsesLeft { get; set; }

        /// <summary>소멸형 생산기인가 (남은 횟수가 있는 생산기).</summary>
        public bool IsTempGenerator => IsGenerator && UsesLeft > 0;

        /// <summary>버블이 사라지는 게임 시각 (버블이 아니면 0). 버블은 머지·납품·인벤토리에 쓸 수 없다.</summary>
        public double BubbleExpireAt { get; set; }

        public bool IsBubble => IsItem && BubbleExpireAt > 0d;

        /// <summary>버블을 터뜨려 일반 아이템으로 만든다.</summary>
        public void PopBubble() => BubbleExpireAt = 0d;

        public override string ToString() => IsGenerator ? $"gen:{GenId}" : IsBubble ? $"bubble:{Item}" : $"item:{Item}";
    }
}
