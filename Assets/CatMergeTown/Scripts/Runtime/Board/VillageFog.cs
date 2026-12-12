using System.Linq;
using CatMergeTown.Data;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 첫 마을의 묶인 재료 풀기. 보드는 게임 전체에 1개이고 마을이 바뀌어도 그대로 이어진다.
    /// 마을에 들어갈 때 칸을 새로 잠그던 것(짙은 안개·다음 마을 예고·마을 회색 칸)은 12-12 에 삭제했다.
    /// </summary>
    public static class VillageFog
    {
        /// <summary>
        /// 12-10 묶인 재료 (start_board.csv fog_items 의 c# 칸): 첫 마을에서만 장애물이다.
        /// 다음 마을부터는 아직 묶여 있는 칸을 그 아이템 그대로 풀고, 아직 안개 속에 있으면 묶임 없이 나오게 바꾼다
        /// (그대로 두면 더 안 만드는 재료 칸이 영영 막힌다). 풀거나 바꾼 칸 수. 여러 번 불러도 된다.
        /// </summary>
        public static int ReleaseBound(BoardModel board, GameDatabase db, string villageId)
        {
            if (board == null || db?.StartBoard == null || db.Villages.Count == 0 || string.IsNullOrEmpty(villageId)) return 0;
            if (villageId == db.Villages[0].VillageId) return 0;
            int n = 0;
            foreach (var cell in db.StartBoard.FogBound)
            {
                if (board.SealedCells().Any(k => k.Key == cell)) { if (board.ReleaseSeal(cell)) n++; }
                else if (board.TryGetHidden(cell, out var item, out bool bound) && bound && board.Hide(cell, item)) n++;
            }
            return n;
        }
    }
}
