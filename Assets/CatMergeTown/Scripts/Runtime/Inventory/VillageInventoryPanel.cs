using System.Collections.Generic;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Inventory
{
    /// <summary>
    /// 마을 인벤토리 화면 (M9). 이 RectTransform 안에 칸 줄 + 동작 버튼 줄을 런타임에 만들고,
    /// 버리기 확인 팝업은 최상위 Canvas 아래에 만든다.
    ///
    /// 12-10 테스트 피드백: 인벤토리를 선반형 팝업으로 바꿨다 (화면 가운데, 뒤 딤드, 선반마다 4칸).
    /// - 보드 조각을 하단 [인벤토리] 아이콘에 끌어 놓으면 보관 (생산기·가득 참이면 원래 칸으로 돌아가고 토스트)
    /// - 팝업에서 아이템을 누르면 보드 가운데에서 가장 가까운 빈칸으로 꺼낸다. 보드가 꽉 차면 토스트 "보드가 꽉 찼어요"
    ///
    /// 예전 조작 (코드는 남아 있다)
    /// - 인벤토리 칸을 보드 빈칸으로 드래그 → 그 칸으로 꺼내기
    /// - 조각/칸을 탭 → 선택. 선택에 따라 [보관] [꺼내기] [버리기] 버튼이 나타난다.
    ///   [버리기] 는 생산기가 아닌 아이템에만 나타나고, 확인 팝업에서 [버리기] 를 눌러야 사라진다.
    /// - 보드에 새 마을이 연결되면(마을 이동) 내용물을 비운다. 구매한 슬롯 수는 유지된다.
    /// 아트(T-038 인벤토리 UI, T-039 팝업)가 연결되기 전까지는 색 칸 + 글자로 표시한다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class VillageInventoryPanel : MonoBehaviour
    {
        [SerializeField] private BoardView board;

        [Header("UI 아트 (T-073: 씬 조립이 넣는다. 9-slice 틀 → Sliced)")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite slotSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite discardButtonSprite;
        [SerializeField] private Sprite popupSprite;

        [Header("임시 표시 (아트가 없을 때의 색)")]
        [SerializeField] private Color panelColor = new Color(0.80f, 0.70f, 0.56f);
        [SerializeField] private Color slotColor = new Color(0.95f, 0.91f, 0.83f);
        [SerializeField] private Color selectedSlotColor = new Color(1f, 0.80f, 0.45f);
        [SerializeField] private Color buttonColor = new Color(1f, 0.97f, 0.90f);
        [SerializeField] private Color discardButtonColor = new Color(1f, 0.72f, 0.66f);
        [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.55f);

        [Header("문구")]
        [SerializeField] private string storeLabel = "보관";
        [SerializeField] private string inventoryLabel = "인벤토리";
        [SerializeField] private string homeLabel = "홈";
        [SerializeField] private string closeLabel = "닫기";

        [Tooltip("하단 바 아이콘 (임시: 전용 아이콘이 나오기 전까지 같은 화풍의 아이템 그림)")]
        [SerializeField] private string inventoryIconItem = "B:3"; // 나무상자
        [SerializeField] private string homeIconItem = "B:8";      // 나무집

        private ItemRef inventoryIcon => ItemRef.TryParse(inventoryIconItem, out var r) ? r : new ItemRef("B", 3);
        private ItemRef homeIcon => ItemRef.TryParse(homeIconItem, out var r) ? r : new ItemRef("B", 8);
        [SerializeField] private string takeOutLabel = "꺼내기";
        [SerializeField] private string discardLabel = "버리기";
        [SerializeField] private string cancelLabel = "취소";
        [SerializeField] private string confirmFormat = "{0}\n을(를) 버릴까요?\n버린 아이템은 되돌릴 수 없어요.";
        [SerializeField] private string inventoryFullMessage = "인벤토리가 가득 찼어요";
        [SerializeField] private string generatorMessage = "생산기는 넣을 수 없어요";
        [SerializeField] private string boardFullMessage = "보드가 가득 찼어요";
        [SerializeField] private string cellNotEmptyMessage = "빈칸에만 꺼낼 수 있어요";

        private RectTransform _slotsRoot;
        private Button _closeButton;
        private Button _buySlotButton;
        private TMP_Text _buySlotLabel;

        /// <summary>마지막 칸 구매 결과 문구 (12-11 5-7, 테스트용).</summary>
        public string LastSlotBuyMessage { get; private set; }

        private GameConfig Config => board != null && board.DataSource != null ? board.DataSource.config : null;

        // 12-10 선반형 팝업
        public const string ShelfPopupName = "InventoryShelfPopup";
        public const string ShelfBackName = "ShelfBack";
        public const string ShelfBoardName = "ShelfBoard";
        public const int ShelfColumns = 4;
        public const int MinShelfRows = 4;
        public const int ShelfSortingOrder = 70;
        /// <summary>팝업에서 아이템을 눌렀는데 보드가 꽉 찼을 때 토스트 (12-10, 사용자 문구).</summary>
        public const string BoardFullToast = "보드가 꽉 찼어요";
        public const string ShelfHint = "아이템을 누르면 보드로 꺼내요";
        private GameObject _shelfPopup;
        private RectTransform _shelfBox;
        private readonly List<GameObject> _shelfBoards = new List<GameObject>();
        [SerializeField] private Color shelfBackColor = new Color(0.93f, 0.84f, 0.68f);
        [SerializeField] private Color shelfBoardColor = new Color(0.66f, 0.45f, 0.27f);

        /// <summary>선반형 인벤토리 팝업 (열려 있을 때만 켜진다).</summary>
        public GameObject ShelfPopup => _shelfPopup;

        /// <summary>마지막으로 띄운 토스트 문구 (테스트용).</summary>
        public string LastToast { get; private set; }

        /// <summary>토스트를 띄우는 곳 (보드 화면이 연결한다). 없으면 BoardGeneratorController 토스트, 그것도 없으면 패널 문구.</summary>
        public System.Action<string> ToastHandler;
        private readonly List<Image> _slotImages = new List<Image>();
        private readonly List<RectTransform> _slotContents = new List<RectTransform>();
        private Button _storeButton, _takeOutButton, _discardButton;
        private TMP_Text _messageText;
        private GameObject _popup;
        private TMP_Text _popupText;

        public VillageInventory Inventory { get; private set; }
        public ItemActionController Actions { get; private set; }

        public BoardView Board
        {
            get => board;
            set => board = value;
        }

        /// <summary>에디터 셋업이 UI 아트를 넣는다 (panel=ui_panel, slot=ui_slot, button=ui_btn_secondary, discard=ui_btn_primary, popup=ui_popup).</summary>
        public void SetArt(Sprite panel, Sprite slot, Sprite button, Sprite discardButton, Sprite popup)
        {
            panelSprite = panel;
            slotSprite = slot;
            buttonSprite = button;
            discardButtonSprite = discardButton;
            popupSprite = popup;
        }

        public RectTransform SlotsRoot => _slotsRoot;
        public GameObject DiscardButtonObject => _discardButton != null ? _discardButton.gameObject : null;
        public GameObject ConfirmPopup => _popup;

        private void Awake() => EnsureInventory();

        // ───────── 자동 숨김 (T-088, M7 피드백 "플레이 내내 비어 있는 4칸 줄") ─────────

        private CanvasGroup _group;
        private bool _shown = true;

        // ───────── 하단 바 (T-088 임시: [인벤토리] [홈]) ─────────

        private RectTransform _bottomBar;
        private CanvasGroup _barGroup;

        /// <summary>하단 바 [인벤토리] 로 연 상태 (패널의 [닫기] 로 닫는다).</summary>
        public bool IsOpen { get; private set; }

        /// <summary>하단 바 [홈] 버튼. 기능은 아직 없다 (성엽님이 연결 예정) — 여기에 구독하면 된다.</summary>
        public event System.Action HomeClicked;

        public RectTransform BottomBar => _bottomBar;

        /// <summary>하단 바 버튼 틀 그림 (그 사이 미션 칩도 같은 틀을 쓴다).</summary>
        public Sprite SlotSprite => slotSprite;

        public void Open()
        {
            IsOpen = true;
            Actions?.ClearSelection();
            if (_shelfPopup != null) _shelfPopup.transform.SetAsLastSibling();
            PopupSkin.RibbonTitle(_shelfBox, _shelfTitle, 0.62f); // 12-12 A30
            PopupSkin.CloseBadge(_closeButton);
            RefreshUi();
        }

        /// <summary>하단 바 [인벤토리]: 닫혀 있으면 열고, 열려 있으면 닫는다 (12-08).</summary>
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private TMP_Text _shelfTitle;
        private RectTransform _inventoryButton;

        /// <summary>하단 바 [인벤토리] 버튼 (보드 조각을 여기에 놓으면 보관, 12-08).</summary>
        public RectTransform InventoryButtonRect => _inventoryButton;

        /// <summary>
        /// 12-08 피드백: 패널이 화면 맨 아래(폰 내비게이션 바 제스처 자리)에 있어 칸에서 아이템을 꺼내려 끌면 폰 하단 버튼이 같이 올라왔다.
        /// 열리면 패널을 하단 바 바로 위로 띄운다 (패널 높이 + 이 간격).
        /// </summary>
        public const float OpenLiftGap = 20f;

        /// <summary>열린 패널이 하단 바 위로 떠 있는 높이 (캔버스 단위). 닫혀 있으면 0.</summary>
        public float CurrentLift { get; private set; }

        public void Close()
        {
            IsOpen = false;
            Actions?.ClearSelection();
            RefreshUi();
        }

        private void BuildBottomBar()
        {
            if (_bottomBar != null || transform.parent == null) return;
            var icons = board != null && board.Database != null ? board.Database.Icons : null;
            if (icons == null) return; // 아이콘 그림은 보드 데이터가 붙은 뒤에 읽는다
            _bottomBar = NewRect("BottomBar", transform.parent, Vector2.zero, Vector2.one);
            _bottomBar.SetSiblingIndex(transform.GetSiblingIndex()); // 패널 바로 뒤 (패널이 열리면 덮는다)
            _barGroup = _bottomBar.gameObject.AddComponent<CanvasGroup>();
            // 정사각 아이콘 버튼 2개를 양 끝에 (배경 띠 없이). 아이콘은 같은 화풍의 아이템 그림을 임시로 쓴다.
            _inventoryButton = NewIconButton(_bottomBar, "InventoryButton", inventoryLabel, icons.GetItemIcon(inventoryIcon), true, Toggle);
            NewIconButton(_bottomBar, "HomeButton", homeLabel, icons.GetItemIcon(homeIcon), false, OnHomeClicked);
            SyncBottomBarRect();
        }

        /// <summary>
        /// 하단 바 아이콘 버튼 규격: 바 높이의 84% 정사각, 바깥 여백 24, 칸 틀(ui_slot) 위에 아이콘(위 75%) + 이름(아래, 외곽선).
        /// </summary>
        private RectTransform NewIconButton(Transform parent, string name, string label, Sprite icon, bool left, UnityEngine.Events.UnityAction onClick)
        {
            var rt = NewRect(name, parent, new Vector2(left ? 0f : 1f, 0.08f), new Vector2(left ? 0f : 1f, 0.92f));
            rt.pivot = new Vector2(left ? 0f : 1f, 0.5f);
            rt.anchoredPosition = new Vector2(left ? 24f : -24f, 0f);
            var fitter = rt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            fitter.aspectRatio = 1f;
            var frame = CmtImage.CreateSlicedImage(rt, slotSprite, slotColor);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            button.onClick.AddListener(onClick);
            // 12-11 아트 A28: 아이콘 ×1.25, 글자 칸 넓혀 22pt → 자동 크기가 커지게 (규칙 3)
            var iconRt = NewRect("Icon", rt, new Vector2(0.08f, 0.3f), new Vector2(0.92f, 0.98f));
            CmtImage.CreateIconImage(iconRt.gameObject, icon, Color.clear).raycastTarget = false;
            var text = NewText(rt, "Label", label, new Vector2(0.08f, 0.05f), new Vector2(0.92f, 0.33f));
            CmtText.Fit(text, TextSlots.InventoryBarLabel);
            text.fontStyle = FontStyles.Bold;
            text.color = new Color(0.3f, 0.17f, 0.08f); // 크림색 칸 위라 흰 글씨는 안 읽힌다 → 진한 갈색, 외곽선 없음
            return rt;
        }

        private void OnHomeClicked()
        {
            // TODO(성엽): 홈(로비) 이동 연결
            if (HomeClicked != null) HomeClicked.Invoke();
            else Debug.Log("[CatMergeTown] 홈 버튼: 아직 기능 없음 (VillageInventoryPanel.HomeClicked 에 연결)");
        }

        /// <summary>
        /// 바를 패널 자리(BoardScreenLayoutApplier 가 정한 앵커)에 두고, 열린 패널은 그 위로 띄운다 (12-08).
        /// 배치기는 앵커만 정하고 여백(offset)은 0 으로 두므로, 패널 여백 = 띄운 높이로 쓴다.
        /// </summary>
        private void SyncBottomBarRect()
        {
            var rt = (RectTransform)transform;
            float lift = 0f; // 12-10: 인벤토리는 화면 가운데 팝업 → 하단 바를 띄우지 않는다
            var off = new Vector2(0f, lift);
            if (rt.offsetMin != off || rt.offsetMax != off)
            {
                rt.offsetMin = off;
                rt.offsetMax = off;
            }
            CurrentLift = lift;
            if (_bottomBar == null) return;
            _bottomBar.anchorMin = rt.anchorMin;
            _bottomBar.anchorMax = rt.anchorMax;
            _bottomBar.offsetMin = Vector2.zero;
            _bottomBar.offsetMax = Vector2.zero;
            _bottomBar.pivot = rt.pivot;
        }

        /// <summary>
        /// 지금 패널이 보여야 하나: [인벤토리] 로 열었거나, 버리기 확인 중일 때.
        /// 12-08 피드백: 예전엔 보드 조각을 집을 때마다 패널이 열렸다 닫혀 버그처럼 보였다 → 끌 때는 [인벤토리] 버튼만 반짝이고, 버튼에 놓으면 보관한다.
        /// </summary>
        public bool ShouldShow => IsOpen || (Actions != null && Actions.IsConfirmingDiscard);

        /// <summary>보드 조각을 끌고 있다.</summary>
        public bool IsBoardPieceDragging
        {
            get
            {
                if (board == null) return false;
                foreach (var v in board.PieceViews.Values)
                    if (v != null && v.IsDragging) return true;
                return false;
            }
        }

        private bool _buttonPulsing;

        /// <summary>끄는 동안 [인벤토리] 버튼이 "여기에 놓을 수 있어요" 하고 반짝인다.</summary>
        private void UpdateDropHint()
        {
            if (_inventoryButton == null) return;
            bool on = !_shown && IsBoardPieceDragging;
            if (on == _buttonPulsing) return;
            _buttonPulsing = on;
            if (on) UiTween.PulseLoop(_inventoryButton, 0.1f, 0.6f);
            else UiTween.StopLoop(_inventoryButton);
        }

        private void Update()
        {
            if (_slotsRoot == null) return;
            if (Application.isPlaying) BuildBottomBar();
            SyncBottomBarRect();
            UpdateDropHint();
            bool show = ShouldShow;
            if (show == _shown) return;
            _shown = show;
            if (_group == null) _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = show; // 숨김 중에도 드래그 놓기 판정(화면 좌표)은 그대로 동작
            UiTween.Fade(_group, show ? 1f : 0f, 0.15f);
            // 12-08: 패널이 바 위로 뜨므로 바([인벤토리]·[홈])는 계속 보인다 ([인벤토리] 를 다시 누르면 닫힌다)
        }

        private void OnEnable() => ConnectToBoard();

        /// <summary>보드의 탭·놓기·모델 연결 이벤트를 받는다 (OnEnable 에서 부른다. 여러 번 불러도 한 번만 연결).</summary>
        public void ConnectToBoard()
        {
            EnsureInventory();
            if (board == null) return;
            board.ModelBound -= OnBoardModelBound;
            board.PieceClicked -= OnBoardPieceClicked;
            board.PieceDragStarted -= OnBoardPieceDragStarted;
            board.Merged -= OnBoardMerged;
            board.ModelBound += OnBoardModelBound;
            board.PieceClicked += OnBoardPieceClicked;
            board.PieceDragStarted += OnBoardPieceDragStarted;
            board.Merged += OnBoardMerged;
            board.ExternalDropHandler = HandleBoardDrop;
        }

        private void OnDisable()
        {
            if (board == null) return;
            board.ModelBound -= OnBoardModelBound;
            board.PieceClicked -= OnBoardPieceClicked;
            board.PieceDragStarted -= OnBoardPieceDragStarted;
            board.Merged -= OnBoardMerged;
            if (board.ExternalDropHandler == (System.Func<BoardPiece, Vector2, Camera, bool>)HandleBoardDrop)
                board.ExternalDropHandler = null;
        }

        private void Start()
        {
            BuildUi();
            if (Actions == null && board != null && board.Model != null) BindBoard(board.Model);
            RefreshUi();
        }

        private void EnsureInventory()
        {
            if (Inventory != null) return;
            var config = board != null && board.DataSource != null ? board.DataSource.config : null;
            if (config == null) Debug.LogError("[CatMergeTown] VillageInventoryPanel: BoardView 의 GameDataSource/GameConfig 가 없다 → 인벤토리 0칸");
            // 구매한 슬롯 수: 저장에서 복원한다 (12-11 5-7 다이아로 구매).
            Inventory = new VillageInventory(config, 0);
            Inventory.Changed += RefreshUi;
        }

        /// <summary>보드 모델을 직접 연결한다 (테스트·마을 흐름용).</summary>
        public void BindBoard(BoardModel model)
        {
            EnsureInventory();
            if (Actions != null) Actions.Changed -= RefreshUi;
            Actions = model != null ? new ItemActionController(model, Inventory) : null;
            if (Actions != null) Actions.Changed += RefreshUi;
            HideMessage();
            RefreshUi();
        }

        private void OnBoardModelBound(BoardModel previous, BoardModel model)
        {
            // 다른 보드로 바뀜 = 마을 이동 → 내용물 삭제, 구매 슬롯 수 유지 (M9)
            if (previous != null && previous != model) Inventory?.ClearForVillageChange();
            BindBoard(model);
        }

        private void OnDestroy()
        {
            if (Inventory != null) Inventory.Changed -= RefreshUi;
            if (Actions != null) Actions.Changed -= RefreshUi;
        }

        // ───────── 입력 ─────────

        private void OnBoardPieceClicked(BoardPiece piece)
        {
            if (Actions == null) return;
            HideMessage();
            Actions.Select(Actions.Selected == piece ? null : piece);
        }

        /// <summary>
        /// 12-03 버그: 조각을 선택한 뒤 다른 조각을 끌어 놓으면 앞 조각의 선택 효과가 남았다.
        /// 끌기 시작한 조각으로 선택을 옮긴다 (이미 선택한 조각이면 그대로).
        /// </summary>
        private void OnBoardPieceDragStarted(BoardPiece piece)
        {
            if (Actions == null || piece == null || Actions.Selected == null || Actions.Selected == piece) return;
            HideMessage();
            Actions.Select(piece);
        }

        /// <summary>선택한 조각이 머지로 사라지면 결과 조각을 선택한다 (사라진 조각에 선택이 남지 않게).</summary>
        private void OnBoardMerged(MergeEvent e)
        {
            if (Actions == null || Actions.Selected == null) return;
            if (Actions.Selected == e.Dragged || Actions.Selected == e.Target) Actions.Select(e.Result);
        }

        internal bool HasItemAt(int index) => Inventory != null && Inventory.Get(index) != null;

        /// <summary>12-10: 선반의 아이템을 누르면 보드 가운데에서 가장 가까운 빈칸으로 꺼낸다. 보드가 꽉 차면 토스트.</summary>
        public void OnSlotClicked(int index)
        {
            if (Actions == null || Inventory == null || Inventory.Get(index) == null) return;
            HideMessage();
            var result = InventoryTransfer.InventoryToNearestEmpty(Inventory, index, Actions.Board, BoardSetup.CenterCell(Actions.Board));
            if (result == TransferResult.BoardFull) Toast(BoardFullToast);
            else ShowResult(result);
            Actions.ClearSelection();
            RefreshUi();
        }

        /// <summary>토스트 (보드 화면 토스트가 있으면 그쪽, 없으면 패널 문구).</summary>
        public void Toast(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            LastToast = message;
            if (ToastHandler != null) { ToastHandler(message); return; }
            var gens = Application.isPlaying ? FindObjectOfType<CatMergeTown.Generators.BoardGeneratorController>() : null;
            if (gens != null) { gens.ShowNotice(message); return; }
            if (_messageText != null)
            {
                _messageText.text = message;
                _messageText.gameObject.SetActive(true);
                _messageText.transform.parent.gameObject.SetActive(true);
            }
        }

        internal void OnSlotDropped(int index, Vector2 screen, Camera cam)
        {
            if (Actions == null || board == null) return;
            var cell = board.CellAtScreen(screen, cam);
            if (!cell.HasValue) { RefreshUi(); return; } // 보드 밖 → 그대로 인벤토리에
            var result = InventoryTransfer.InventoryToBoard(Inventory, index, Actions.Board, cell.Value);
            ShowResult(result);
            Actions.ClearSelection();
            RefreshUi();
        }

        /// <summary>보드 조각을 놓을 때 인벤토리 칸 줄(열려 있을 때) 또는 하단 [인벤토리] 버튼 위면 보관을 시도한다. 그 위였으면 true (보드 판정 건너뜀).</summary>
        private bool HandleBoardDrop(BoardPiece piece, Vector2 screen, Camera cam)
        {
            if (Actions == null || _slotsRoot == null || !isActiveAndEnabled) return false;
            bool overSlots = _shown && RectTransformUtility.RectangleContainsScreenPoint(_slotsRoot, screen, cam);
            bool overButton = _inventoryButton != null && _inventoryButton.gameObject.activeInHierarchy &&
                              RectTransformUtility.RectangleContainsScreenPoint(_inventoryButton, screen, cam);
            if (!overSlots && !overButton) return false;
            var result = InventoryTransfer.BoardToInventory(Actions.Board, piece, Inventory);
            ShowResult(result);
            if (result == TransferResult.Moved)
            {
                Actions.ClearSelection();
                if (overButton && _inventoryButton != null) UiTween.Punch(_inventoryButton, 0.2f, 0.25f); // 쏙 들어갔다
            }
            return true; // 12-10: 가득 참·생산기 안내는 토스트로 (ShowResult)
        }

        private void OnStoreClicked()
        {
            if (Actions == null) return;
            ShowResult(Actions.StoreSelected());
            if (Actions.SelectedLocation != ItemLocation.Board) Actions.ClearSelection();
        }

        private void OnTakeOutClicked()
        {
            if (Actions == null) return;
            ShowResult(Actions.TakeOutSelected(BoardSetup.CenterCell(Actions.Board)));
            if (Actions.SelectedLocation != ItemLocation.Inventory) Actions.ClearSelection();
        }

        private void OnDiscardClicked()
        {
            if (Actions == null) return;
            HideMessage();
            Actions.RequestDiscard();
        }

        private void OnConfirmDiscard() => Actions?.ConfirmDiscard();

        private void OnCancelDiscard() => Actions?.CancelDiscard();

        private void ShowResult(TransferResult result)
        {
            string msg = null;
            switch (result)
            {
                case TransferResult.InventoryFull: msg = inventoryFullMessage; break;
                case TransferResult.Generator: msg = generatorMessage; break;
                case TransferResult.BoardFull: msg = boardFullMessage; break;
                case TransferResult.CellNotEmpty: msg = cellNotEmptyMessage; break;
            }
            if (msg == null) HideMessage();
            else Toast(msg);
        }

        private void HideMessage()
        {
            if (_messageText != null) _messageText.gameObject.SetActive(false);
        }

        // ───────── 표시 ─────────

        /// <summary>칸·버튼·팝업을 만든다 (이미 있으면 그대로). 테스트에서 Start 없이 부를 수 있다.</summary>
        public void BuildUi()
        {
            if (_slotsRoot != null) return;

            // 12-10: 패널(하단 띠)은 바탕 없이 두고, 칸은 화면 가운데 선반형 팝업 안에 만든다.
            BuildShelfPopup();

            var actions = NewRect("Actions", transform, new Vector2(0.02f, 1.04f), new Vector2(0.98f, 1.9f));
            CmtImage.CreateSlicedImage(actions.gameObject, panelSprite, panelColor).raycastTarget = false; // 떠 있는 버튼 줄 바탕
            _storeButton = NewButton(actions, "StoreButton", storeLabel, buttonSprite, buttonColor, new Vector2(0f, 0f), new Vector2(0.24f, 1f), OnStoreClicked);
            _takeOutButton = NewButton(actions, "TakeOutButton", takeOutLabel, buttonSprite, buttonColor, new Vector2(0f, 0f), new Vector2(0.24f, 1f), OnTakeOutClicked);
            _discardButton = NewButton(actions, "DiscardButton", discardLabel, discardButtonSprite, discardButtonColor, new Vector2(0.26f, 0f), new Vector2(0.5f, 1f), OnDiscardClicked);
            _messageText = NewText(actions, "Message", "", new Vector2(0.52f, 0f), new Vector2(1f, 1f));
            _messageText.alignment = TextAlignmentOptions.Right;
            _messageText.gameObject.SetActive(false);

            BuildPopup();
            RefreshUi();
        }

        /// <summary>
        /// 12-10 선반형 인벤토리 팝업: 뒤 딤드(누르면 닫힘) + 가운데 상자(제목·닫기) + 선반 바탕 + 선반 판자마다 4칸.
        /// 선반 그림이 나오기 전까지는 단색 바탕·판자로 그린다.
        /// </summary>
        private void BuildShelfPopup()
        {
            var canvas = GetComponentInParent<Canvas>();
            Transform parent = canvas != null ? canvas.rootCanvas.transform : transform;
            var dim = NewRect(ShelfPopupName, parent, Vector2.zero, Vector2.one);
            var dimImg = CmtImage.CreateSolidImage(dim, dimColor);
            var dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.targetGraphic = dimImg;
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(Close);
            _shelfPopup = dim.gameObject;
            // 튜토리얼 안내·생산기 토스트 위에 뜨도록 자기 캔버스 순서를 둔다 (증강 60 · 팝업 70 과 같은 층)
            var popupCanvas = dim.gameObject.AddComponent<Canvas>();
            popupCanvas.overrideSorting = true;
            popupCanvas.sortingOrder = ShelfSortingOrder;
            dim.gameObject.AddComponent<GraphicRaycaster>();

            _shelfBox = NewRect("Box", dim, new Vector2(0.05f, 0.17f), new Vector2(0.95f, 0.83f));
            CmtImage.CreateSlicedImage(_shelfBox, popupSprite != null ? popupSprite : panelSprite, panelColor); // 상자가 딤드 탭을 막는다
            var title = _shelfTitle = NewText(_shelfBox, "Title", inventoryLabel, new Vector2(0.2f, 0.9f), new Vector2(0.8f, 0.98f));
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.Center;
            _closeButton = NewButton(_shelfBox, "CloseButton", "X", buttonSprite, buttonColor,
                new Vector2(0.86f, 0.9f), new Vector2(0.97f, 0.98f), Close);

            var back = NewRect(ShelfBackName, _shelfBox, new Vector2(0.06f, 0.1f), new Vector2(0.94f, 0.88f));
            CmtImage.CreateSolidImage(back, shelfBackColor).raycastTarget = false;
            _slotsRoot = NewRect("Slots", back, Vector2.zero, Vector2.one);

            var hint = NewText(_shelfBox, "Hint", ShelfHint, new Vector2(0.06f, 0.02f), new Vector2(0.56f, 0.09f));
            // 12-11 5-7: 다이아로 칸 늘리기
            _buySlotButton = NewButton(_shelfBox, "BuySlotButton", "", buttonSprite, buttonColor, new Vector2(0.58f, 0.015f), new Vector2(0.94f, 0.095f), OnBuySlotClicked);
            _buySlotLabel = _buySlotButton.GetComponentInChildren<TMP_Text>(true);
            hint.alignment = TextAlignmentOptions.Center;
            _shelfPopup.SetActive(false);
        }

        private void BuildPopup()
        {
            var canvas = GetComponentInParent<Canvas>();
            Transform parent = canvas != null ? canvas.rootCanvas.transform : transform;
            var dim = NewRect("DiscardConfirmPopup", parent, Vector2.zero, Vector2.one);
            CmtImage.CreateSolidImage(dim, dimColor); // 뒤쪽 입력을 막는다 (단색 덮개)
            _popup = dim.gameObject;

            var box = NewRect("Box", dim, new Vector2(0.12f, 0.38f), new Vector2(0.88f, 0.62f));
            CmtImage.CreateSlicedImage(box, popupSprite, buttonColor);
            _popupText = NewText(box, "Text", "", new Vector2(0.05f, 0.38f), new Vector2(0.95f, 0.95f));
            NewButton(box, "CancelButton", cancelLabel, buttonSprite, slotColor, new Vector2(0.06f, 0.06f), new Vector2(0.47f, 0.32f), OnCancelDiscard);
            NewButton(box, "ConfirmButton", discardLabel, discardButtonSprite, discardButtonColor, new Vector2(0.53f, 0.06f), new Vector2(0.94f, 0.32f), OnConfirmDiscard);
            _popup.SetActive(false);
        }

        private void RebuildSlotsIfNeeded()
        {
            int capacity = Inventory != null ? Inventory.Capacity : 0;
            if (_slotImages.Count == capacity) return;
            foreach (var img in _slotImages) if (img != null) DestroySafe(img.gameObject);
            foreach (var b in _shelfBoards) if (b != null) DestroySafe(b);
            _slotImages.Clear();
            _slotContents.Clear();
            _shelfBoards.Clear();

            // 12-10 선반: 줄마다 판자 1개 + 칸 4개 (칸이 적어도 선반은 4줄 — 빈 선반이 "더 넣을 수 있다"를 보여 준다)
            int rows = Mathf.Max(MinShelfRows, Mathf.CeilToInt(capacity / (float)ShelfColumns));
            float rowH = 1f / rows;
            for (int r = 0; r < rows; r++)
            {
                float top = 1f - r * rowH;
                var plank = NewRect(ShelfBoardName, _slotsRoot, new Vector2(0f, top - rowH), new Vector2(1f, top - rowH * 0.86f));
                CmtImage.CreateSolidImage(plank, shelfBoardColor).raycastTarget = false;
                var edge = NewRect(ShelfBoardName, plank, new Vector2(0f, 0.7f), Vector2.one); // 판자 윗면 (밝게)
                CmtImage.CreateSolidImage(edge, Color.Lerp(shelfBoardColor, Color.white, 0.35f)).raycastTarget = false;
                _shelfBoards.Add(plank.gameObject);
            }
            for (int i = 0; i < capacity; i++)
            {
                int r = i / ShelfColumns, c = i % ShelfColumns;
                float top = 1f - r * rowH;
                float w = 1f / ShelfColumns;
                var slot = NewRect($"Slot_{i}", _slotsRoot, new Vector2(c * w, top - rowH * 0.86f), new Vector2((c + 1) * w, top - rowH * 0.08f));
                slot.offsetMin = new Vector2(10f, 0f);
                slot.offsetMax = new Vector2(-10f, 0f);
                var img = CmtImage.CreateSolidImage(slot, Color.clear); // 12-10: 칸 틀 없이 선반 위에 놓인 모양 (투명 = 입력 받는 곳)
                var content = NewRect("Content", slot, Vector2.zero, Vector2.one);
                CmtImage.CreateIconImage(content).raycastTarget = false; // 아이콘: RefreshUi 에서 채운다
                var label = NewText(content, "Label", "", Vector2.zero, Vector2.one);
                label.raycastTarget = false;
                slot.gameObject.AddComponent<InventorySlotView>().Init(this, i, content);
                _slotImages.Add(img);
                _slotContents.Add(content);
            }
        }

        /// <summary>다이아로 선반 칸 1개를 산다 (12-11 5-7).</summary>
        public void OnBuySlotClicked()
        {
            EnsureInventory();
            var result = InventorySlotShop.TryBuy(Inventory, Config);
            LastSlotBuyMessage = InventorySlotShop.Message(result);
            if (result == SlotBuyResult.Bought) Haptics.Light();
            RefreshUi();
        }

        /// <summary>인벤토리·선택 상태대로 칸·버튼·팝업 표시를 맞춘다.</summary>
        public void RefreshUi()
        {
            if (_slotsRoot == null) return;
            RebuildSlotsIfNeeded();
            if (_buySlotLabel != null) _buySlotLabel.text = InventorySlotShop.ButtonLabel(Inventory, Config);
            if (_buySlotButton != null) _buySlotButton.interactable = !InventorySlotShop.IsMaxed(Inventory, Config);
            if (_shelfPopup != null && _shelfPopup.activeSelf != IsOpen) _shelfPopup.SetActive(IsOpen);

            var selected = Actions?.Selected;
            for (int i = 0; i < _slotImages.Count; i++)
            {
                var piece = Inventory.Get(i);
                bool isSelected = piece != null && piece == selected;
                // 칸 그림이 있으면 흰색(원본), 선택하면 선택 색을 곱한다. 그림이 없으면 색 칸.
                _slotImages[i].color = isSelected ? new Color(1f, 0.8f, 0.45f, 0.45f) : Color.clear; // 12-10 선반: 칸 틀 없음
                var content = _slotContents[i];
                var icon = content.GetComponent<Image>();
                var label = content.GetComponentInChildren<TMP_Text>(true);
                var sprite = piece != null && board != null ? board.LoadSprite(piece) : null;
                CmtImage.ApplyIcon(icon, sprite); // 아이템·생산기 아이콘: Simple + Preserve Aspect, 없으면 끈다
                label.text = piece != null && (sprite == null || board.IsFallbackIcon(sprite)) ?(board != null ? board.DisplayName(piece) : piece.ToString()) : "";
            }

            if (board != null) board.SetHighlight(Actions != null && Actions.SelectedLocation == ItemLocation.Board ? selected : null);

            bool hasActions = Actions != null;
            _storeButton.gameObject.SetActive(hasActions && Actions.CanStoreSelected);
            _takeOutButton.gameObject.SetActive(hasActions && Actions.CanTakeOutSelected);
            // 생산기를 선택하면 버리기 버튼이 나타나지 않는다
            _discardButton.gameObject.SetActive(hasActions && Actions.CanDiscardSelected);
            // 떠 있는 버튼 줄: 누를 버튼이나 안내 문구가 있을 때만 보인다 (평소엔 보드를 가리지 않게)
            var actionsRow = _storeButton.transform.parent.gameObject;
            actionsRow.SetActive(_storeButton.gameObject.activeSelf || _takeOutButton.gameObject.activeSelf ||
                                 _discardButton.gameObject.activeSelf || (_messageText != null && _messageText.gameObject.activeSelf));

            bool confirming = hasActions && Actions.IsConfirmingDiscard;
            if (_popup != null)
            {
                if (confirming)
                {
                    var pending = Actions.PendingDiscard;
                    string pieceName = board != null ? board.DisplayName(pending) : pending.ToString();
                    _popupText.text = DiscardText(confirmFormat, pieceName);
                    _popup.transform.SetAsLastSibling();
                }
                _popup.SetActive(confirming);
            }
        }

        // ───────── UI 만들기 도우미 ─────────

        private RectTransform NewRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        /// <summary>
        /// 버리기 확인 문구: 이름의 첫 줄만 쓰고(단계 숫자 줄 제외) "을(를)" 을 받침에 맞게 바꾼다.
        /// 플레이테스트: "사과 1 / 을(를) 버릴까요?" 로 보였다.
        /// </summary>
        public static string DiscardText(string format, string pieceName)
        {
            string name = (pieceName ?? "").Split('\n')[0].Trim();
            string text = string.Format(format ?? "{0}", name);
            string josa = HasBatchim(name) ? "을" : "를";
            return text.Replace("\n을(를)", josa).Replace("을(를)", josa); // "사과\n을(를)" → "사과를"
        }

        /// <summary>마지막 글자가 한글이고 받침이 있으면 true (한글이 아니면 false → "를").</summary>
        public static bool HasBatchim(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            if (c < '가' || c > 0xD7A3) return false;
            return (c - 0xAC00) % 28 != 0;
        }

        private TMP_Text NewText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rt = NewRect(name, parent, anchorMin, anchorMax);
            var t = CmtText.Add(rt.gameObject, text, 44, Color.black);
            CmtText.Fit(t, TextSlots.InventoryText);
            CmtText.SetTruncate(t);
            return t;
        }

        private Button NewButton(Transform parent, string name, string label, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax,
            UnityEngine.Events.UnityAction onClick)
        {
            var rt = NewRect(name, parent, anchorMin, anchorMax);
            var img = CmtImage.CreateSlicedImage(rt, sprite, color);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(onClick);
            NewText(rt, "Label", label, Vector2.zero, Vector2.one);
            return button;
        }

        private static void DestroySafe(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
