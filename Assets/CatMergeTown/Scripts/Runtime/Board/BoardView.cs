using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.UI;
using TMPro;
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

        /// <summary>잠긴 칸 색 (12-04 T-112). 옆 칸에서 머지하면 열린다.</summary>
        [SerializeField] private Color lockedCellColor = new Color(0.45f, 0.36f, 0.27f);
        [SerializeField] private Color sealedCellColor = new Color(0.58f, 0.5f, 0.42f);
        [Tooltip("12-10 구역 잠금 칸 색 (섬 홈 건물을 고치면 열림). 공통 '공사 중' 덮개 그림이 생기기 전 임시")]
        // 12-11 아트: 짙은 회색 칸이 보드에서 혼자 무거웠다 → 보드 칸보다 한 단계 어두운 따뜻한 모래색 (망치 배지가 '공사 중' 뜻)
        [SerializeField] private Color zoneCellColor = new Color(0.70f, 0.62f, 0.52f);
        /// <summary>12-09 짙은 안개 칸 (마을 10): 덮개 그림·잠긴 칸 색을 이만큼 더 어둡게 (옆 머지 한 번이면 보통 잠긴 칸 색으로 돌아온다).</summary>
        [SerializeField] private Color thickFogTint = new Color(0.62f, 0.6f, 0.66f);
        public const string ThickObjectName = "Thick";

        /// <summary>구역 잠금 칸 안내 글자 오브젝트 이름 (12-10).</summary>
        public const string ZoneObjectName = "Zone";
        [SerializeField] private Color sealedIconTint = new Color(0.62f, 0.6f, 0.58f, 0.7f);

        /// <summary>봉인 아이템 칸의 회색 아이템 그림 오브젝트 이름 (12-05).</summary>
        public const string SealObjectName = "Seal";

        /// <summary>
        /// 12-10 남은작업 4-6d: 안개 칸 속에 아이템이 있으면 덮개 위에 그 아이템의 어두운 실루엣을 비춘다 (빈 안개 칸은 그대로).
        /// 가십하버처럼 "열면 뭐가 나오는지" 보여서 옆에서 머지할 이유가 생긴다. 덮개 그림 두 종류가 오기 전 임시.
        /// </summary>
        public const string FogHintObjectName = "FogHint";
        public static readonly Color FogHintTint = new Color(0.12f, 0.1f, 0.14f, 0.45f);

        /// <summary>
        /// 12-16 ART-P0 첫 보드 가독성: 안개 칸 중 "지금 옆에서 합치면 열리는 칸"(상하좌우에 열린 칸이 있음)은
        /// 오른쪽 위에 작은 반짝이 표시를 붙이고, 아직 손이 닿지 않는 안개 칸은 한 단계 어둡게 둔다 (색 + 모양 두 가지로 구분).
        /// </summary>
        public const string OpenableObjectName = "Openable";
        public static readonly Color FarFogTint = new Color(0.84f, 0.82f, 0.8f, 1f);

        /// <summary>상하좌우에 열린 칸이 있는 안개 칸 (봉인·구역 칸 제외) = 옆에서 합치면 열린다.</summary>
        public bool IsOpenableFog(Vector2Int cell)
        {
            if (Model == null || !Model.IsLocked(cell) || Model.TryGetKey(cell, out _) || Model.ZoneOf(cell) != null) return false;
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var n = cell + d;
                if (Model.InBounds(n) && !Model.IsLocked(n)) return true;
            }
            return false;
        }

        /// <summary>구역 칸 속 아이템은 덮개 위에 제 색으로 반쯤 비쳐 보인다 (12-11 5-5, 안개 칸은 검은 실루엣).</summary>
        public static readonly Color ZoneHintTint = new Color(1f, 1f, 1f, 0.42f); // 12-11: 0.55 는 거의 진하게 보였다 → "비쳐 보이게"

        /// <summary>
        /// 잠긴 칸 덮개 그림 주소. 보드는 게임 전체에 1개라 마을이 바뀌어도 같은 덮개를 쓴다 (12-12 마을별 덮개 삭제).
        /// 회색 아이템 칸 = seal (가운데가 비어 회색 아이템을 얹는다), 안개 칸 = fog. 그림이 없으면 단색 + "잠김".
        /// </summary>
        public static string CoverKey(bool sealedCell) => sealedCell ? "cover_board_village01_seal" : "cover_board_village01_fog";

        /// <summary>덮개 그림 찾기 (테스트가 바꿔 끼운다). 기본 = 미리 불러온 Addressables.</summary>
        public System.Func<string, Sprite> CoverLookup = key => string.IsNullOrEmpty(key) ? null : CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(key);

        /// <summary>잠긴 칸이 열렸다 (모델 CellUnlocked 를 그대로 알린다, 열림 효과용).</summary>
        public event System.Action<Vector2Int> CellUnlocked;

        private Sprite Cover(bool sealedCell) => CoverLookup?.Invoke(CoverKey(sealedCell));

        /// <summary>바둑판 칸 색. 마을과 상관없이 같다 (12-12 마을별 칸 색 삭제).</summary>
        public Color CellColor(Vector2Int cell) => (cell.x + cell.y) % 2 == 0 ? cellColorA : cellColorB;

        private void OnModelCellUnlocked(Vector2Int cell)
        {
            if (_pendingZoneReveal.ContainsKey(cell)) return; // 보드가 안 보일 때 열린 구역: 보드로 돌아올 때 효과를 낸다
            CellUnlocked?.Invoke(cell);
        }

        // ───── 구역 열림 연출 (12-10) ─────
        /// <summary>열렸지만 아직 플레이어에게 보여 주지 않은 구역 칸 → 구역 id (칸은 '공사 중' 모습으로 남는다).</summary>
        private readonly Dictionary<Vector2Int, string> _pendingZoneReveal = new Dictionary<Vector2Int, string>();

        /// <summary>구역 칸이 하나씩 걷히는 간격·팝 길이.</summary>
        public const float ZoneRevealStep = 0.12f;
        public const float ZoneRevealPop = 0.32f;

        /// <summary>구역 잠금 칸을 탭했다 (구역 id, 칸). 생산기 컨트롤러가 "부두를 고치면 열려요" 안내를 띄운다.</summary>
        public event System.Action<string, Vector2Int> ZoneCellTapped;

        /// <summary>구역 칸 탭: 칸이 살짝 튀고 진동 + <see cref="ZoneCellTapped"/>. 구역 칸이 아니면 false.</summary>
        public bool TapZoneCell(Vector2Int cell)
        {
            ResetMergeAssist();
            if (Model == null || !Model.InBounds(cell)) return false;
            string zone = Model.ZoneOf(cell);
            if (zone == null) _pendingZoneReveal.TryGetValue(cell, out zone);
            if (zone == null) return false;
            int index = cell.y * Model.Width + cell.x;
            if (index < _cellImages.Count && _cellImages[index] != null) UiTween.Punch(_cellImages[index].transform, 0.12f, 0.25f);
            CatMergeTown.UI.Haptics.Light();
            ZoneCellTapped?.Invoke(zone, cell);
            return true;
        }

        /// <summary>보여 줄 구역 열림이 남아 있다.</summary>
        public bool HasPendingZoneReveal => _pendingZoneReveal.Count > 0;

        /// <summary>
        /// 보드가 안 보일 때(섬 홈에서 건물 수리) 구역을 연다: 모델은 바로 열고, 칸은 '공사 중' 모습으로 두었다가
        /// <see cref="PlayPendingZoneReveal"/> 에서 걷히는 연출과 열림 효과를 낸다.
        /// </summary>
        public List<Vector2Int> UnlockZoneDeferred(string zoneId)
        {
            if (Model == null || string.IsNullOrEmpty(zoneId)) return new List<Vector2Int>();
            foreach (var pair in Model.ZoneCells())
                if (pair.Value == zoneId && Model.IsLocked(pair.Key)) _pendingZoneReveal[pair.Key] = zoneId;
            var opened = Model.UnlockZone(zoneId);
            // 모델이 못 연 칸(이미 열림 등)은 기다릴 것이 없다
            foreach (var cell in new List<Vector2Int>(_pendingZoneReveal.Keys))
                if (_pendingZoneReveal[cell] == zoneId && !opened.Contains(cell)) _pendingZoneReveal.Remove(cell);
            if (opened.Count > 0) RefreshCellColors();
            return opened;
        }

        /// <summary>
        /// 기다리던 구역 열림을 보여 준다: 칸마다 차례로 '공사 중'이 걷히며 칸이 통통 튀고 열림 효과(먼지·낙엽)가 난다.
        /// 보드로 돌아올 때 로비가 부른다. 보여 줄 것이 없으면 false.
        /// </summary>
        public bool PlayPendingZoneReveal()
        {
            if (Model == null || _pendingZoneReveal.Count == 0) return false;
            var cells = new List<Vector2Int>(_pendingZoneReveal.Keys);
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            _pendingZoneReveal.Clear();
            RefreshInternal(false); // 칸 색 + 구역 속에서 나온 아이템 보이기
            int order = 0;
            foreach (var cell in cells)
            {
                int index = cell.y * Model.Width + cell.x;
                if (index >= 0 && index < _cellImages.Count && _cellImages[index] != null)
                    UiTween.ScaleFromTo(_cellImages[index].transform, 0.55f, 1f, ZoneRevealPop, UiTween.OutBack, order * ZoneRevealStep);
                CellUnlocked?.Invoke(cell);
                order++;
            }
            CatMergeTown.UI.Haptics.Light();
            return true;
        }

        private void OnEnable()
        {
            ResetMergeAssist();
            if (Application.isPlaying && HasPendingZoneReveal) PlayPendingZoneReveal(); // 보드가 다시 켜질 때도 (로비가 보드를 끄는 경우)
        }

        private void OnDisable() => ResetMergeAssist();

        public Color LockedCellColor => lockedCellColor;
        [SerializeField] private Color generatorColor = new Color(0.55f, 0.75f, 0.95f);
        [SerializeField] private Color itemColor = new Color(1f, 0.97f, 0.90f);
        [Range(0.5f, 1f)] [SerializeField] private float pieceScale = DefaultPieceScale;

        /// <summary>조각 크기 = 칸 × 이 값 (기본값). 글자 넘침 테스트(T-052)가 조각 이름 칸 크기를 계산할 때 쓴다.</summary>
        public const float DefaultPieceScale = 0.86f;

        public float PieceScale => pieceScale;
        [SerializeField] private Color highlightColor = new Color(1f, 0.6f, 0.1f);

        private RectTransform _rect;
        private RectTransform _cellsRoot;
        private RectTransform _piecesRoot;
        private readonly List<Image> _cellImages = new List<Image>();
        private readonly Dictionary<int, BoardPieceView> _pieceViews = new Dictionary<int, BoardPieceView>();

        /// <summary>
        /// 쓰고 남은 조각 뷰 (12-10 풀링). 생산·머지·납품 때마다 GameObject 를 만들고 지우지 않고, 꺼 두었다가 다시 쓴다.
        /// 꺼진 뷰는 Pieces 루트 아래에 남는다 (PieceViews 에는 없음).
        /// </summary>
        private readonly List<PooledPiece> _piecePool = new List<PooledPiece>();

        private struct PooledPiece
        {
            public BoardPieceView View;
            public int Frame; // 돌려보낸 프레임 — 플레이 중에는 다음 프레임부터 다시 쓴다 (Destroy 예약된 UIEffect 가 끝까지 지워지도록)
        }

        /// <summary>테스트용: 풀에 쉬고 있는 조각 뷰 수.</summary>
        public int PooledPieceCount => _piecePool.Count;

        /// <summary>다시 쓸 수 있는 뷰를 풀에서 꺼낸다 (보드와 함께 지워진 뷰는 버림). 없으면 null.</summary>
        private BoardPieceView TakePooledPiece()
        {
            for (int i = _piecePool.Count - 1; i >= 0; i--)
            {
                var entry = _piecePool[i];
                if (entry.View == null) { _piecePool.RemoveAt(i); continue; }
                if (Application.isPlaying && entry.Frame >= Time.frameCount) continue;
                _piecePool.RemoveAt(i);
                return entry.View;
            }
            return null;
        }

        public BoardModel Model { get; private set; }
        public GameDatabase Database { get; private set; }

        /// <summary>조각을 탭했다 (드래그 아님). 생산기 탭(M3)은 BoardGeneratorController 가 처리한다.</summary>
        public event System.Action<BoardPiece> PieceTapped;

        /// <summary>머지 성공 (M2). 연출(머지 팝·효과음)이 여기에 연결한다.</summary>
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

        /// <summary>새 모델이 연결되면 호출된다 (이전 모델, 새 모델). 마을 시작·이동 때 다른 화면이 따라 바뀐다.</summary>
        public event System.Action<BoardModel, BoardModel> ModelBound;

        /// <summary>조각을 탭(드래그 없이 클릭)하면 호출된다 (M9 선택).</summary>
        public event System.Action<BoardPiece> PieceClicked;

        /// <summary>조각을 끌기 시작했다 (선택 표시를 끄는 조각으로 옮기는 데 쓴다 — 12-03 선택 효과 남는 버그).</summary>
        public event System.Action<BoardPiece> PieceDragStarted;

        /// <summary>
        /// 드래그를 놓을 때 보드보다 먼저 묻는다 (조각, 화면 좌표, 카메라). true 를 돌려주면 처리된 것으로 보고 보드 판정을 건너뛴다.
        /// 마을 인벤토리 칸 위에 놓기(M9)에 쓴다.
        /// </summary>
        public System.Func<BoardPiece, Vector2, Camera, bool> ExternalDropHandler { get; set; }

        /// <summary>선택 표시할 조각 (없으면 null).</summary>
        public BoardPiece Highlighted { get; private set; }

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

        /// <summary>
        /// 마을에 들어간다 (12-06: 보드는 게임 전체 1개). 이미 보드가 있으면 그대로 이어 쓰고 마을만 바꾼다
        /// (주문 등 마을 화면은 ModelBound 로 다시 연결된다). 보드가 없으면 처음 시작 보드를 만든다.
        /// </summary>
        public void StartVillage(GameDatabase db, string village)
        {
            if (Model != null)
            {
                villageId = village;
                Bind(db, Model);
                return;
            }
            StartNewBoard(db, village);
        }

        /// <summary>처음 시작 보드(start_board.csv)로 보드를 새로 만든다 (새 게임).</summary>
        public void StartNewBoard(GameDatabase db, string village)
        {
            var issues = new List<DataIssue>();
            var model = BoardSetup.CreateStartBoard(db, issues);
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
                Model.CellUnlocked -= OnModelCellUnlocked;
            }
            var previous = Model;
            _pendingZoneReveal.Clear();
            _boundOnce = false; // 새 보드: 첫 채우기는 물결 팝인
            Database = db;
            Model = model;
            Highlighted = null;
            if (Model != null && Model.MergeRules == null && db != null) Model.MergeRules = new MergeRules(db);
            BuildCells();
            ClearPieces();
            if (Model != null)
            {
                Model.Changed += Refresh;
                Model.Merged += OnModelMerged;
                Model.CellUnlocked += OnModelCellUnlocked;
            }
            Refresh();
            ModelBound?.Invoke(previous, model);
        }

        /// <summary>
        /// 조각 탭 (BoardPieceView 가 부른다). 선택(M9, PieceClicked)과 생산기 탭(M3, PieceTapped)을 함께 알린다.
        /// </summary>
        public void TapPiece(BoardPiece piece)
        {
            ResetMergeAssist();
            if (Model == null || piece == null || !Model.TryFind(piece, out _)) return;
            PieceClicked?.Invoke(piece);
            PieceTapped?.Invoke(piece);
        }

        private void OnDestroy()
        {
            if (Model == null) return;
            Model.Changed -= Refresh;
            Model.Merged -= OnModelMerged;
            Model.CellUnlocked -= OnModelCellUnlocked;
        }

        private void OnModelMerged(MergeEvent e)
        {
            if (logMerges) Debug.Log($"[CatMergeTown] {e}");
            _pendingMergeCell = e.Cell; // 다음 Refresh 에서 결과 조각을 튕겨 보인다 (T-087)
            if (e.Dragged != null && e.Dragged.IsFragment) // 12-10 4-6c: 조각 2개 → 생산기 완성은 더 크게 축하
            {
                _pendingAssemblyCell = e.Cell;
                AssemblyCount++;
                Haptics.Heavy();
            }
            else Haptics.Medium();
            if (e.IsCross) RecipeDiscovery.OnCrossMerge(Model?.MergeRules?.Recipes?.Find(e.Source, e.Target.Item)); // 처음이면 "새 레시피 발견!"
            Merged?.Invoke(e);
        }

        private void OnRectTransformDimensionsChange()
        {
            ResetMergeAssist();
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
        public BoardMoveResult DropPiece(BoardPiece piece, Vector2? localPoint) => DropPieceInternal(piece, localPoint);

        /// <summary>드래그 놓기 (화면 좌표). 먼저 ExternalDropHandler 에 묻고, 처리되지 않았으면 보드 판정을 한다.</summary>
        internal void DropPieceAtScreen(BoardPiece piece, Vector2 screen, Camera cam)
        {
            _recipePartners.Clear(); // 놓으면 이종머지 짝 표시를 끈다
            if (ExternalDropHandler != null && ExternalDropHandler(piece, screen, cam))
            {
                Refresh();
                return;
            }
            Vector2? drop = ScreenToBoardLocal(screen, cam, out var local) ? local : (Vector2?)null;
            DropPieceInternal(piece, drop);
        }

        internal void NotifyClicked(BoardPiece piece) => PieceClicked?.Invoke(piece);

        internal void NotifyDragStarted(BoardPiece piece)
        {
            ResetMergeAssist();
            MarkRecipePartners(piece);
            PieceDragStarted?.Invoke(piece);
        }

        // ───────── 이종머지 짝 표시 (12-09) ─────────

        [SerializeField] private Color recipePartnerColor = new Color(0.25f, 0.85f, 0.3f);
        private readonly HashSet<int> _recipePartners = new HashSet<int>();

        /// <summary>지금 끄는 조각과 이종머지 레시피 짝인 보드 조각 id (끄는 동안만).</summary>
        public IReadOnlyCollection<int> RecipePartnerIds => _recipePartners;

        /// <summary>끄는 조각의 레시피 짝에 초록 테두리를 켠다 (레시피를 외우지 않아도 되게, 이종머지 기획 초안).</summary>
        public void MarkRecipePartners(BoardPiece dragged)
        {
            _recipePartners.Clear();
            var rules = Model?.MergeRules;
            if (rules?.Recipes != null && dragged != null && dragged.IsItem && !dragged.IsBubble)
                foreach (var pair in Model.Pieces())
                {
                    var p = pair.Value;
                    if (p != dragged && p.IsItem && !p.IsBubble && rules.IsRecipePair(dragged.Item, p.Item)) _recipePartners.Add(p.Id);
                }
            if (_recipePartners.Count > 0) Refresh();
        }

        private void Update()
        {
            UpdateMergeAssist();
            if (_recipePartners.Count == 0) return;
            if (BoardPieceView.ActiveDrag == null) { _recipePartners.Clear(); Refresh(); return; } // 끌기가 다른 길로 끝났다
            float a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)); // 깜빡임
            foreach (var id in _recipePartners)
                if (_pieceViews.TryGetValue(id, out var v) && v != null && v.GetComponent<Outline>() is Outline o && o.enabled)
                {
                    var c = recipePartnerColor;
                    c.a = a;
                    o.effectColor = c;
                }
        }

        /// <summary>화면 좌표가 가리키는 보드 칸 (보드 밖이면 null).</summary>
        public Vector2Int? CellAtScreen(Vector2 screen, Camera cam) =>
            Model != null && ScreenToBoardLocal(screen, cam, out var local) ? Layout.CellAt(local) : null;

        /// <summary>선택 표시를 바꾼다 (null 이면 끔).</summary>
        public void SetHighlight(BoardPiece piece)
        {
            if (Highlighted == piece) return;
            Highlighted = piece;
            Refresh();
        }

        private BoardMoveResult DropPieceInternal(BoardPiece piece, Vector2? localPoint)
        {
            ResetMergeAssist();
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
                var go = new GameObject($"Cell_{cell.x}_{cell.y}", typeof(RectTransform));
                go.layer = gameObject.layer;
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(_cellsRoot, false);
                // 바둑판 칸: 의도적인 단색 (칸 그림 없음)
                var img = CmtImage.CreateSolidImage(go, CellColor(cell));
                img.raycastTarget = false;
                _cellImages.Add(img);
            }
            Relayout();
        }

        /// <summary>잠긴 칸은 어두운 색 + "잠김" 표시, 열린 칸은 바둑판 색.</summary>
        private void RefreshCellColors()
        {
            int i = 0;
            foreach (var cell in Model.AllCells())
            {
                if (i >= _cellImages.Count) break;
                var img = _cellImages[i++];
                if (img == null) continue;
                bool locked = Model.IsLocked(cell);
                bool sealedCell = Model.TryGetKey(cell, out var key);
                string zone = Model.ZoneOf(cell); // 12-10 구역 잠금 (마을 덮개 대신 공통 색 + 안내)
                if (zone == null && _pendingZoneReveal.TryGetValue(cell, out var pendingZone)) // 12-11 5-5: 속에서 나온 아이템도 함께 덮어 둔다
                    zone = pendingZone; // 열렸지만 아직 안 보여 줌 → 보드로 돌아올 때까지 '공사 중' 모습
                // 12-05: 마을별 덮개 그림 (빵집 = 밀가루 포대·먼지 천, 과수원 = 낙엽·덩굴). 없으면 단색.
                var cover = locked && zone == null ? Cover(sealedCell) : null;
                img.sprite = cover;
                img.color = cover != null ? Color.white : zone != null ? zoneCellColor : locked ? (sealedCell ? sealedCellColor : lockedCellColor) : CellColor(cell);
                RefreshZoneMark(img, zone);
                RefreshZoneTap(img, cell, zone != null);
                bool thick = Model.IsThickFog(cell);
                if (thick) img.color *= thickFogTint;
                bool fogCell = locked && !sealedCell && zone == null;
                bool openable = fogCell && IsOpenableFog(cell);
                if (fogCell && !openable) img.color *= FarFogTint; // 12-16 ART-P0: 아직 못 여는 안개는 한 단계 어둡게
                RefreshOpenableMark(img, openable);
                // 12-09 짙은 안개 표시: 오른쪽 아래 "×2" (머지 두 번에 열린다)
                var thickMark = img.transform.Find(ThickObjectName);
                if (thick && thickMark == null)
                {
                    var trt = new GameObject(ThickObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
                    trt.SetParent(img.transform, false);
                    trt.anchorMin = new Vector2(0.5f, 0.02f);
                    trt.anchorMax = new Vector2(0.98f, 0.42f);
                    trt.offsetMin = trt.offsetMax = Vector2.zero;
                    var tt = trt.gameObject.AddComponent<TMPro.TextMeshProUGUI>();
                    tt.text = "×2";
                    tt.fontSize = Mathf.Round(18f * CmtText.Scale());
                    tt.alignment = TMPro.TextAlignmentOptions.BottomRight;
                    tt.color = new Color(1f, 0.95f, 0.85f, 0.95f);
                    tt.raycastTarget = false;
                    CmtText.Apply(tt);
                }
                else if (!thick && thickMark != null) DestroySafe(thickMark.gameObject);
                // 12-05: 봉인 아이템 칸 = 회색 아이템 그림 (같은 아이템을 끌어다 머지하면 열린다)
                var seal = img.transform.Find(SealObjectName);
                if (sealedCell && seal == null)
                {
                    var srt = new GameObject(SealObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
                    srt.SetParent(img.transform, false);
                    srt.anchorMin = new Vector2(0.12f, 0.12f);
                    srt.anchorMax = new Vector2(0.88f, 0.88f);
                    srt.offsetMin = srt.offsetMax = Vector2.zero;
                    var icon = CmtImage.CreateIconImage(srt, Database?.Icons != null ? Database.Icons.GetItemIcon(key) : null, sealedIconTint);
                    icon.color = sealedIconTint; // 회색으로 (아직 내 것이 아님)
                    icon.raycastTarget = false;
                    seal = srt;
                }
                else if (!sealedCell && seal != null) DestroySafe(seal.gameObject);
                bool fogHint = RefreshFogHint(img, cell, locked && !sealedCell, zone != null);
                var mark = img.transform.Find("Lock");
                if ((sealedCell || fogHint) && mark != null) { DestroySafe(mark.gameObject); mark = null; }
                if (mark != null && cover != null) { DestroySafe(mark.gameObject); mark = null; } // 덮개 그림이 있으면 글자 없이
                if (zone != null && mark != null) { DestroySafe(mark.gameObject); mark = null; } // 구역 칸은 "공사 중" 안내만
                if (locked && !sealedCell && !fogHint && zone == null && cover == null && mark == null)
                {
                    var rt = new GameObject("Lock", typeof(RectTransform)).GetComponent<RectTransform>();
                    rt.SetParent(img.transform, false);
                    rt.anchorMin = new Vector2(0.28f, 0.28f);
                    rt.anchorMax = new Vector2(0.72f, 0.72f);
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                    var lockIcon = CmtImage.CreateIconImage(rt, BoardBadgeIcons.Lock(), Color.white); // 12-11 "잠김" 글자 → 자물쇠
                    lockIcon.raycastTarget = false;
                }
                else if (!locked && mark != null) DestroySafe(mark.gameObject);
            }
        }

        /// <summary>열 수 있는 안개 칸의 오른쪽 위 반짝이 표시를 켜거나 지운다 (12-16 ART-P0).</summary>
        private void RefreshOpenableMark(Image img, bool on)
        {
            var mark = img.transform.Find(OpenableObjectName);
            if (!on)
            {
                if (mark != null) DestroySafe(mark.gameObject);
                return;
            }
            if (mark != null) return;
            var rt = new GameObject(OpenableObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(img.transform, false);
            rt.anchorMin = new Vector2(0.66f, 0.66f);
            rt.anchorMax = new Vector2(0.96f, 0.96f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var icon = CmtImage.CreateIconImage(rt, BoardBadgeIcons.Openable(), Color.white);
            icon.raycastTarget = false;
        }

        /// <summary>안개 칸 속 아이템 실루엣을 켜거나 지운다. 켜져 있으면 true.</summary>
        private bool RefreshFogHint(Image img, Vector2Int cell, bool fogCell, bool zoneCell = false)
        {
            var hint = img.transform.Find(FogHintObjectName);
            ItemRef item = default;
            bool has = fogCell && Model.TryGetHidden(cell, out item, out _);
            if (!has)
            {
                if (hint != null) DestroySafe(hint.gameObject);
                return false;
            }
            if (hint != null) return true;
            var hrt = new GameObject(FogHintObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
            hrt.SetParent(img.transform, false);
            hrt.anchorMin = new Vector2(0.18f, 0.18f);
            hrt.anchorMax = new Vector2(0.82f, 0.82f);
            hrt.offsetMin = hrt.offsetMax = Vector2.zero;
            var sprite = Database?.Icons != null ? Database.Icons.GetItemIcon(item) : null;
            var tint = zoneCell ? ZoneHintTint : FogHintTint;
            var icon = CmtImage.CreateIconImage(hrt, sprite, tint);
            icon.color = tint; // 안개: 검은 실루엣 (아직 무엇인지 반쯤만) · 구역: 제 색으로 비쳐 보임
            if (sprite == null || IsFallbackIcon(sprite)) icon.enabled = false; // 12-16 ART-P0: 그림 없는 아이템(코인·에너지 조각 = 대체 아이콘 네모)은 검은 네모가 되므로 숨긴다
            icon.raycastTarget = false;
            if (!zoneCell && UiTween.Live) UiTween.PulseLoop(hrt, 0.08f, 1.6f); // 천천히 숨 쉬듯 → "뭔가 있다"
            return true;
        }

        /// <summary>구역 칸만 탭을 받는다 (다른 칸은 지금처럼 레이캐스트 없음 — 드롭 판정은 손가락 위치라 영향 없음).</summary>
        private void RefreshZoneTap(Image img, Vector2Int cell, bool zone)
        {
            img.raycastTarget = zone;
            var tap = img.GetComponent<BoardZoneCellTap>();
            if (zone && tap == null) tap = img.gameObject.AddComponent<BoardZoneCellTap>();
            if (tap == null) return;
            tap.enabled = zone;
            tap.Board = this;
            tap.Cell = cell;
        }

        /// <summary>
        /// 구역 잠금 칸 표시: 왼쪽 위 망치 배지 (12-11 피드백 — "공사 중 + 건물 이름" 글자 대신 아이콘).
        /// 어느 건물을 고쳐야 하는지는 칸을 누르면 안내가 뜬다 (<see cref="TapZoneCell"/>). 구역 칸이 아니면 지운다.
        /// </summary>
        private void RefreshZoneMark(Image img, string zone)
        {
            var mark = img.transform.Find(ZoneObjectName);
            if (zone == null)
            {
                if (mark != null) DestroySafe(mark.gameObject);
                return;
            }
            if (mark != null) return;
            var rt = new GameObject(ZoneObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(img.transform, false);
            rt.anchorMin = new Vector2(0.04f, 0.56f);
            rt.anchorMax = new Vector2(0.44f, 0.96f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var icon = CmtImage.CreateIconImage(rt, BoardBadgeIcons.Hammer(), Color.white);
            icon.raycastTarget = false;
        }

        private void ClearPieces()
        {
            var views = new List<BoardPieceView>(_pieceViews.Values);
            _pieceViews.Clear();
            foreach (var v in views) ReleasePieceView(v);
        }

        /// <summary>칸 사이 여백 (캔버스 단위). 아래 나무 바탕이 칸 경계선으로 보인다 (12-11 아트 A22).</summary>
        public const float CellGap = 5f;

        /// <summary>칸 바깥 나무 틀 두께 (위·아래).</summary>
        public const float BoardFrame = 8f;

        public const string BoardBaseObjectName = "BoardBase";
        private static readonly Color BoardBaseColor = new Color(0.62f, 0.45f, 0.29f);

        /// <summary>칸 뒤 나무 바탕 (칸 영역 + 위아래 틀). 칸보다 먼저 그린다.</summary>
        private void PlaceBoardBase(BoardGridLayout layout)
        {
            if (_cellsRoot == null || Model == null) return;
            var t = _cellsRoot.Find(BoardBaseObjectName) as RectTransform;
            if (t == null)
            {
                t = new GameObject(BoardBaseObjectName, typeof(RectTransform)).GetComponent<RectTransform>();
                t.gameObject.layer = gameObject.layer;
                t.SetParent(_cellsRoot, false);
                CmtImage.CreateSolidImage(t.gameObject, BoardBaseColor).raycastTarget = false; // 나무 바탕 (단색, 칸 사이 줄)
            }
            t.SetAsFirstSibling();
            var a = layout.CellCenter(new Vector2Int(0, 0));
            var b = layout.CellCenter(new Vector2Int(Model.Width - 1, Model.Height - 1));
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = (a + b) * 0.5f;
            t.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + layout.CellSize, Mathf.Abs(b.y - a.y) + layout.CellSize + BoardFrame * 2f);
        }

        private void Relayout()
        {
            if (Model == null) return;
            var layout = Layout;
            PlaceBoardBase(layout);
            int i = 0;
            float inner = Mathf.Max(1f, layout.CellSize - CellGap);
            foreach (var cell in Model.AllCells())
            {
                if (i >= _cellImages.Count) break;
                var rt = _cellImages[i++].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(inner, inner); // 12-11 아트 A22: 칸 사이 여백 → 아래 나무 바탕이 줄로 보인다
                rt.anchoredPosition = layout.CellCenter(cell);
            }
            RefreshInternal(true);
        }

        /// <summary>모델 상태대로 조각 표시를 만들거나 지우고 칸 위치에 맞춘다.</summary>
        public void Refresh()
        {
            ResetMergeAssist();
            RefreshInternal(false);
        }

        // ───────── 손맛 (T-087) ─────────

        /// <summary>놓은 뒤 칸으로 미끄러지는 시간 (자리 바꾸기·되돌아가기).</summary>
        public const float SlideDuration = 0.14f;

        /// <summary>새 조각 팝인 시간.</summary>
        public const float SpawnPopDuration = 0.28f;

        /// <summary>보드 등장 물결: 칸 (x+y) 한 칸마다 늦어지는 시간.</summary>
        public const float AppearWaveStep = 0.025f;

        private Vector2Int? _pendingMergeCell;

        /// <summary>조각 조립 결과 칸 (다음 Refresh 에서 큰 반짝 연출, 12-10 4-6c).</summary>
        private Vector2Int? _pendingAssemblyCell;

        /// <summary>조각을 합쳐 생산기를 만든 횟수 (테스트·연출 확인용).</summary>
        public int AssemblyCount { get; private set; }

        /// <summary>마지막 조립 연출을 그린 칸 (테스트용).</summary>
        public Vector2Int? LastAssemblyFxCell { get; private set; }
        private bool _boundOnce;

        /// <summary>
        /// 보드 등장 물결 연출에 걸리는 시간 (초) = 팝인 시간 + 가장 먼 칸의 늦춤. 보드가 없으면 0.
        /// </summary>
        public float AppearWaveDuration =>
            Model == null || Model.Width <= 0 ? 0f : SpawnPopDuration + (Model.Width - 1 + Model.Height - 1) * AppearWaveStep;

        /// <summary>
        /// 보드 등장 연출 (첫 채움과 같은 물결 팝인)을 다시 재생한다 (T-097: 섬 홈 [머지] → 보드).
        /// 걸리는 시간(초)을 돌려준다. 플레이 중이 아니면 연출 없이 시간만 돌려준다.
        /// </summary>
        public float PlayAppearWave()
        {
            if (Model == null) return 0f;
            if (UiTween.Live)
            {
                Refresh();
                foreach (var pair in Model.Pieces())
                    if (_pieceViews.TryGetValue(pair.Value.Id, out var view) && view != null && !view.IsDragging)
                        UiTween.ScaleFromTo(view.transform, 0f, 1f, SpawnPopDuration, UiTween.OutBack, (pair.Key.x + pair.Key.y) * AppearWaveStep);
            }
            return AppearWaveDuration;
        }

        /// <summary>
        /// 생산(M3): 나온 조각을 생산기 칸에서 날아오게 한다. 플레이 중이 아니면 아무것도 하지 않는다.
        /// </summary>
        public void PlaySpawnFrom(Vector2Int cell, Vector2Int fromCell)
        {
            if (!UiTween.Live || Model == null) return;
            Refresh();
            var piece = Model.Get(cell);
            if (piece == null || !_pieceViews.TryGetValue(piece.Id, out var view) || view == null || view.IsDragging) return;
            var rt = (RectTransform)view.transform;
            var layout = Layout;
            rt.anchoredPosition = layout.CellCenter(fromCell);
            view.SlideTarget = layout.CellCenter(cell);
            UiTween.MoveAnchored(rt, view.SlideTarget, 0.3f, UiTween.OutCubic);
            UiTween.ScaleFromTo(rt, 0.3f, 1f, 0.34f, UiTween.OutBack);
            if (_pieceViews.TryGetValue(Model.Get(fromCell)?.Id ?? -1, out var gen) && gen != null)
                UiTween.Punch(gen.transform, 0.12f, 0.25f, true); // 생산기도 꿀렁
        }

        /// <summary>생산(M3): genId 생산기 중 나온 칸에 가장 가까운 것에서 날아오게 한다.</summary>
        public void PlaySpawnFromGenerator(string genId, Vector2Int cell)
        {
            if (!UiTween.Live || Model == null) return;
            Vector2Int? best = null;
            int bestDist = int.MaxValue;
            foreach (var pair in Model.Pieces())
            {
                if (!pair.Value.IsGenerator || pair.Value.IsFragment || pair.Value.GenId != genId) continue;
                int d = Mathf.Abs(pair.Key.x - cell.x) + Mathf.Abs(pair.Key.y - cell.y);
                if (d < bestDist) { bestDist = d; best = pair.Key; }
            }
            if (best.HasValue) PlaySpawnFrom(cell, best.Value);
        }

        private void RefreshInternal(bool snap)
        {
            if (Model == null || _piecesRoot == null) return;
            RefreshCellColors();
            bool firstFill = !_boundOnce;
            var layout = Layout;
            var alive = new HashSet<int>();

            foreach (var pair in Model.Pieces())
            {
                var piece = pair.Value;
                alive.Add(piece.Id);
                bool isNew = false;
                if (!_pieceViews.TryGetValue(piece.Id, out var view) || view == null)
                {
                    view = CreatePieceView(piece);
                    _pieceViews[piece.Id] = view;
                    isNew = true;
                }
                ApplyHighlight(view, piece == Highlighted, _recipePartners.Contains(piece.Id));
                bool hiddenUnderZone = _pendingZoneReveal.ContainsKey(pair.Key); // 12-11 5-5: 구역이 걷힐 때 같이 나타난다
                if (view.gameObject.activeSelf == hiddenUnderZone) view.gameObject.SetActive(!hiddenUnderZone);
                if (view.IsDragging) continue;
                var rt = (RectTransform)view.transform;
                rt.sizeDelta = Vector2.one * (layout.CellSize * pieceScale);
                var target = layout.CellCenter(pair.Key);
                if (isNew || snap || !UiTween.Live)
                {
                    UiTween.MoveAnchored(rt, target, 0f); // 바로 칸 위치 (이동 트윈만 멈춤)
                    view.SlideTarget = target;
                    if (isNew && UiTween.Live)
                    {
                        var icon = view.GetComponent<Graphic>();
                        if (_pendingMergeCell == pair.Key)
                        {
                            UiTween.ScaleFromTo(rt, 1.4f, 1f, 0.32f, UiTween.OutBack);
                            PlayMergeRing(rt, layout.CellSize); // 머지 결과: 크게 튀었다 자리 잡기
                            UiFx.ShineOnce(icon, 0.45f, 0.12f); // 12-03: 빛줄기가 훑고 지나감
                            UiFx.SparkleBurst(_piecesRoot, rt.position, layout.CellSize, UiFx.SparkleGold); // + 금빛 반짝이
                            if (_pendingAssemblyCell == pair.Key) PlayAssemblyFx(rt, layout.CellSize);
                        }
                        else if (firstFill)
                            UiTween.ScaleFromTo(rt, 0f, 1f, SpawnPopDuration, UiTween.OutBack, (pair.Key.x + pair.Key.y) * AppearWaveStep); // 보드 등장 물결
                        else
                        {
                            UiTween.ScaleFromTo(rt, 0f, 1f, SpawnPopDuration, UiTween.OutBack);
                            UiFx.DissolveIn(icon, 0.35f); // 12-03: 생산·보상으로 새로 나온 아이템은 녹아 나타남
                        }
                    }
                }
                else if (view.SlideTarget != target || (!UiTween.IsMoving(rt) && (rt.anchoredPosition - target).sqrMagnitude > 0.25f))
                {
                    view.SlideTarget = target;
                    UiTween.MoveAnchored(rt, target, SlideDuration, UiTween.OutCubic); // 놓은 자리에서 칸으로 미끄러짐
                }
            }
            _pendingMergeCell = null;
            _pendingAssemblyCell = null;
            if (Model.Width > 0) _boundOnce = true;

            var dead = new List<int>();
            foreach (var kv in _pieceViews)
                if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                var deadView = _pieceViews[id];
                _pieceViews.Remove(id); // 먼저 빼야 끄는 중 OnDisable → Refresh 가 다시 돌아도 두 번 돌려보내지 않는다
                ReleasePieceView(deadView);
            }
        }

        // Idle assistance and success FX are separate non-interactive overlays.
        public const float MergeAssistDelay = 2.6f;
        public const float MergeAssistVisibleSeconds = 2.0f;
        public System.Func<bool> SuppressMergeAssist { get; set; }
        public System.Predicate<BoardPiece> MergeAssistAllowed { get; set; }
        private RectTransform[] _mergeAssistMarks;
        private Image[][] _mergeAssistEdges;
        private float _nextMergeAssistAt;
        private float _mergeAssistUntil;
        private void ResetMergeAssist()
        {
            _nextMergeAssistAt = Time.unscaledTime + MergeAssistDelay;
            _mergeAssistUntil = 0f;
            if (_mergeAssistMarks != null)
                foreach (var mark in _mergeAssistMarks) if (mark != null) mark.gameObject.SetActive(false);
        }

        private void UpdateMergeAssist()
        {
            if (!Application.isPlaying || Model == null || _piecesRoot == null ||
                HasPendingZoneReveal || BoardPieceView.ActiveDrag != null || Input.touchCount > 0 ||
                Input.GetMouseButton(0) || (SuppressMergeAssist?.Invoke() ?? false))
            {
                ResetMergeAssist();
                return;
            }
            float now = Time.unscaledTime;
            if (_mergeAssistUntil > 0f)
            {
                if (now >= _mergeAssistUntil) { ResetMergeAssist(); return; }
                float alpha = .55f + .4f * Mathf.Abs(Mathf.Sin(now * 5f));
                foreach (var edges in _mergeAssistEdges)
                    foreach (var edge in edges)
                        edge.color = new Color(1f, .91f, .43f, alpha);
                return;
            }
            if (now < _nextMergeAssistAt) return;
            if (!Model.TryFindMergePair(out var from, out var to, MergeAssistAllowed))
            {
                _nextMergeAssistAt = now + MergeAssistDelay; return;
            }
            if (_mergeAssistMarks == null)
            {
                _mergeAssistMarks = new[] { MakeMergeAssistMark("MergeAssistSource"), MakeMergeAssistMark("MergeAssistTarget") };
                _mergeAssistEdges = new[] { _mergeAssistMarks[0].GetComponentsInChildren<Image>(true), _mergeAssistMarks[1].GetComponentsInChildren<Image>(true) };
            }
            Vector2Int[] cells = { from, to };
            for (int i = 0; i < 2; i++)
            {
                var mark = _mergeAssistMarks[i];
                mark.SetAsLastSibling();
                mark.sizeDelta = Vector2.one * Mathf.Max(1f, Layout.CellSize - 7f);
                mark.anchoredPosition = Layout.CellCenter(cells[i]);
                mark.gameObject.SetActive(true);
            }
            _mergeAssistUntil = now + MergeAssistVisibleSeconds;
        }

        private RectTransform MakeMergeAssistMark(string name)
        {
            var mark = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            mark.gameObject.layer = gameObject.layer;
            mark.SetParent(_piecesRoot, false);
            mark.anchorMin = mark.anchorMax = new Vector2(.5f, .5f);
            for (int i = 0; i < 4; i++)
            {
                var edge = new GameObject("Edge", typeof(RectTransform)).GetComponent<RectTransform>();
                edge.gameObject.layer = gameObject.layer;
                edge.SetParent(mark, false);
                bool horizontal = i < 2;
                float side = i % 2 == 0 ? 0f : 1f;
                edge.anchorMin = horizontal ? new Vector2(0f, side) : new Vector2(side, 0f);
                edge.anchorMax = horizontal ? new Vector2(1f, side) : new Vector2(side, 1f);
                edge.sizeDelta = horizontal ? new Vector2(0f, 4f) : new Vector2(4f, 0f);
                edge.anchoredPosition = Vector2.zero;
                CmtImage.CreateSolidImage(edge.gameObject, new Color(1f,.91f,.43f,.85f)).raycastTarget = false;
            }
            mark.gameObject.SetActive(false);
            return mark;
        }

        // Additional visible radial glow in screen-space; doesn't depend on a particle material or block taps.
        private void PlayMergeRing(RectTransform at, float cellSize)
        {
            var ring = new GameObject("FxMergeRing", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            ring.gameObject.layer = gameObject.layer;
            ring.SetParent(_piecesRoot, false);
            ring.anchorMin = ring.anchorMax = new Vector2(.5f,.5f);
            ring.anchoredPosition = at.anchoredPosition;
            ring.sizeDelta = Vector2.one * cellSize * 1.35f;
            var glow = CmtImage.CreateIconImage(ring, UiFx.RaysSprite(), new Color(1f,.83f,.35f,.8f));
            glow.raycastTarget = false;
            // Behind all pieces; the result rises above the glow.
            ring.SetAsFirstSibling();
            UiTween.ScaleFromTo(ring, .45f, 1.35f, .35f, UiTween.OutQuad);
            UiTween.Fade(ring.GetComponent<CanvasGroup>(), 0f, .3f, .08f);
            Destroy(ring.gameObject, .55f);
        }

        private void ApplyHighlight(BoardPieceView view, bool on, bool recipePartner = false)
        {
            var outline = view.GetComponent<Outline>();
            if (!on && !recipePartner)
            {
                if (outline != null) outline.enabled = false;
                return;
            }
            if (outline == null)
            {
                outline = view.gameObject.AddComponent<Outline>();
                outline.effectDistance = new Vector2(6f, -6f);
            }
            outline.effectColor = recipePartner ? recipePartnerColor : highlightColor;
            outline.enabled = true;
        }

        private BoardPieceView CreatePieceView(BoardPiece piece)
        {
            // 풀에서 꺼낸다. 없으면 새로 만든다.
            var view = TakePooledPiece();

            GameObject go;
            RectTransform rt;
            if (view != null)
            {
                go = view.gameObject;
                rt = (RectTransform)go.transform;
                rt.SetParent(_piecesRoot, false);
                rt.SetAsLastSibling();
                go.SetActive(true);
            }
            else
            {
                go = new GameObject("Piece", typeof(RectTransform), typeof(CanvasGroup));
                go.layer = gameObject.layer;
                rt = go.GetComponent<RectTransform>();
                rt.SetParent(_piecesRoot, false);
                view = go.AddComponent<BoardPieceView>();
            }
            go.name = $"Piece_{piece.Id}_{piece}";
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;

            // 아이템·생산기 아이콘: Simple + Preserve Aspect (규격표 §3). 그림이 없으면 색 칸.
            var sprite = LoadSprite(piece);
            CmtImage.CreateIconImage(go, sprite, piece.IsGenerator ? generatorColor : itemColor);
            // 아이콘이 없거나 대체 아이콘이면 이름 글자를 함께 보여 준다
            if (sprite == null || IsFallbackIcon(sprite)) AddLabel(rt, DisplayName(piece));
            else if (piece.IsFragment) AddCornerBadge(rt, FragmentBadgeName, BoardBadgeIcons.Puzzle()); // 12-11 "조각" 글자 → 퍼즐 배지
            else if (BoardRewards.IsReward(piece)) AddRewardLook(rt, go.GetComponent<Image>(), sprite, piece.Item); // 12-11 단계별로 쌓인 동전·번개 + 아래 값 배지
            ApplyFragmentLook(rt, go.GetComponent<Graphic>(), piece);

            view.Init(this, piece);
            return view;
        }

        /// <summary>
        /// 조각 뷰를 풀에 돌려보낸다. 다른 화면이 붙인 자식(이름 글자·생산기 상태 띠·버블·남은 횟수 표시)은 지우고,
        /// 트윈·광택·선택 테두리를 멈춘 뒤 꺼 둔다. 자식은 떼어 낸 다음 지워서 같은 프레임의 transform.Find 에 걸리지 않게 한다.
        /// </summary>
        private void ReleasePieceView(BoardPieceView view)
        {
            if (view == null) return;
            view.ResetForPool(); // SetActive(false) 보다 먼저 (OnDisable 의 드래그 정리·Refresh 를 막는다)

            var rt = (RectTransform)view.transform;
            var icon = view.GetComponent<Graphic>();
            if (icon != null) UiFx.StopShine(icon); // 디졸브·광택 연출과 UIEffect 를 뗀다
            var outline = view.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;

            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                var child = rt.GetChild(i);
                child.SetParent(null, false);
                DestroySafe(child.gameObject);
            }

            view.gameObject.SetActive(false);
            view.gameObject.name = "Piece_pooled";
            _piecePool.Add(new PooledPiece { View = view, Frame = Time.frameCount });
        }

        /// <summary>생산기 조각 표시 글자 (12-10). 보드 칸에서는 퍼즐 배지로 보이고, 이름(인벤토리·팝업)에만 쓴다.</summary>
        public const string FragmentLabel = "부품";

        public const string FragmentBadgeName = "FragmentBadge";

        public const string RewardStackName = "RewardStack";
        public const string RewardValueName = "RewardValue";

        /// <summary>
        /// 보상 조각 단계별 모양 (12-11 피드백 "+2 가 싸 보인다"). 가십하버 코인·에너지 체인처럼 단계가 오를수록 더 쌓인 더미로 보인다
        /// (1단계 1개 → 5단계 5개). 그림은 상단 HUD 아이콘을 겹쳐 쓴다. 받는 양은 아래쪽 작은 배지 "+6".
        /// 조각 본체 그림은 비워 두고(드래그·탭 판정용으로 남김) 더미를 자식으로 그린다.
        /// </summary>
        private static readonly Vector3[][] RewardStackLayout =
        {
            new[] { new Vector3(0.5f, 0.58f, 0.66f) },
            new[] { new Vector3(0.38f, 0.52f, 0.54f), new Vector3(0.62f, 0.64f, 0.54f) },
            new[] { new Vector3(0.33f, 0.50f, 0.48f), new Vector3(0.67f, 0.50f, 0.48f), new Vector3(0.5f, 0.68f, 0.48f) },
            new[] { new Vector3(0.30f, 0.46f, 0.44f), new Vector3(0.70f, 0.46f, 0.44f), new Vector3(0.40f, 0.68f, 0.44f), new Vector3(0.62f, 0.70f, 0.44f) },
            new[] { new Vector3(0.28f, 0.44f, 0.42f), new Vector3(0.72f, 0.44f, 0.42f), new Vector3(0.36f, 0.66f, 0.42f), new Vector3(0.64f, 0.66f, 0.42f), new Vector3(0.5f, 0.56f, 0.5f) },
        };

        private void AddRewardLook(RectTransform piece, Image body, Sprite sprite, ItemRef item)
        {
            if (body != null) body.color = new Color(1f, 1f, 1f, 0f); // 판정은 남기고 그림만 숨긴다
            var layout = RewardStackLayout[Mathf.Clamp(item.Tier, 1, RewardStackLayout.Length) - 1];
            var stack = new GameObject(RewardStackName, typeof(RectTransform)).GetComponent<RectTransform>();
            stack.SetParent(piece, false);
            stack.anchorMin = Vector2.zero;
            stack.anchorMax = Vector2.one;
            stack.offsetMin = stack.offsetMax = Vector2.zero;
            foreach (var c in layout)
            {
                var rt = new GameObject("Coin", typeof(RectTransform)).GetComponent<RectTransform>();
                rt.SetParent(stack, false);
                float h = c.z * 0.5f;
                rt.anchorMin = new Vector2(c.x - h, c.y - h);
                rt.anchorMax = new Vector2(c.x + h, c.y + h);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = CmtImage.CreateIconImage(rt, sprite, Color.white);
                img.raycastTarget = false;
            }
            var label = CreatePieceLabel(piece, BoardRewards.Label(item));
            label.gameObject.name = RewardValueName;
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0.08f, -0.02f);
            lrt.anchorMax = new Vector2(0.92f, 0.3f);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            label.color = Color.white;
            label.fontStyle = FontStyles.Bold;
            label.outlineWidth = 0.28f;
            label.outlineColor = new Color32(92, 56, 24, 255);
        }

        /// <summary>조각 오른쪽 위 작은 배지 (기울기 연출에 같이 기울지 않게 조각 크기의 40%).</summary>
        private static void AddCornerBadge(RectTransform piece, string name, Sprite sprite)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(piece, false);
            rt.anchorMin = new Vector2(0.58f, 0.58f);
            rt.anchorMax = new Vector2(1.02f, 1.02f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var icon = CmtImage.CreateIconImage(rt, sprite, Color.white);
            icon.raycastTarget = false;
        }

        /// <summary>
        /// 12-10 4-6c: 조각 전용 그림이 오기 전, 생산기 그림을 "조각"처럼 보이게 — 살짝 기울이고 조금 비친다.
        /// 합쳐지면 똑바로 선 완성 생산기가 튀어나와 차이가 보인다.
        /// </summary>
        public const float FragmentTilt = -12f, FragmentAlpha = 0.82f;

        /// <summary>조립 완성 연출: 크게 튀고, 금빛 반짝이를 두 번 크게 터뜨린다.</summary>
        private void PlayAssemblyFx(RectTransform rt, float cellSize)
        {
            LastAssemblyFxCell = _pendingAssemblyCell;
            UiTween.ScaleFromTo(rt, 1.8f, 1f, 0.45f, UiTween.OutBack);
            UiFx.SparkleBurst(_piecesRoot, rt.position, cellSize * 2.2f, UiFx.SparkleGold, 28);
            UiFx.SparkleBurst(_piecesRoot, rt.position, cellSize * 1.4f, Color.white, 16);
        }

        /// <summary>조각이면 기울이고 비치게, 아니면 원래대로 (풀에서 다시 쓰는 뷰도 매번 맞춘다).</summary>
        private static void ApplyFragmentLook(RectTransform rt, Graphic icon, BoardPiece piece)
        {
            bool frag = piece != null && piece.IsFragment;
            rt.localRotation = frag ? Quaternion.Euler(0f, 0f, FragmentTilt) : Quaternion.identity;
            if (icon != null && frag)
            {
                var c = icon.color;
                c.a = FragmentAlpha;
                icon.color = c;
            }
        }

        /// <summary>조각 이름 (아트 연결 전 글자 표시·인벤토리 칸·확인 팝업에 쓴다).</summary>
        public string DisplayName(BoardPiece piece)
        {
            if (piece.IsGenerator)
            {
                var g = Database?.GetGenerator(piece.GenId);
                if (g == null && Database?.Extras?.GetTempGenerator(piece.GenId) is TempGeneratorRow temp)
                    return string.IsNullOrEmpty(temp.Name) ? piece.GenId : temp.Name;
                string name = g != null && !string.IsNullOrEmpty(g.Name) ? g.Name : piece.GenId;
                return piece.IsFragment ? $"{name}\n{FragmentLabel}" : name;
            }
            if (BoardRewards.IsReward(piece.Item)) return BoardRewards.Name(piece.Item);
            if (Database != null && Database.TryGetItem(piece.Item, out var row) && !string.IsNullOrEmpty(row.Name))
                return $"{row.Name}\n{piece.Item.Tier}";
            return piece.Item.ToString();
        }

        /// <summary>
        /// 조각 아이콘 = IconService (items.csv / generators.csv sprite 칸). 못 찾으면 대체 아이콘.
        /// 아이콘 서비스가 없는 DB(FromCsv 테스트 등)면 null (글자로 표시).
        /// </summary>
        public Sprite LoadSprite(BoardPiece piece)
        {
            var icons = Database?.Icons;
            if (piece == null) return null;
            if (BoardRewards.IsReward(piece)) // 12-10 코인·에너지 수집 조각: 상단 HUD 아이콘
                return BoardRewards.IsEnergy(piece.Item) ? CatMergeTown.Hud.TopHudView.EnergySprite() : CatMergeTown.Hud.TopHudView.CoinSprite();
            if (icons == null) return null;
            if (piece.IsGenerator && EnergyChests.Is(piece.GenId)) return CatMergeTown.Hud.TopHudView.EnergySprite(); // 12-11 에너지 상자: 전용 그림 전까지
            return piece.IsGenerator ? icons.GetGeneratorIcon(piece.GenId) : icons.GetItemIcon(piece.Item);
        }

        /// <summary>대체 아이콘인가 (그러면 이름 글자도 함께 보여 준다).</summary>
        public bool IsFallbackIcon(Sprite sprite) => Database?.Icons != null && Database.Icons.IsFallback(sprite);

        private void AddLabel(RectTransform parent, string text) => CreatePieceLabel(parent, text);

        /// <summary>조각 이름 글자 (아이콘이 없을 때). 칸 크기에 맞춰 줄어든다 (T-052 규칙 board.piece_label).</summary>
        public static TMP_Text CreatePieceLabel(RectTransform parent, string text)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = CmtText.Add(go, text, 40, Color.black);
            CmtText.Fit(t, TextSlots.BoardPieceLabel);
            CmtText.SetTruncate(t);
            return t;
        }

        private static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
