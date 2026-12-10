using CatMergeTown.Board;
using CatMergeTown.Data;
using System.Collections.Generic;
using System.Linq;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 가십하버식 초반 뒤 테스트용 시작 보드. 실제 시작 보드는 밀 바구니가 조각 2개이고 거의 꽉 차 있어
    /// 생산·이동 규칙을 보는 테스트에는 맞지 않는다 → 조각을 조립하고, 봉인·구역이 아닌 안개 칸을 속 아이템 없이 연다.
    /// 시작 보드 배치 자체는 BoardLockTests·BoardZoneTests·GossipHarborOpeningTests 가 본다.
    /// </summary>
    internal static class TestBoards
    {
        public static BoardModel Ready(GameDatabase db, List<DataIssue> issues = null)
        {
            var board = BoardSetup.CreateStartBoard(db, issues);
            if (board == null) return null;
            MakeRoom(board);
            return board;
        }

        /// <summary>조각을 조립하고 봉인·구역이 아닌 안개 칸을 속 아이템 없이 연다.</summary>
        public static void MakeRoom(BoardModel board)
        {
            BoardSetup.AssembleAllPieces(board);
            foreach (var c in board.LockedCells().ToList())
            {
                if (board.TryGetKey(c, out _) || board.ZoneOf(c) != null) continue;
                board.Unhide(c);
                board.Unlock(c);
            }
        }
    }
}
