using System.Collections.Generic;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 게임 처음 시작 보드를 만든다 (12-06 start_board.csv). 보드는 게임 전체에 1개이고 마을이 바뀌어도 이어진다 —
    /// 이 배치는 맨 처음 한 번만 쓴다.
    ///
    /// 배치 규칙
    /// 1. board_layout 의 "gen_id@x,y" → 그 칸 (좌표는 BoardModel 기준, y=0 이 맨 위 줄).
    /// 2. 좌표 없는 "gen_id" → 보드 가운데 칸 (Width/2, Height/2) 에서 가장 가까운 빈칸.
    /// 3. locked_gen_layout → 잠긴 생산기를 그 칸에 놓는다 (섬 홈 건물을 고치면 풀린다).
    /// 3-1. gen_pieces → 12-10 가십하버식: board_layout 생산기 대신 조각 2개를 놓는다 (둘을 머지하면 생산기).
    /// 4. start_items → 첫 생산기 칸에서 가장 가까운 빈칸부터 차례로 (생산기가 없으면 가운데 칸 기준). 잠긴 칸(안개·봉인·구역)을 다 정한 뒤 놓는다.
    /// 5. locked_cells → 안개 칸, fog_items → 안개 칸 속 아이템 (12-10), lock_keys → 봉인 아이템 칸 (12-05 A안 구석 상자형).
    /// 6. zone_cells → 구역 잠금 (12-10, 섬 홈 건물을 고치면 구역째 열림).
    /// 보드 크기는 GameConfig(board_w × board_h) 에서 읽는다.
    /// </summary>
    public static class BoardSetup
    {
        public static BoardModel CreateStartBoard(GameDatabase db, List<DataIssue> issues = null)
        {
            if (db == null) throw new System.ArgumentNullException(nameof(db));
            var size = db.BoardSize;
            if (size.x <= 0 || size.y <= 0)
            {
                Report(issues, 0, "board", $"보드 크기가 잘못됐다 ({size.x}×{size.y}). GameConfig 를 확인할 것");
                return null;
            }

            var start = db.StartBoard;
            var board = new BoardModel(size) { MergeRules = new MergeRules(db) };
            var anchor = Fill(board, db, start, issues);
            LockCells(board, start, issues);
            HideFogItems(board, db, start, issues);
            SealKeys(board, db, start, issues);
            LockZones(board, start, issues);
            HideZoneItems(board, db, start, issues); // 12-11 5-5
            PlaceStartItems(board, db, start, anchor, issues); // 12-10: 모든 잠금 뒤 (남은 빈칸에만)
            return board;
        }

        /// <summary>zone_items 아이템을 구역 칸 안에 숨긴다 (12-11 5-5). 숨긴 수.</summary>
        public static int HideZoneItems(BoardModel board, GameDatabase db, StartBoardRow start, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var z in start.ZoneItems)
            {
                var cell = new Vector2Int(z.X, z.Y);
                if (!db.HasChain(z.Item.ChainId)) continue; // 다음 마을 표가 아직 없음 (Drafts) → 건너뜀
                if (!db.HasItem(z.Item)) { Report(issues, start.Line, "zone_items", $"아이템 '{z.Item.ChainId}:{z.Item.Tier}' 가 items.csv 에 없다"); continue; }
                if (board.ZoneOf(cell) == null || !board.Hide(cell, z.Item)) { Report(issues, start.Line, "zone_items", $"'{z.X},{z.Y}' 는 구역 칸이 아니다"); continue; }
                n++;
            }
            return n;
        }

        /// <summary>zone_cells 칸을 구역 잠금으로 (12-10). 조각이 있는 칸·보드 밖은 건너뛴다. 잠근 칸 수.</summary>
        public static int LockZones(BoardModel board, StartBoardRow start, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var z in start.Zones)
                foreach (var cell in z.Cells)
                {
                    if (board.LockZone(cell, z.Id)) n++;
                    else Report(issues, start.Line, "zone_cells", $"구역 {z.Id} 칸 '{cell.x},{cell.y}' 을 잠글 수 없다 (보드 밖이거나 조각이 있거나 봉인 칸)");
                }
            return n;
        }

        /// <summary>locked_cells 칸을 안개 칸으로 잠근다 (12-05). 조각이 있는 칸·보드 밖은 건너뛴다. 잠근 수.</summary>
        public static int LockCells(BoardModel board, StartBoardRow start, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var cell in start.LockedCells)
            {
                if (board.Lock(cell)) n++;
                else Report(issues, start.Line, "locked_cells", $"'{cell.x},{cell.y}' 칸을 잠글 수 없다 (보드 밖이거나 조각이 있거나 겹친다)");
            }
            return n;
        }

        /// <summary>fog_items 아이템을 안개 칸 안에 숨긴다 (12-10). 안개 칸이 아니거나 없는 아이템은 건너뛴다. 숨긴 수.</summary>
        public static int HideFogItems(BoardModel board, GameDatabase db, StartBoardRow start, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var f in start.FogItems)
            {
                var cell = new Vector2Int(f.X, f.Y);
                bool reward = BoardRewards.IsReward(f.Item); // 12-10 코인·에너지 수집 조각
                if (!reward && !db.HasItem(f.Item)) { Report(issues, start.Line, "fog_items", $"아이템 '{f.Item.ChainId}:{f.Item.Tier}' 가 items.csv 에 없다"); continue; }
                bool bound = !reward && start.FogBound.Contains(cell);
                if (!board.IsLocked(cell) || !board.Hide(cell, f.Item, bound)) { Report(issues, start.Line, "fog_items", $"'{f.X},{f.Y}' 는 안개 칸이 아니다"); continue; }
                n++;
            }
            return n;
        }

        /// <summary>lock_keys 칸을 봉인 아이템 칸으로 (12-05). 조각이 있는 칸·보드 밖·없는 아이템은 건너뛴다. 봉인한 수.</summary>
        public static int SealKeys(BoardModel board, GameDatabase db, StartBoardRow start, List<DataIssue> issues = null)
        {
            int n = 0;
            foreach (var k in start.LockKeys)
            {
                var cell = new Vector2Int(k.X, k.Y);
                if (!db.HasItem(k.Item)) { Report(issues, start.Line, "lock_keys", $"아이템 '{k.Item.ChainId}:{k.Item.Tier}' 가 items.csv 에 없다"); continue; }
                if (!board.InBounds(cell) || board.Get(cell) != null) { Report(issues, start.Line, "lock_keys", $"'{k.X},{k.Y}' 칸을 봉인할 수 없다 (보드 밖이거나 조각이 있다)"); continue; }
                if (board.Seal(cell, k.Item)) n++;
            }
            return n;
        }

        /// <summary>보드의 생산기 조각을 모두 짝지어 조립한다 (12-10, 디버그·테스트용). 조립한 생산기 수.</summary>
        public static int AssembleAllPieces(BoardModel board)
        {
            int n = 0;
            bool again = true;
            while (again)
            {
                again = false;
                var pieces = new List<KeyValuePair<Vector2Int, BoardPiece>>();
                foreach (var p in board.Pieces()) if (p.Value.IsFragment) pieces.Add(p);
                for (int i = 0; i < pieces.Count && !again; i++)
                    for (int j = i + 1; j < pieces.Count && !again; j++)
                        if (BoardPiece.AreMatchingFragments(pieces[i].Value, pieces[j].Value)
                            && board.Drop(pieces[j].Key, pieces[i].Key) == BoardMoveResult.Merged)
                        {
                            n++;
                            again = true;
                        }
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

        /// <summary>start_board.csv 에 정한 생산기 자리 (board_layout·locked_gen_layout·gen_spots, 없으면 null).</summary>
        public static Vector2Int? LayoutCell(GameDatabase db, string genId) => db?.StartBoard?.CellOf(genId);

        private static Vector2Int Fill(BoardModel board, GameDatabase db, StartBoardRow start, List<DataIssue> issues)
        {
            Vector2Int? anchor = null;

            // 1) 좌표 지정 생산기 먼저 → 2) 좌표 없는 생산기
            foreach (bool positioned in new[] { true, false })
            {
                foreach (var p in start.BoardLayout)
                {
                    if (p.HasPosition != positioned) continue;
                    if (db.GetGenerator(p.GenId) == null)
                    {
                        Report(issues, start.Line, "board_layout", $"생산기 '{p.GenId}' 가 generators.csv 에 없다");
                        continue;
                    }

                    Vector2Int cell;
                    if (positioned)
                    {
                        cell = new Vector2Int(p.X, p.Y);
                        if (!board.IsEmpty(cell))
                        {
                            Report(issues, start.Line, "board_layout",
                                board.InBounds(cell)
                                    ? $"'{p.GenId}@{p.X},{p.Y}' 칸이 이미 차 있다"
                                    : $"'{p.GenId}@{p.X},{p.Y}' 는 보드({board.Width}×{board.Height}) 밖이다");
                            continue;
                        }
                    }
                    else if (!board.TryFindNearestEmpty(CenterCell(board), out cell))
                    {
                        Report(issues, start.Line, "board_layout", $"'{p.GenId}' 를 놓을 빈칸이 없다");
                        continue;
                    }

                    if (start.StartsAsPieces(p.GenId))
                    {
                        // 12-10: 생산기 대신 조각 2개 (gen_pieces 자리)
                        foreach (var gp in start.GenPieces)
                        {
                            if (gp.GenId != p.GenId) continue;
                            var pc = new Vector2Int(gp.X, gp.Y);
                            if (!board.IsEmpty(pc)) { Report(issues, start.Line, "gen_pieces", $"'{gp.GenId}@{gp.X},{gp.Y}' 칸이 보드 밖이거나 차 있다"); continue; }
                            board.TryPlace(BoardPiece.CreateGeneratorFragment(gp.GenId), pc);
                            if (!anchor.HasValue) anchor = pc;
                        }
                        continue;
                    }
                    board.TryPlace(BoardPiece.CreateGenerator(p.GenId), cell);
                    if (!anchor.HasValue) anchor = cell;
                }
            }

            // 12-05: 잠긴 생산기도 정한 자리에 처음부터 놓는다 (집 건물을 고치면 그 자리에서 풀린다)
            foreach (var p in start.LockedGenLayout)
            {
                var cell = new Vector2Int(p.X, p.Y);
                if (db.GetGenerator(p.GenId) == null) Report(issues, start.Line, "locked_gen_layout", $"생산기 '{p.GenId}' 가 generators.csv 에 없다");
                else if (!board.IsEmpty(cell))
                    Report(issues, start.Line, "locked_gen_layout", board.InBounds(cell)
                        ? $"'{p.GenId}@{p.X},{p.Y}' 칸이 이미 차 있다"
                        : $"'{p.GenId}@{p.X},{p.Y}' 는 보드({board.Width}×{board.Height}) 밖이다");
                else board.TryPlace(BoardPiece.CreateGenerator(p.GenId), cell);
            }

            return anchor ?? CenterCell(board);
        }

        /// <summary>start_items 를 기준 칸에서 가장 가까운 빈칸부터 놓는다 (12-10: 안개 칸을 잠근 뒤 — 잠긴 칸에는 놓지 않는다).</summary>
        private static void PlaceStartItems(BoardModel board, GameDatabase db, StartBoardRow start, Vector2Int origin, List<DataIssue> issues)
        {
            foreach (var ic in start.StartItems)
            {
                if (!db.HasItem(ic.Item))
                {
                    Report(issues, start.Line, "start_items", $"아이템 '{ic.Item}' 가 items.csv 에 없다");
                    continue;
                }
                for (int i = 0; i < ic.Count; i++)
                {
                    if (!board.TryFindNearestEmpty(origin, out var cell))
                    {
                        Report(issues, start.Line, "start_items", $"'{ic.Item}' 를 놓을 빈칸이 없다");
                        break;
                    }
                    board.TryPlace(BoardPiece.CreateItem(ic.Item), cell);
                }
            }
        }

        private static void Report(List<DataIssue> issues, int line, string column, string message)
        {
            var issue = new DataIssue(IssueSeverity.Error, GameDatabase.StartBoardTable, line, column, message);
            if (issues != null) issues.Add(issue);
            else Debug.LogWarning(issue.ToString());
        }
    }
}
