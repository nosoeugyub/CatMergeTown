using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>드래그 놓기 결과 (M1).</summary>
    public enum BoardMoveResult
    {
        /// <summary>빈칸으로 옮겼다.</summary>
        Moved,

        /// <summary>다른 조각 위에 놓아 두 조각의 자리를 바꿨다.</summary>
        Swapped,

        /// <summary>보드 밖·같은 칸·빈 칸에서 시작 등으로 아무것도 바뀌지 않았다 (원래 칸으로 돌아간다).</summary>
        Returned,

        /// <summary>같은 체인·단계 아이템 위에 놓아 두 조각이 사라지고 놓은 칸에 다음 단계 1개가 생겼다 (M2).</summary>
        Merged,
    }

    /// <summary>
    /// 머지 보드(M1) 칸 상태 모델. 순수 C# 이라 EditMode 테스트로 확인한다.
    /// 좌표: x = 0(왼쪽) ~ Width-1, y = 0(맨 위 줄) ~ Height-1.
    /// 칸 상태 = 비었음 / 조각 있음 / 잠김 (12-04 T-112). 잠긴 칸에는 놓거나 옮길 수 없고, 바로 옆(상하좌우) 칸에서 머지하면 열린다.
    /// </summary>
    public sealed class BoardModel
    {
        public int Width { get; }
        public int Height { get; }
        public int CellCount => Width * Height;

        private readonly BoardPiece[] _cells;
        private readonly bool[] _locked;
        private int _nextId = 1;

        /// <summary>칸 내용이 바뀌면 호출된다 (뷰 갱신용).</summary>
        public event Action Changed;

        /// <summary>머지 성공 (M2). Changed 보다 먼저 호출된다 — 연출·로그·증강 효과 연결용.</summary>
        public event Action<MergeEvent> Merged;

        /// <summary>잠긴 칸이 열렸다 (머지 옆 칸). Changed 보다 먼저 호출된다.</summary>
        public event Action<Vector2Int> CellUnlocked;

        /// <summary>머지 판정. null 이면 머지하지 않고 M1 이동·자리 바꾸기만 한다.</summary>
        public MergeRules MergeRules { get; set; }

        public BoardModel(int width, int height)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width), $"보드 크기가 잘못됐다: {width}×{height}");
            Width = width;
            Height = height;
            _cells = new BoardPiece[width * height];
            _locked = new bool[width * height];
        }

        public BoardModel(Vector2Int size) : this(size.x, size.y) { }

        // ───────── 조회 ─────────

        public bool InBounds(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < Width && cell.y < Height;

        private int Index(Vector2Int cell) => cell.y * Width + cell.x;

        public BoardPiece Get(Vector2Int cell) => InBounds(cell) ? _cells[Index(cell)] : null;

        public bool IsEmpty(Vector2Int cell) => InBounds(cell) && !_locked[Index(cell)] && _cells[Index(cell)] == null;

        public bool IsLocked(Vector2Int cell) => InBounds(cell) && _locked[Index(cell)];

        public int LockedCount
        {
            get
            {
                int n = 0;
                foreach (bool l in _locked) if (l) n++;
                return n;
            }
        }

        public IEnumerable<Vector2Int> LockedCells()
        {
            foreach (var c in AllCells())
                if (_locked[Index(c)]) yield return c;
        }

        public int EmptyCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _cells.Length; i++) if (_cells[i] == null && !_locked[i]) n++;
                return n;
            }
        }

        public bool HasEmptyCell => EmptyCount > 0;

        /// <summary>조각이 놓인 칸. 보드에 없으면 false.</summary>
        public bool TryFind(BoardPiece piece, out Vector2Int cell)
        {
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i] == piece && piece != null)
                {
                    cell = new Vector2Int(i % Width, i / Width);
                    return true;
                }
            }
            cell = default;
            return false;
        }

        /// <summary>(칸, 조각) 목록. 위 줄부터 왼쪽→오른쪽 순.</summary>
        public IEnumerable<KeyValuePair<Vector2Int, BoardPiece>> Pieces()
        {
            for (int i = 0; i < _cells.Length; i++)
                if (_cells[i] != null)
                    yield return new KeyValuePair<Vector2Int, BoardPiece>(new Vector2Int(i % Width, i / Width), _cells[i]);
        }

        public IEnumerable<Vector2Int> AllCells()
        {
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    yield return new Vector2Int(x, y);
        }

        /// <summary>
        /// origin 에서 가장 가까운 빈칸 (M3 "생산기 근처 빈칸(가장 가까운 칸)" 과 시작 배치에 쓴다).
        /// 거리 = 맨해튼 거리, 같으면 위 줄 → 왼쪽 칸 순. origin 자신이 비었으면 origin.
        /// </summary>
        public bool TryFindNearestEmpty(Vector2Int origin, out Vector2Int cell)
        {
            cell = default;
            int best = int.MaxValue;
            bool found = false;
            foreach (var c in AllCells())
            {
                if (!IsEmpty(c)) continue;
                int d = Mathf.Abs(c.x - origin.x) + Mathf.Abs(c.y - origin.y);
                if (d < best)
                {
                    best = d;
                    cell = c;
                    found = true;
                }
            }
            return found;
        }

        // ───────── 변경 ─────────

        /// <summary>빈칸에 조각을 놓는다. 칸이 보드 밖이거나 차 있으면 false.</summary>
        public bool TryPlace(BoardPiece piece, Vector2Int cell)
        {
            if (piece == null) throw new ArgumentNullException(nameof(piece));
            if (!IsEmpty(cell)) return false;
            if (TryFind(piece, out _)) throw new InvalidOperationException($"{piece} 는 이미 보드에 있다");
            if (piece.Id == 0) piece.Id = _nextId++;
            _cells[Index(cell)] = piece;
            Changed?.Invoke();
            return true;
        }

        /// <summary>빈칸을 잠근다 (시작 배치·저장 복원). 보드 밖이거나 조각이 있으면 false.</summary>
        public bool Lock(Vector2Int cell)
        {
            if (!InBounds(cell) || _cells[Index(cell)] != null || _locked[Index(cell)]) return false;
            _locked[Index(cell)] = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>잠긴 칸을 연다. 잠겨 있지 않으면 false.</summary>
        public bool Unlock(Vector2Int cell)
        {
            if (!IsLocked(cell)) return false;
            _locked[Index(cell)] = false;
            CellUnlocked?.Invoke(cell);
            Changed?.Invoke();
            return true;
        }

        private static readonly Vector2Int[] Neighbors = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// <summary>칸의 조각을 빼낸다 (없으면 null).</summary>
        public BoardPiece Remove(Vector2Int cell)
        {
            var p = Get(cell);
            if (p == null) return null;
            _cells[Index(cell)] = null;
            Changed?.Invoke();
            return p;
        }

        /// <summary>
        /// 드래그 놓기 (M1). from 의 조각을 to 에 놓는다.
        /// - to 가 빈칸 → 이동 (Moved)
        /// - to 에 다른 조각 → 두 조각 자리 바꾸기 (Swapped)
        /// - to 가 보드 밖 / from == to / from 이 비었음 → 변화 없음 (Returned, 원래 칸으로 돌아간다)
        /// - to 에 같은 체인·단계 아이템 (MergeRules 가 있을 때) → 머지 (Merged, M2)
        /// </summary>
        public BoardMoveResult Drop(Vector2Int from, Vector2Int to)
        {
            var piece = Get(from);
            if (piece == null || !InBounds(to) || from == to || IsLocked(to)) return BoardMoveResult.Returned;

            int fi = Index(from), ti = Index(to);
            var target = _cells[ti];

            if (target != null && MergeRules != null && MergeRules.CanMerge(piece, target, out var next))
            {
                var result = BoardPiece.CreateItem(MergeRules.RollResult(next)); // merge_luck (M7)
                result.Id = _nextId++;
                _cells[fi] = null;
                _cells[ti] = result;
                var opened = new List<Vector2Int>();
                foreach (var d in Neighbors)
                {
                    var n = to + d;
                    if (!IsLocked(n)) continue;
                    _locked[Index(n)] = false;
                    opened.Add(n);
                }
                Merged?.Invoke(new MergeEvent(from, to, piece, target, result));
                foreach (var n in opened) CellUnlocked?.Invoke(n);
                Changed?.Invoke();
                return BoardMoveResult.Merged;
            }

            _cells[ti] = piece;
            _cells[fi] = target;
            Changed?.Invoke();
            return target == null ? BoardMoveResult.Moved : BoardMoveResult.Swapped;
        }

        /// <summary>
        /// 보드 밖에 놓은 경우 등 좌표가 없을 때의 놓기. to == null 이면 Returned.
        /// </summary>
        public BoardMoveResult Drop(Vector2Int from, Vector2Int? to) =>
            to.HasValue ? Drop(from, to.Value) : BoardMoveResult.Returned;
    }
}
