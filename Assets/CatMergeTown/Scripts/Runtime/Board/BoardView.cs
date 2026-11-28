using System.Collections.Generic;
using CatMergeTown.Data;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 머지 보드 화면 (M1). 이 RectTransform 영역 안에 칸 배경과 조각(생산기·아이템)을 런타임에 만든다.
    /// 시작 시 dataSource + villageId 로 BoardSetup 을 실행해 시작 배치를 만든다.
    /// 드래그 놓기 판정은 BoardModel.Drop 에 맡긴다 (빈칸 → 이동, 같은 체인·단계 아이템 위 → 머지(M2), 다른 조각 위 → 자리 바꾸기, 보드 밖 → 원래 칸).
    /// 아트(T-038 보드 UI, T-029~031 아이콘)가 연결되기 전까지는 색 칸 + 이름 글자로 표시한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class BoardView : MonoBehaviour
    {
        public const string CellsRootName = "Cells";
        public const string PiecesRootName = "Pieces";

        [SerializeField] private GameDataSource dataSource;

        [Tooltip("시작할 마을 ID (villages.csv village_id). 마을 흐름(로비) 작업 전까지 임시로 여기서 정한다.")]
        [SerializeField] private string villageId = "V01";

        [Header("임시 표시 (아트 연결 전)")]
        [SerializeField] private Color cellColorA = new Color(0.93f, 0.88f, 0.78f);
        [SerializeField] private Color cellColorB = new Color(0.88f, 0.82f, 0.70f);
        [SerializeField] private Color generatorColor = new Color(0.55f, 0.75f, 0.95f);
        [SerializeField] private Color itemColor = new Color(1f, 0.97f, 0.90f);
        [Range(0.5f, 1f)] [SerializeField] private float pieceScale = 0.86f;

        private RectTransform _rect;
        private RectTransform _cellsRoot;
        private RectTransform _piecesRoot;
        private readonly List<Image> _cellImages = new List<Image>();
        private readonly Dictionary<int, BoardPieceView> _pieceViews = new Dictionary<int, BoardPieceView>();
        private Font _font;

        public BoardModel Model { get; private set; }
        public GameDatabase Database { get; private set; }

        /// <summary>머지 성공 (M2). 연출(머지 팝·효과음)·증강 효과가 여기에 연결한다.</summary>
        public event System.Action<MergeEvent> Merged;

        [Tooltip("머지 성공을 콘솔에 기록한다")]
        [SerializeField] private bool logMerges = true;

        public GameDataSource DataSource
        {
            get => dataSource;
            set => dataSource = value;
        }

        public string VillageId
        {
            get => villageId;
            set => villageId = value;
        }

        public RectTransform BoardRect => _rect != null ? _rect : (_rect = (RectTransform)transform);
        public BoardGridLayout Layout => Model == null ? default : new BoardGridLayout(BoardRect.rect.size, Model.Width, Model.Height);

        public IReadOnlyList<Image> CellImages => _cellImages;
        public IReadOnlyDictionary<int, BoardPieceView> PieceViews => _pieceViews;

        private void Start()
        {
            if (Model != null) return;
            if (dataSource == null)
            {
                Debug.LogError("[CatMergeTown] BoardView 에 GameDataSource 가 연결되지 않았다");
                return;
            }
            var db = GameDatabase.Load(dataSource);
            foreach (var issue in db.LoadIssues) Debug.LogWarning(issue.ToString());
            StartVillage(db, villageId);
        }

        /// <summary>마을 시작 배치로 보드를 새로 만든다.</summary>
        public void StartVillage(GameDatabase db, string village)
        {
            var issues = new List<DataIssue>();
            var model = BoardSetup.CreateForVillage(db, village, issues);
            foreach (var issue in issues) Debug.LogWarning(issue.ToString());
            villageId = village;
            Bind(db, model);
        }

        /// <summary>모델을 연결하고 칸·조각 표시를 다시 만든다.</summary>
        public void Bind(GameDatabase db, BoardModel model)
        {
            if (Model != null)
            {
                Model.Changed -= Refresh;
                Model.Merged -= OnModelMerged;
            }
            Database = db;
            Model = model;
            if (Model != null && Model.MergeRules == null && db != null) Model.MergeRules = new MergeRules(db);
            BuildCells();
            ClearPieces();
            if (Model != null)
            {
                Model.Changed += Refresh;
                Model.Merged += OnModelMerged;
            }
            Refresh();
        }

        private void OnDestroy()
        {
            if (Model == null) return;
            Model.Changed -= Refresh;
            Model.Merged -= OnModelMerged;
        }

        private void OnModelMerged(MergeEvent e)
        {
            if (logMerges) Debug.Log($"[CatMergeTown] {e}");
            Merged?.Invoke(e);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (Model != null && _cellsRoot != null) Relayout();
        }

        // ───────── 드래그 (BoardPieceView 가 부른다) ─────────

        /// <summary>화면 좌표 → 보드 로컬 좌표(가운데 원점).</summary>
        public bool ScreenToBoardLocal(Vector2 screen, Camera cam, out Vector2 local)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(BoardRect, screen, cam, out var pivotLocal))
            {
                local = default;
                return false;
            }
            local = pivotLocal - BoardRect.rect.center;
            return true;
        }

        /// <summary>
        /// 조각을 보드 로컬 좌표(가운데 원점)에 놓는다. localPoint == null 이면 보드 밖.
        /// 결과와 상관없이 모든 조각을 칸 위치로 다시 맞춘다 (Returned 이면 원래 칸으로 돌아감).
        /// </summary>
        public BoardMoveResult DropPiece(BoardPiece piece, Vector2? localPoint)
        {
            var result = BoardMoveResult.Returned;
            if (Model != null && piece != null && Model.TryFind(piece, out var from))
            {
                Vector2Int? to = localPoint.HasValue ? Layout.CellAt(localPoint.Value) : null;
                result = Model.Drop(from, to);
            }
            Refresh();
            return result;
        }

        /// <summary>드래그 중인 조각 표시를 맨 위로 올린다.</summary>
        internal void BringToFront(BoardPieceView view) => view.transform.SetAsLastSibling();

        // ───────── 표시 ─────────

        private RectTransform EnsureChildRoot(ref RectTransform root, string name)
        {
            if (root != null) return root;
            var existing = transform.Find(name);
            if (existing != null) root = (RectTransform)existing;
            else
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = gameObject.layer;
                root = go.GetComponent<RectTransform>();
                root.SetParent(transform, false);
            }
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero; // 앵커 0.5 = 보드 영역 가운데
            root.sizeDelta = Vector2.zero;
            return root;
        }

        private void BuildCells()
        {
            EnsureChildRoot(ref _cellsRoot, CellsRootName);
            EnsureChildRoot(ref _piecesRoot, PiecesRootName);
            _piecesRoot.SetAsLastSibling();

            foreach (var img in _cellImages)
                if (img != null) DestroySafe(img.gameObject);
            _cellImages.Clear();
            if (Model == null) return;

            foreach (var cell in Model.AllCells())
            {
                var go = new GameObject($"Cell_{cell.x}_{cell.y}", typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(_cellsRoot, false);
                var img = go.GetComponent<Image>();
                img.color = (cell.x + cell.y) % 2 == 0 ? cellColorA : cellColorB;
                img.raycastTarget = false;
                _cellImages.Add(img);
            }
            Relayout();
        }

        private void ClearPieces()
        {
            foreach (var v in _pieceViews.Values)
                if (v != null) DestroySafe(v.gameObject);
            _pieceViews.Clear();
        }

        private void Relayout()
        {
            if (Model == null) return;
            var layout = Layout;
            int i = 0;
            foreach (var cell in Model.AllCells())
            {
                if (i >= _cellImages.Count) break;
                var rt = _cellImages[i++].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(layout.CellSize, layout.CellSize);
                rt.anchoredPosition = layout.CellCenter(cell);
            }
            Refresh();
        }

        /// <summary>모델 상태대로 조각 표시를 만들거나 지우고 칸 위치에 맞춘다.</summary>
        public void Refresh()
        {
            if (Model == null || _piecesRoot == null) return;
            var layout = Layout;
            var alive = new HashSet<int>();

            foreach (var pair in Model.Pieces())
            {
                var piece = pair.Value;
                alive.Add(piece.Id);
                if (!_pieceViews.TryGetValue(piece.Id, out var view) || view == null)
                {
                    view = CreatePieceView(piece);
                    _pieceViews[piece.Id] = view;
                }
                if (view.IsDragging) continue;
                var rt = (RectTransform)view.transform;
                rt.sizeDelta = Vector2.one * (layout.CellSize * pieceScale);
                rt.anchoredPosition = layout.CellCenter(pair.Key);
            }

            var dead = new List<int>();
            foreach (var kv in _pieceViews)
                if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                if (_pieceViews[id] != null) DestroySafe(_pieceViews[id].gameObject);
                _pieceViews.Remove(id);
            }
        }

        private BoardPieceView CreatePieceView(BoardPiece piece)
        {
            var go = new GameObject($"Piece_{piece.Id}_{piece}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.layer = gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(_piecesRoot, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

            var img = go.GetComponent<Image>();
            img.color = piece.IsGenerator ? generatorColor : itemColor;
            var sprite = LoadSprite(piece);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.color = Color.white;
                img.preserveAspect = true;
            }
            else
            {
                AddLabel(rt, DisplayName(piece));
            }

            var view = go.AddComponent<BoardPieceView>();
            view.Init(this, piece);
            return view;
        }

        private string DisplayName(BoardPiece piece)
        {
            if (piece.IsGenerator)
            {
                var g = Database?.GetGenerator(piece.GenId);
                return g != null && !string.IsNullOrEmpty(g.Name) ? g.Name : piece.GenId;
            }
            if (Database != null && Database.TryGetItem(piece.Item, out var row) && !string.IsNullOrEmpty(row.Name))
                return $"{row.Name}\n{piece.Item.Tier}";
            return piece.Item.ToString();
        }

        /// <summary>items.csv sprite 칸 = Resources 경로. 비었거나 없으면 null (글자로 표시).</summary>
        private Sprite LoadSprite(BoardPiece piece)
        {
            if (piece.IsGenerator || Database == null) return null;
            if (!Database.TryGetItem(piece.Item, out var row) || string.IsNullOrEmpty(row.Sprite)) return null;
            return Resources.Load<Sprite>(row.Sprite);
        }

        private void AddLabel(RectTransform parent, string text)
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.layer = gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.GetComponent<Text>();
            t.font = _font;
            t.text = text;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.black;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8;
            t.resizeTextMaxSize = 40;
            t.raycastTarget = false;
        }

        private static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
