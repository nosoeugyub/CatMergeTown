using System.Collections.Generic;
using System.Linq;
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
            if (village == null || (village.ThickFog.Count == 0 && village.PreviewFog.Count == 0 && village.SealKeys.Count == 0) || state == null) return false;
            return state.thickFogVillages == null || !state.thickFogVillages.Contains(villageId);
        }

        /// <summary>
        /// 12-10 가십하버식 묶인 재료 (start_board.csv fog_items 의 c# 칸): 첫 마을에서만 장애물이다.
        /// 다음 마을부터는 아직 묶여 있는 칸을 그 아이템 그대로 풀고, 아직 안개 속에 있으면 묶임 없이 나오게 바꾼다
        /// (보드는 게임 전체 1개라 그대로 두면 더 안 만드는 재료 칸이 영영 막힌다). 풀거나 바꾼 칸 수. 여러 번 불러도 된다.
        /// </summary>
        public static int ReleaseBound(BoardModel board, GameDatabase db, string villageId, GeneratorHousingState state = null)
        {
            if (board == null || db?.StartBoard == null || db.Villages.Count == 0 || string.IsNullOrEmpty(villageId)) return 0;
            int n = ReleaseVillageSeals(board, villageId, state);
            if (villageId == db.Villages[0].VillageId) return n;
            foreach (var cell in db.StartBoard.FogBound)
            {
                if (board.SealedCells().Any(k => k.Key == cell)) { if (board.ReleaseSeal(cell)) n++; }
                else if (board.TryGetHidden(cell, out var item, out bool bound) && bound && board.Hide(cell, item)) n++;
            }
            return n;
        }

        /// <summary>앞 마을에서 깐 회색 칸(seal_keys)을 그 아이템 그대로 푼다 (12-11 5-6). 이 마을 것은 남긴다. 푼 칸 수.</summary>
        public static int ReleaseVillageSeals(BoardModel board, string villageId, GeneratorHousingState state)
        {
            if (board == null || state?.villageSeals == null || state.villageSeals.Count == 0) return 0;
            int n = 0;
            foreach (var entry in state.villageSeals.ToList())
            {
                int colon = entry.IndexOf(':');
                if (colon <= 0 || entry.Substring(0, colon) == villageId) continue;
                var xy = entry.Substring(colon + 1).Split(',');
                state.villageSeals.Remove(entry);
                if (xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y) && board.ReleaseSeal(new Vector2Int(x, y))) n++;
            }
            return n;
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
            foreach (var k in db.GetVillage(villageId).SealKeys) // 12-11 5-6 마을 회색 칸
            {
                if (!db.HasItem(k.Item)) continue;
                if (board.EmptyCount <= MinFreeCells) break;
                var origin = new Vector2Int(Mathf.Clamp(k.X, 0, board.Width - 1), Mathf.Clamp(k.Y, 0, board.Height - 1));
                Vector2Int cell = origin;
                if (!board.IsEmpty(cell) && !board.TryFindNearestEmpty(origin, out cell)) break;
                if (board.Seal(cell, k.Item))
                {
                    if (state.villageSeals == null) state.villageSeals = new List<string>();
                    state.villageSeals.Add($"{villageId}:{cell.x},{cell.y}");
                }
            }
            return n;
        }
    }
}
