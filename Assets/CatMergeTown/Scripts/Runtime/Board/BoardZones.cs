using System;
using System.Collections.Generic;
using CatMergeTown.Data;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 구역 잠금과 섬 홈 건물 연결 (12-10 보드 공간 성장, QA/레벨시트_보드구역잠금.md).
    /// 구역은 homes.csv zone 열의 건물을 고치면 열린다. 보드는 게임 전체 1개라 어느 마을 건물이든 본다.
    /// </summary>
    public static class BoardZones
    {
        /// <summary>이 구역을 여는 건물 (없으면 null).</summary>
        public static HomeTaskRow Opener(GameDatabase db, string zoneId)
        {
            if (db?.Homes == null || string.IsNullOrEmpty(zoneId)) return null;
            foreach (var r in db.Homes.Rows)
                if (r.Zone == zoneId) return r;
            return null;
        }

        /// <summary>
        /// 이미 고친 건물의 구역을 연다 (보드에 들어올 때, 로비에서 고친 뒤 앱을 다시 켰을 때). 연 구역 ID 목록.
        /// done = 마을 ID → 고친 과제 (보통 HomeProgress.DoneForBoard).
        /// </summary>
        public static List<string> SyncWithHomes(GameDatabase db, BoardModel board, Func<string, HashSet<string>> done)
        {
            var opened = new List<string>();
            if (db?.Homes == null || board == null || done == null) return opened;
            foreach (var r in db.Homes.Rows)
            {
                if (string.IsNullOrEmpty(r.Zone) || !board.IsZoneLocked(r.Zone)) continue;
                var d = done(r.VillageId);
                if (d != null && d.Contains(r.TaskId) && board.UnlockZone(r.Zone).Count > 0) opened.Add(r.Zone);
            }
            return opened;
        }

        /// <summary>
        /// 구역이 생기기 전 저장본 이전: start_board zone_cells 칸이 아직 안개 칸으로 잠겨 있으면 구역 칸으로 바꾼다.
        /// 이미 열린 칸은 그대로 둔다 (플레이어가 연 공간을 다시 빼앗지 않는다). 바꾼 칸 수.
        /// </summary>
        public static int MigrateLegacyFog(GameDatabase db, BoardModel board)
        {
            if (db?.StartBoard == null || board == null) return 0;
            int n = 0;
            foreach (var z in db.StartBoard.Zones)
                foreach (var cell in z.Cells)
                    if (board.IsLocked(cell) && !board.TryGetKey(cell, out _) && board.ZoneOf(cell) == null && board.LockZone(cell, z.Id))
                        n++;
            return n;
        }

        /// <summary>구역 칸 안내 글자 ("부두를 고치면 열려요"). 여는 건물을 모르면 "공사 중".</summary>
        public static string HintText(GameDatabase db, string zoneId)
        {
            var row = Opener(db, zoneId);
            string name = row != null && !string.IsNullOrEmpty(row.Name) ? row.Name : null;
            return name == null ? "공사 중" : $"{name}{KoreanJosa.EulReul(name)} 고치면 열려요";
        }
    }
}
