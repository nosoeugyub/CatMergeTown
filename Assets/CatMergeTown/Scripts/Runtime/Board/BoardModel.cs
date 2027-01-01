using System;
using System.Collections.Generic;
using CatMergeTown.Data;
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

        /// <summary>같은 체인·단계 아이템 위에 놓아 두 조각이 사라지고 놓은 칸에 다음 단계 1개가 생겼다 (M2).
        /// 이종머지 레시피 짝이면 특제품 1개 (12-09, MergeEvent.IsCross).</summary>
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

        /// <summary>12-05 잠긴 칸 레벨디자인: 봉인 아이템 칸 (index → 열쇠 아이템). 없으면 안개 칸.</summary>
        private readonly Dictionary<int, ItemRef> _keys = new Dictionary<int, ItemRef>();

        /// <summary>12-09 마을 10 짙은 안개 칸 (index). 옆 머지 1번 → 옅은 안개(보통 안개 칸), 2번 → 열림.</summary>
        private readonly HashSet<int> _thick = new HashSet<int>();

        /// <summary>12-10 구역 잠금 칸 (index → 구역 ID). 옆 머지로는 안 열리고 UnlockZone 으로만 구역째 열린다.</summary>
        private readonly Dictionary<int, string> _zones = new Dictionary<int, string>();

        /// <summary>
        /// 12-10 안개 칸 속 아이템 (가십하버식 상자 칸, start_board.csv fog_items). 칸이 열리면 그 아이템이 나온다.
        /// sealedOnReveal 이면 묶인 채(봉인 아이템 칸) 나와 같은 아이템을 머지해야 풀린다 (상자 → 거미줄 2단) —
        /// 봇 실험에서 보드가 막혀 지금 데이터에는 쓰지 않는다 (QA/레퍼런스_가십하버_시작보드비교.md 3-1).
        /// </summary>
        private readonly Dictionary<int, (ItemRef item, bool sealedOnReveal)> _hidden = new Dictionary<int, (ItemRef, bool)>();
        private int _nextId = 1;

        /// <summary>칸 내용이 바뀌면 호출된다 (뷰 갱신용).</summary>
        public event Action Changed;

        /// <summary>머지 성공 (M2). Changed 보다 먼저 호출된다 — 연출·로그 연결용.</summary>
        public event Action<MergeEvent> Merged;

        /// <summary>잠긴 칸이 열렸다 (머지 옆 칸). Changed 보다 먼저 호출된다.</summary>
        public event Action<Vector2Int> CellUnlocked;

        /// <summary>짙은 안개 칸이 옆 머지로 옅어졌다 (아직 잠김, 한 번 더 머지하면 열린다). Changed 보다 먼저 호출된다.</summary>
        public event Action<Vector2Int> FogThinned;

        /// <summary>구역 잠금이 구역째 열렸다 (구역 ID, 열린 칸). 칸마다 CellUnlocked 가 먼저 불리고, Changed 보다 먼저 호출된다.</summary>
        public event Action<string, IReadOnlyList<Vector2Int>> ZoneUnlocked;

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

        /// <summary>짙은 안개 칸 (12-09): 옆 칸 머지 두 번에 열린다.</summary>
        public bool IsThickFog(Vector2Int cell) => InBounds(cell) && _locked[Index(cell)] && _thick.Contains(Index(cell));

        /// <summary>짙은 안개 칸 (저장용).</summary>
        public IEnumerable<Vector2Int> ThickFogCells()
        {
            foreach (var c in AllCells())
                if (IsThickFog(c)) yield return c;
        }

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

        /// <summary>Find one real merge operation without changing the board. Prefer matching fragments and
        /// identical items, then visible sealed keys, then cross-recipes. Never suggest a bubble or max-tier merge.</summary>
        public bool TryFindMergePair(out Vector2Int from, out Vector2Int to,
            Predicate<BoardPiece> allowed = null, bool includeSealed = true, bool includeCross = true)
        {
            from = to = default;
            var pieces = new List<KeyValuePair<Vector2Int, BoardPiece>>();
            foreach (var entry in Pieces())
                if (!IsLocked(entry.Key) && (allowed == null || allowed(entry.Value))) pieces.Add(entry);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < pieces.Count; i++)
                    for (int j = i + 1; j < pieces.Count; j++)
                    {
                        var a = pieces[i]; var b = pieces[j];
                        bool matched = pass == 0
                            ? BoardPiece.AreMatchingFragments(a.Value, b.Value)
                            : a.Value.IsItem && b.Value.IsItem && a.Value.Item.Equals(b.Value.Item) &&
                              MergeRules != null && MergeRules.CanMerge(a.Value, b.Value, out _);
                        if (!matched) continue;
                        from = a.Key; to = b.Key; return true;
                    }
            if (MergeRules == null) return false;
            if (includeSealed)
                foreach (var a in pieces)
                {
                    if (!a.Value.IsItem || a.Value.IsBubble) continue;
                    foreach (var cell in LockedCells())
                        if (TryGetKey(cell, out var key) && a.Value.Item.Equals(key) &&
                            MergeRules.CanMerge(a.Value, BoardPiece.CreateItem(key), out _))
                        {
                            from = a.Key; to = cell; return true;
                        }
                }
            if (includeCross)
                for (int i = 0; i < pieces.Count; i++)
                    for (int j = i + 1; j < pieces.Count; j++)
                        if (MergeRules.CanMerge(pieces[i].Value, pieces[j].Value, out _))
                        {
                            from = pieces[i].Key; to = pieces[j].Key; return true;
                        }
            return false;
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

        /// <summary>
        /// 빈칸을 짙은 안개 칸으로 잠근다 (12-09 마을 10 기믹). 이미 보통 안개 칸이면 짙게 만든다 (저장 복원).
        /// 보드 밖·조각이 있는 칸·봉인 아이템 칸·이미 짙은 칸이면 false.
        /// </summary>
        public bool LockThick(Vector2Int cell)
        {
            if (!InBounds(cell) || _cells[Index(cell)] != null || _keys.ContainsKey(Index(cell)) || _zones.ContainsKey(Index(cell))) return false;
            int i = Index(cell);
            if (_locked[i] && _thick.Contains(i)) return false;
            _locked[i] = true;
            _thick.Add(i);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 봉인 아이템 칸으로 잠근다 (12-05): 칸 안에 회색 아이템이 보이고, 같은 아이템을 끌어다 놓아 머지하면 열린다
        /// (Travel Town·Merge Mansion 방식). 옆 칸 머지로는 열리지 않는다.
        /// </summary>
        public bool Seal(Vector2Int cell, ItemRef key)
        {
            if (!InBounds(cell) || _cells[Index(cell)] != null) return false;
            _locked[Index(cell)] = true;
            _zones.Remove(Index(cell));
            _keys[Index(cell)] = key;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 봉인 아이템 칸을 풀어 그 아이템을 그대로 놓는다 (12-10 가십하버식 묶인 재료: 마을을 떠나면 풀어 준다).
        /// 머지가 아니라 단계는 오르지 않고, 옆 안개도 열지 않는다. 봉인 칸이 아니면 false.
        /// </summary>
        public bool ReleaseSeal(Vector2Int cell)
        {
            if (!InBounds(cell) || !_keys.TryGetValue(Index(cell), out var key)) return false;
            int i = Index(cell);
            _keys.Remove(i);
            _locked[i] = false;
            var piece = BoardPiece.CreateItem(key);
            piece.Id = _nextId++;
            _cells[i] = piece;
            CellUnlocked?.Invoke(cell);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 12-10: 칸을 안개 칸으로 잠그고(이미 안개 칸이면 그대로) 안에 아이템을 숨긴다. 봉인·구역 칸·조각이 있는 칸이면 false.
        /// </summary>
        public bool Hide(Vector2Int cell, ItemRef item, bool sealedOnReveal = false)
        {
            if (!InBounds(cell)) return false;
            int i = Index(cell);
            if (_cells[i] != null || _keys.ContainsKey(i)) return false; // 12-11 5-5: 구역 칸에도 숨길 수 있다 (열리면 나옴)
            _locked[i] = true;
            _hidden[i] = (item, sealedOnReveal);
            Changed?.Invoke();
            return true;
        }

        /// <summary>12-10: 아직 열리지 않은 숨긴 아이템 수.</summary>
        /// <summary>안개 칸 속 아이템을 없앤다 (12-10, 디버그·테스트용). 없었으면 false.</summary>
        public bool Unhide(Vector2Int cell) => InBounds(cell) && _hidden.Remove(Index(cell));

        public int HiddenCount => _hidden.Count;

        /// <summary>안개 칸 속 아이템이면 그 아이템.</summary>
        public bool TryGetHidden(Vector2Int cell, out ItemRef item, out bool sealedOnReveal)
        {
            item = default;
            sealedOnReveal = false;
            if (!InBounds(cell) || !_hidden.TryGetValue(Index(cell), out var h)) return false;
            item = h.item;
            sealedOnReveal = h.sealedOnReveal;
            return true;
        }

        /// <summary>안개 칸 속 아이템 (저장용): 칸, 아이템, 묶인 채 나오는지.</summary>
        public IEnumerable<(Vector2Int cell, ItemRef item, bool sealedOnReveal)> HiddenCells()
        {
            foreach (var kv in _hidden)
                yield return (new Vector2Int(kv.Key % Width, kv.Key / Width), kv.Value.item, kv.Value.sealedOnReveal);
        }

        /// <summary>안개 칸이 열릴 때 숨긴 아이템을 꺼낸다. 묶인 채 나오면 칸은 봉인 칸으로 남는다 (true = 아직 잠김).</summary>
        private bool RevealHidden(int i)
        {
            if (!_hidden.TryGetValue(i, out var h)) return false;
            _hidden.Remove(i);
            if (h.sealedOnReveal)
            {
                _keys[i] = h.item;
                return true;
            }
            var piece = BoardPiece.CreateItem(h.item);
            piece.Id = _nextId++;
            _cells[i] = piece;
            return false;
        }

        /// <summary>봉인 아이템 칸이면 그 아이템.</summary>
        public bool TryGetKey(Vector2Int cell, out ItemRef key)
        {
            key = default;
            return InBounds(cell) && _locked[Index(cell)] && _keys.TryGetValue(Index(cell), out key);
        }

        /// <summary>봉인 아이템 칸 (저장용).</summary>
        public IEnumerable<KeyValuePair<Vector2Int, ItemRef>> SealedCells()
        {
            foreach (var kv in _keys)
                if (_locked[kv.Key]) yield return new KeyValuePair<Vector2Int, ItemRef>(new Vector2Int(kv.Key % Width, kv.Key / Width), kv.Value);
        }

        /// <summary>잠긴 칸을 연다. 잠겨 있지 않으면 false.</summary>
        public bool Unlock(Vector2Int cell)
        {
            if (!IsLocked(cell)) return false;
            _locked[Index(cell)] = false;
            _keys.Remove(Index(cell));
            _thick.Remove(Index(cell));
            _zones.Remove(Index(cell));
            if (_hidden.TryGetValue(Index(cell), out var h)) // 안개 칸 속 아이템은 바로 나온다 (묶임 없이)
            {
                _hidden.Remove(Index(cell));
                var piece = BoardPiece.CreateItem(h.item);
                piece.Id = _nextId++;
                _cells[Index(cell)] = piece;
            }
            CellUnlocked?.Invoke(cell);
            Changed?.Invoke();
            return true;
        }

        // ───────── 구역 잠금 (12-10 보드 공간 성장) ─────────

        /// <summary>
        /// 칸을 구역 잠금으로 만든다. 빈칸이면 잠그고, 이미 안개 칸이면 구역 칸으로 바꾼다 (옛 저장 이전).
        /// 보드 밖·조각이 있는 칸·봉인 아이템 칸이면 false.
        /// </summary>
        public bool LockZone(Vector2Int cell, string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId) || !InBounds(cell)) return false;
            int i = Index(cell);
            if (_cells[i] != null || _keys.ContainsKey(i)) return false;
            _locked[i] = true;
            _thick.Remove(i);
            _zones[i] = zoneId;
            Changed?.Invoke();
            return true;
        }

        /// <summary>구역 잠금 칸이면 그 구역 ID, 아니면 null.</summary>
        public string ZoneOf(Vector2Int cell) =>
            InBounds(cell) && _locked[Index(cell)] && _zones.TryGetValue(Index(cell), out var id) ? id : null;

        /// <summary>아직 잠긴 칸이 남은 구역인가.</summary>
        public bool IsZoneLocked(string zoneId)
        {
            foreach (var kv in _zones)
                if (kv.Value == zoneId && _locked[kv.Key]) return true;
            return false;
        }

        /// <summary>구역 잠금 칸 (저장용).</summary>
        public IEnumerable<KeyValuePair<Vector2Int, string>> ZoneCells()
        {
            foreach (var kv in _zones)
                if (_locked[kv.Key]) yield return new KeyValuePair<Vector2Int, string>(new Vector2Int(kv.Key % Width, kv.Key / Width), kv.Value);
        }

        /// <summary>구역을 통째로 연다 (섬 홈 건물을 고쳤을 때). 연 칸 목록 (이미 열렸거나 없는 구역이면 빈 목록).</summary>
        public List<Vector2Int> UnlockZone(string zoneId)
        {
            var opened = new List<Vector2Int>();
            if (string.IsNullOrEmpty(zoneId)) return opened;
            var indices = new List<int>();
            foreach (var kv in _zones)
                if (kv.Value == zoneId) indices.Add(kv.Key);
            indices.Sort();
            foreach (int i in indices)
            {
                _zones.Remove(i);
                if (!_locked[i]) continue;
                _locked[i] = false;
                if (_hidden.TryGetValue(i, out var h) && _cells[i] == null) // 12-11 5-5 구역 칸 속 아이템이 나온다
                {
                    _hidden.Remove(i);
                    var piece = BoardPiece.CreateItem(h.item);
                    piece.Id = _nextId++;
                    _cells[i] = piece;
                }
                opened.Add(new Vector2Int(i % Width, i / Width));
            }
            if (opened.Count == 0) return opened;
            foreach (var c in opened) CellUnlocked?.Invoke(c);
            ZoneUnlocked?.Invoke(zoneId, opened);
            Changed?.Invoke();
            return opened;
        }

        private static readonly Vector2Int[] Neighbors = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// <summary>봉인 칸이 열릴 때는 대각선까지 연다 (12-06: 모서리 칸 묶음이 한 번에 풀리게 — 맨 모서리 칸은 봉인 칸의 대각선).</summary>
        private static readonly Vector2Int[] Neighbors8 =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };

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
            if (piece == null || !InBounds(to) || from == to) return BoardMoveResult.Returned;
            if (IsLocked(to)) return DropOnSealed(from, to, piece);

            int fi = Index(from), ti = Index(to);
            var target = _cells[ti];

            // 12-10 생산기 조각 2개 → 생산기 (가십하버식 첫 생산기 조립). 옆 안개 칸도 머지처럼 열린다.
            if (BoardPiece.AreMatchingFragments(piece, target))
            {
                var gen = BoardPiece.CreateGenerator(piece.GenId);
                gen.Id = _nextId++;
                _cells[fi] = null;
                _cells[ti] = gen;
                var openedByAssembly = OpenFogAround(to, out var thinnedByAssembly);
                Merged?.Invoke(new MergeEvent(from, to, piece, target, gen));
                foreach (var n in openedByAssembly) CellUnlocked?.Invoke(n);
                foreach (var n in thinnedByAssembly) FogThinned?.Invoke(n);
                Changed?.Invoke();
                return BoardMoveResult.Merged;
            }

            if (target != null && MergeRules != null && MergeRules.CanMerge(piece, target, out var next))
            {
                var result = BoardPiece.CreateItem(next);
                result.Id = _nextId++;
                _cells[fi] = null;
                _cells[ti] = result;
                var opened = OpenFogAround(to, out var thinned);
                Merged?.Invoke(new MergeEvent(from, to, piece, target, result));
                foreach (var n in opened) CellUnlocked?.Invoke(n);
                foreach (var n in thinned) FogThinned?.Invoke(n);
                Changed?.Invoke();
                return BoardMoveResult.Merged;
            }

            _cells[ti] = piece;
            _cells[fi] = target;
            Changed?.Invoke();
            return target == null ? BoardMoveResult.Moved : BoardMoveResult.Swapped;
        }

        /// <summary>
        /// 머지한 칸 옆의 안개 칸을 연다 (봉인 아이템 칸은 같은 아이템 머지로만 열린다).
        /// 짙은 안개 칸(12-09)은 이번에는 열지 않고 옅게만 만든다 (thinned).
        /// </summary>
        private List<Vector2Int> OpenFogAround(Vector2Int at, out List<Vector2Int> thinned, bool diagonal = false)
        {
            var opened = new List<Vector2Int>();
            thinned = new List<Vector2Int>();
            foreach (var d in diagonal ? Neighbors8 : Neighbors)
            {
                var n = at + d;
                if (!IsLocked(n) || _keys.ContainsKey(Index(n)) || _zones.ContainsKey(Index(n))) continue; // 봉인·구역 칸은 옆 머지로 안 열림
                if (_thick.Remove(Index(n))) { thinned.Add(n); continue; }
                if (RevealHidden(Index(n))) { thinned.Add(n); continue; } // 12-10: 묶인 채 나옴 → 아직 잠김
                _locked[Index(n)] = false;
                opened.Add(n);
            }
            return opened;
        }

        /// <summary>봉인 아이템 칸에 같은 아이템을 놓으면 머지하며 칸이 열린다 (12-05). 아니면 Returned.</summary>
        private BoardMoveResult DropOnSealed(Vector2Int from, Vector2Int to, BoardPiece piece)
        {
            if (MergeRules == null || !TryGetKey(to, out var key)) return BoardMoveResult.Returned;
            if (!piece.IsItem || !piece.Item.Equals(key)) return BoardMoveResult.Returned; // 같은 아이템만 연다 (이종머지 짝으로는 안 열림)
            var sealedPiece = BoardPiece.CreateItem(key);
            if (!MergeRules.CanMerge(piece, sealedPiece, out var next)) return BoardMoveResult.Returned;
            var result = BoardPiece.CreateItem(next);
            result.Id = _nextId++;
            sealedPiece.Id = _nextId++;
            int ti = Index(to);
            _cells[Index(from)] = null;
            _locked[ti] = false;
            _keys.Remove(ti);
            _cells[ti] = result;
            var opened = OpenFogAround(to, out var thinned, diagonal: true);
            Merged?.Invoke(new MergeEvent(from, to, piece, sealedPiece, result));
            CellUnlocked?.Invoke(to);
            foreach (var n in opened) CellUnlocked?.Invoke(n);
            foreach (var n in thinned) FogThinned?.Invoke(n);
            Changed?.Invoke();
            return BoardMoveResult.Merged;
        }

        /// <summary>
        /// 보드 밖에 놓은 경우 등 좌표가 없을 때의 놓기. to == null 이면 Returned.
        /// </summary>
        public BoardMoveResult Drop(Vector2Int from, Vector2Int? to) =>
            to.HasValue ? Drop(from, to.Value) : BoardMoveResult.Returned;
    }
}
