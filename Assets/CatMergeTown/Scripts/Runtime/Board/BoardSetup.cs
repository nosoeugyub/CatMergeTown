using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 마을 데이터(villages.csv board_layout·start_items)로 시작 보드를 만든다 (M1 시작 배치).
    ///
    /// 배치 규칙
    /// 1. board_layout 의 "gen_id@x,y" → 그 칸 (좌표는 BoardModel 기준, y=0 이 맨 위 줄).
    /// 2. 좌표 없는 "gen_id" → 보드 가운데 칸 (Width/2, Height/2) 에서 가장 가까운 빈칸.
    /// 3. start_items → 첫 생산기 칸에서 가장 가까운 빈칸부터 차례로 (생산기가 없으면 가운데 칸 기준).
    ///    M3 "생산기 근처 가장 가까운 빈칸" 과 같은 규칙이다.
    /// 4. locked_cells (12-05 A안 구석 상자형) → 그 칸들을 안개 칸으로 잠근다.
    ///    없으면 locked_rows (12-04 T-112) → 아래쪽 줄의 빈칸을 잠근다 (조각이 있는 칸은 열린 채 둔다).
    /// 보드 크기는 GameConfig(board_w × board_h) 에서 읽는다.
    /// </summary>
    public static class BoardSetup
    {
        public static BoardModel CreateForVillage(GameDatabase db, string villageId, List<DataIssue> issues = null)
        {
            if (db == null) throw new System.ArgumentNullException(nameof(db));
            var size = db.BoardSize;
            if (size.x <= 0 || size.y <= 0)
            {
                Report(issues, 0, "board", $"보드 크기가 잘못됐다 ({size.x}×{size.y}). GameConfig 를 확인할 것");
                return null;
            }

            var village = db.GetVillage(villageId);
            var board = new BoardModel(size) { MergeRules = new MergeRules(db) };
            if (village == null)
            {
                Report(issues, 0, "village_id", $"마을 '{villageId}' 가 villages.csv 에 없다");
                return board;
            }

            Fill(board, db, village, issues);
            if (village.LockedCells.Count > 0) LockCells(board, village, issues);
            else LockRows(board, village.LockedRows);
            SealKeys(board, db, village, issues);
            return board;
        }

        /// <summary>아래쪽 rows 줄의 빈칸을 잠근다. 잠근 수.</summary>
        public static int LockRows(BoardModel board, int rows)
        {
            int n = 0;
            rows = Mathf.Clamp(rows, 0, board.Height - 1);
            for (int y = board.Height - rows; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                    if (board.Lock(new Vector2Int(x, y))) n++;
            return n;
        }

        /// <summary>locked_cells 칸을 안개 칸으로 잠근다 (12-05). 조각이 있는 칸·보드 밖은 건너뛴다. 잠근 수.</summary>
        public static int LockCells(BoardModel board, VillageRow village, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var cell in village.LockedCells)
            {
                if (board.Lock(cell)) n++;
                else Report(issues, village.Line, "locked_cells", $"'{cell.x},{cell.y}' 칸을 잠글 수 없다 (보드 밖이거나 조각이 있거나 겹친다)");
            }
            return n;
        }

        /// <summary>lock_keys 칸을 봉인 아이템 칸으로 (12-05). 조각이 있는 칸·보드 밖·없는 아이템은 건너뛴다. 봉인한 수.</summary>
        public static int SealKeys(BoardModel board, GameDatabase db, VillageRow village, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var k in village.LockKeys)
            {
                var cell = new Vector2Int(k.X, k.Y);
                if (!db.HasItem(k.Item)) { Report(issues, village.Line, "lock_keys", $"아이템 '{k.Item.ChainId}:{k.Item.Tier}' 가 items.csv 에 없다"); continue; }
                if (!board.InBounds(cell) || board.Get(cell) != null) { Report(issues, village.Line, "lock_keys", $"'{k.X},{k.Y}' 칸을 봉인할 수 없다 (보드 밖이거나 조각이 있다)"); continue; }
                if (board.Seal(cell, k.Item)) n++;
            }
            return n;
        }

        public static Vector2Int CenterCell(BoardModel board) => new Vector2Int(board.Width / 2, board.Height / 2);

        /// <summary>
        /// 좌표 없는 생산기 규칙(가운데 칸에서 가장 가까운 빈칸)으로 생산기 1개를 놓는다.
        /// 주문 완료로 해금된 생산기(M3)를 놓을 때도 쓴다. 빈칸이 없으면 false.
        /// </summary>
        public static bool TryPlaceGenerator(BoardModel board, string genId, out Vector2Int cell, Vector2Int? preferred = null)
        {
            // 12-05 생산기 배치 레벨디자인: board_layout 에 정한 자리가 있으면 그 칸(차 있으면 가장 가까운 빈칸)
            var origin = preferred.HasValue && board.InBounds(preferred.Value) ? preferred.Value : CenterCell(board);
            if (!board.TryFindNearestEmpty(origin, out cell)) return false;
            return board.TryPlace(BoardPiece.CreateGenerator(genId), cell);
        }

        /// <summary>마을 board_layout 에 정한 생산기 자리 (없으면 null).</summary>
        public static Vector2Int? LayoutCell(GameDatabase db, string villageId, string genId)
        {
            var village = db?.GetVillage(villageId);
            if (village == null) return null;
            foreach (var p in village.BoardLayout.Concat(village.LockedGenLayout))
                if (p.GenId == genId && p.HasPosition) return new Vector2Int(p.X, p.Y);
            return null;
        }

        private static void Fill(BoardModel board, GameDatabase db, VillageRow village, List<DataIssue> issues)
        {
            Vector2Int? anchor = null;

            // 1) 좌표 지정 생산기 먼저 → 2) 좌표 없는 생산기
            foreach (bool positioned in new[] { true, false })
            {
                foreach (var p in village.BoardLayout)
                {
                    if (p.HasPosition != positioned) continue;
                    if (db.GetGenerator(p.GenId) == null)
                    {
                        Report(issues, village.Line, "board_layout", $"생산기 '{p.GenId}' 가 generators.csv 에 없다");
                        continue;
                    }

                    Vector2Int cell;
                    if (positioned)
                    {
                        cell = new Vector2Int(p.X, p.Y);
                        if (!board.IsEmpty(cell))
                        {
                            Report(issues, village.Line, "board_layout",
                                board.InBounds(cell)
                                    ? $"'{p.GenId}@{p.X},{p.Y}' 칸이 이미 차 있다"
                                    : $"'{p.GenId}@{p.X},{p.Y}' 는 보드({board.Width}×{board.Height}) 밖이다");
                            continue;
                        }
                    }
                    else if (!board.TryFindNearestEmpty(CenterCell(board), out cell))
                    {
                        Report(issues, village.Line, "board_layout", $"'{p.GenId}' 를 놓을 빈칸이 없다");
                        continue;
                    }

                    board.TryPlace(BoardPiece.CreateGenerator(p.GenId), cell);
                    if (!anchor.HasValue) anchor = cell;
                }
            }

            // 12-05: 잠긴 생산기도 정한 자리에 처음부터 놓는다 (집 건물을 고치면 그 자리에서 풀린다)
            foreach (var p in village.LockedGenLayout)
            {
                var cell = new Vector2Int(p.X, p.Y);
                if (db.GetGenerator(p.GenId) == null) Report(issues, village.Line, "locked_gen_layout", $"생산기 '{p.GenId}' 가 generators.csv 에 없다");
                else if (!board.IsEmpty(cell))
                    Report(issues, village.Line, "locked_gen_layout", board.InBounds(cell)
                        ? $"'{p.GenId}@{p.X},{p.Y}' 칸이 이미 차 있다"
                        : $"'{p.GenId}@{p.X},{p.Y}' 는 보드({board.Width}×{board.Height}) 밖이다");
                else board.TryPlace(BoardPiece.CreateGenerator(p.GenId), cell);
            }

            var origin = anchor ?? CenterCell(board);
            foreach (var ic in village.StartItems)
            {
                if (!db.HasItem(ic.Item))
                {
                    Report(issues, village.Line, "start_items", $"아이템 '{ic.Item}' 가 items.csv 에 없다");
                    continue;
                }
                for (int i = 0; i < ic.Count; i++)
                {
                    if (!board.TryFindNearestEmpty(origin, out var cell))
                    {
                        Report(issues, village.Line, "start_items", $"'{ic.Item}' 를 놓을 빈칸이 없다");
                        break;
                    }
                    board.TryPlace(BoardPiece.CreateItem(ic.Item), cell);
                }
            }
        }

        private static void Report(List<DataIssue> issues, int line, string column, string message)
        {
            var issue = new DataIssue(IssueSeverity.Error, GameDatabase.VillagesTable, line, column, message);
            if (issues != null) issues.Add(issue);
            else Debug.LogWarning(issue.ToString());
        }
    }
}
