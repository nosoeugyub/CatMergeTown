using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 짙은 안개 칸 깔기 (12-09 마을 10 기믹 "두 번 머지해야 열리는 잠긴 칸").
    /// 보드는 게임 전체 1개라 시작 보드(start_board.csv)로는 마을 10에만 잠긴 칸을 둘 수 없다.
    /// 그래서 villages.csv thick_fog 에 적은 칸을 그 마을에 처음 들어갈 때 한 번 잠근다.
    /// - 칸이 빈칸이면 그 칸, 차 있으면 가장 가까운 빈칸.
    /// - 빈칸이 MinFreeCells 개 아래로 줄어들면 더 깔지 않는다 (보드가 꽉 막히지 않게).
    /// - 깐 마을은 GeneratorHousingState.thickFogVillages 에 적어 다시 켜도 또 깔지 않는다.
    /// 옆 칸 머지 1번 → 옅은 안개(보통 안개 칸), 2번 → 열림 (BoardModel.OpenFogAround).
    /// </summary>
    public static class VillageFog
    {
        /// <summary>짙은 안개를 깐 뒤에도 남겨 둘 빈칸 수.</summary>
        public const int MinFreeCells = 8;

        public static bool NeedsApply(GameDatabase db, string villageId, GeneratorHousingState state)
        {
            var village = db?.GetVillage(villageId);
            if (village == null || (village.ThickFog.Count == 0 && village.PreviewFog.Count == 0) || state == null) return false;
            return state.thickFogVillages == null || !state.thickFogVillages.Contains(villageId);
        }

        /// <summary>깐 짙은 안개 칸 수. 깔 것이 없거나 이미 깐 마을이면 0.</summary>
        public static int Apply(BoardModel board, GameDatabase db, string villageId, GeneratorHousingState state) =>
            Apply(board, db, villageId, state, out _);

        /// <summary>
        /// 짙은 안개를 깔고(돌려주는 값), 다음 마을 체인 예고 아이템을 안개 칸 속에 숨긴다 (previewPlaced, 12-10 4-8).
        /// 둘 다 빈칸이 MinFreeCells 개 아래로 줄어들면 멈춘다.
        /// </summary>
        public static int Apply(BoardModel board, GameDatabase db, string villageId, GeneratorHousingState state, out int previewPlaced)
        {
            previewPlaced = 0;
            if (board == null || !NeedsApply(db, villageId, state)) return 0;
            if (state.thickFogVillages == null) state.thickFogVillages = new List<string>();
            state.thickFogVillages.Add(villageId);

            int n = 0;
            foreach (var want in db.GetVillage(villageId).ThickFog)
            {
                if (board.EmptyCount <= MinFreeCells) break;
                var origin = new Vector2Int(Mathf.Clamp(want.x, 0, board.Width - 1), Mathf.Clamp(want.y, 0, board.Height - 1));
                Vector2Int cell = origin;
                if (!board.IsEmpty(cell) && !board.TryFindNearestEmpty(origin, out cell)) break;
                if (board.LockThick(cell)) n++;
            }
            foreach (var p in db.GetVillage(villageId).PreviewFog)
            {
                if (!db.HasItem(p.Item)) continue; // 다음 마을 표가 아직 없음
                if (board.EmptyCount <= MinFreeCells) break;
                var origin = new Vector2Int(Mathf.Clamp(p.X, 0, board.Width - 1), Mathf.Clamp(p.Y, 0, board.Height - 1));
                Vector2Int cell = origin;
                if (!board.IsEmpty(cell) && !board.TryFindNearestEmpty(origin, out cell)) break;
                if (board.Hide(cell, p.Item)) previewPlaced++;
            }
            return n;
        }
    }
}
