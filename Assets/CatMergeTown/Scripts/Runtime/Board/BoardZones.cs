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

        /// <summary>
        /// 구역 칸을 눌렀을 때 두 줄 안내 (12-29). 첫 줄 = <see cref="HintText"/>, 둘째 줄 = 지금 할 일:
        /// - 여는 건물이 뒤 마을에 있으면 그 마을 이름, 앞 건물이 남았으면 지금 고칠 수 있는 건물, 차례가 왔으면 섬 홈으로 안내.
        /// done = 마을 ID → 고친 과제 (보통 HomeProgress.DoneForBoard).
        /// </summary>
        public static string GuideText(GameDatabase db, string zoneId, string currentVillageId, Func<string, HashSet<string>> done)
        {
            string first = HintText(db, zoneId);
            var row = Opener(db, zoneId);
            if (row == null || string.IsNullOrEmpty(row.Name)) return first;

            int here = db.Villages.FindIndex(v => v.VillageId == currentVillageId);
            int there = db.Villages.FindIndex(v => v.VillageId == row.VillageId);
            if (here >= 0 && there > here) return $"{first}\n{db.Villages[there].Name}에 있어요";

            var next = NextRepair(db, row, done?.Invoke(row.VillageId));
            if (next == null || string.IsNullOrEmpty(next.Name)) return first;
            return next == row ? $"{first}\n이제 섬 홈에서 고칠 차례예요!" : $"{first}\n먼저 섬 홈에서 {next.Name}부터!";
        }

        /// <summary>target 을 고치려면 지금 고칠 수 있는 건물 (선행 과제를 적힌 순서로 따라간다). 이미 고쳤으면 null.</summary>
        public static HomeTaskRow NextRepair(GameDatabase db, HomeTaskRow target, ICollection<string> done)
        {
            if (db?.Homes == null || target == null || (done != null && done.Contains(target.TaskId))) return null;
            var row = target;
            for (int guard = 0; guard <= db.Homes.Rows.Count; guard++) // 표가 잘못돼 선행 과제가 돌아도 멈춘다
            {
                string missing = row.Requires.Find(q => done == null || !done.Contains(q));
                if (missing == null) return row;
                row = db.Homes.Get(target.VillageId, missing);
                if (row == null) return null;
            }
            return null;
        }
    }
}
