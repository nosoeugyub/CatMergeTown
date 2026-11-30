using System.Collections.Generic;
using CatMergeTown.Board;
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
    /// 조작
    /// - 보드 조각을 인벤토리 칸 줄 위로 드래그 → 보관 (생산기·가득 참이면 원래 칸으로 돌아가고 안내)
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
        [SerializeField] private string takeOutLabel = "꺼내기";
        [SerializeField] private string discardLabel = "버리기";
        [SerializeField] private string cancelLabel = "취소";
        [SerializeField] private string confirmFormat = "{0}\n을(를) 버릴까요?\n버린 아이템은 되돌릴 수 없어요.";
        [SerializeField] private string inventoryFullMessage = "인벤토리가 가득 찼어요";
        [SerializeField] private string generatorMessage = "생산기는 넣을 수 없어요";
        [SerializeField] private string boardFullMessage = "보드가 가득 찼어요";
        [SerializeField] private string cellNotEmptyMessage = "빈칸에만 꺼낼 수 있어요";

        private RectTransform _slotsRoot;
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

        /// <summary>지금 보여야 하나: 보관 중인 아이템이 있거나, 선택·버튼·안내·팝업이 있거나, 보드 조각을 끌고 있을 때.</summary>
        public bool ShouldShow
        {
            get
            {
                if (Inventory != null && Inventory.Count > 0) return true;
                if (Actions != null && (Actions.Selected != null || Actions.IsConfirmingDiscard)) return true;
                if (_messageText != null && _messageText.gameObject.activeSelf) return true;
                if (board != null)
                    foreach (var v in board.PieceViews.Values)
                        if (v != null && v.IsDragging) return true; // 끌고 있으면 여기에 놓아 보관할 수 있게 보여 준다
                return false;
            }
        }

        private void Update()
        {
            if (_slotsRoot == null) return;
            bool show = ShouldShow;
            if (show == _shown) return;
            _shown = show;
            if (_group == null) _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = show; // 숨김 중에도 드래그 놓기 판정(화면 좌표)은 그대로 동작
            UiTween.Fade(_group, show ? 1f : 0f, 0.15f);
        }

        private void OnEnable() => ConnectToBoard();

        /// <summary>보드의 탭·놓기·모델 연결 이벤트를 받는다 (OnEnable 에서 부른다. 여러 번 불러도 한 번만 연결).</summary>
        public void ConnectToBoard()
        {
            EnsureInventory();
            if (board == null) return;
            board.ModelBound -= OnBoardModelBound;
            board.PieceClicked -= OnBoardPieceClicked;
            board.ModelBound += OnBoardModelBound;
            board.PieceClicked += OnBoardPieceClicked;
            board.ExternalDropHandler = HandleBoardDrop;
        }

        private void OnDisable()
        {
            if (board == null) return;
            board.ModelBound -= OnBoardModelBound;
            board.PieceClicked -= OnBoardPieceClicked;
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
            // 구매한 슬롯 수: 첫 테스트에는 구매 기능이 없어 0 (저장 작업에서 복원한다).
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

        internal bool HasItemAt(int index) => Inventory != null && Inventory.Get(index) != null;

        internal void OnSlotClicked(int index)
        {
            if (Actions == null) return;
            HideMessage();
            var piece = Inventory.Get(index);
            Actions.Select(piece == null || Actions.Selected == piece ? null : piece);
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

        /// <summary>보드 조각을 놓을 때 인벤토리 칸 줄 위면 보관을 시도한다. 칸 줄 위였으면 true (보드 판정 건너뜀).</summary>
        private bool HandleBoardDrop(BoardPiece piece, Vector2 screen, Camera cam)
        {
            if (Actions == null || _slotsRoot == null || !isActiveAndEnabled) return false;
            if (!RectTransformUtility.RectangleContainsScreenPoint(_slotsRoot, screen, cam)) return false;
            var result = InventoryTransfer.BoardToInventory(Actions.Board, piece, Inventory);
            ShowResult(result);
            if (result == TransferResult.Moved) Actions.ClearSelection();
            return true;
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
            else if (_messageText != null)
            {
                _messageText.text = msg;
                _messageText.gameObject.SetActive(true);
            }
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

            var bg = CmtImage.CreateSlicedImage(gameObject, panelSprite, panelColor);
            bg.raycastTarget = false;

            _slotsRoot = NewRect("Slots", transform, new Vector2(0.02f, 0.42f), new Vector2(0.98f, 0.98f));

            var actions = NewRect("Actions", transform, new Vector2(0.02f, 0.03f), new Vector2(0.98f, 0.38f));
            _storeButton = NewButton(actions, "StoreButton", storeLabel, buttonSprite, buttonColor, new Vector2(0f, 0f), new Vector2(0.24f, 1f), OnStoreClicked);
            _takeOutButton = NewButton(actions, "TakeOutButton", takeOutLabel, buttonSprite, buttonColor, new Vector2(0f, 0f), new Vector2(0.24f, 1f), OnTakeOutClicked);
            _discardButton = NewButton(actions, "DiscardButton", discardLabel, discardButtonSprite, discardButtonColor, new Vector2(0.26f, 0f), new Vector2(0.5f, 1f), OnDiscardClicked);
            _messageText = NewText(actions, "Message", "", new Vector2(0.52f, 0f), new Vector2(1f, 1f));
            _messageText.alignment = TextAlignmentOptions.Right;
            _messageText.gameObject.SetActive(false);

            BuildPopup();
            RefreshUi();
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
            _slotImages.Clear();
            _slotContents.Clear();

            for (int i = 0; i < capacity; i++)
            {
                float w = 1f / capacity;
                var slot = NewRect($"Slot_{i}", _slotsRoot, new Vector2(i * w, 0f), new Vector2((i + 1) * w, 1f));
                slot.offsetMin = new Vector2(6f, 0f);
                slot.offsetMax = new Vector2(-6f, 0f);
                var img = CmtImage.CreateSlicedImage(slot, slotSprite, slotColor); // 칸 배경 = 입력 받는 곳
                var content = NewRect("Content", slot, Vector2.zero, Vector2.one);
                CmtImage.CreateIconImage(content).raycastTarget = false; // 아이콘: RefreshUi 에서 채운다
                var label = NewText(content, "Label", "", Vector2.zero, Vector2.one);
                label.raycastTarget = false;
                slot.gameObject.AddComponent<InventorySlotView>().Init(this, i, content);
                _slotImages.Add(img);
                _slotContents.Add(content);
            }
        }

        /// <summary>인벤토리·선택 상태대로 칸·버튼·팝업 표시를 맞춘다.</summary>
        public void RefreshUi()
        {
            if (_slotsRoot == null) return;
            RebuildSlotsIfNeeded();

            var selected = Actions?.Selected;
            for (int i = 0; i < _slotImages.Count; i++)
            {
                var piece = Inventory.Get(i);
                bool isSelected = piece != null && piece == selected;
                // 칸 그림이 있으면 흰색(원본), 선택하면 선택 색을 곱한다. 그림이 없으면 색 칸.
                _slotImages[i].color = isSelected ? selectedSlotColor : slotSprite != null ? Color.white : slotColor;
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

            bool confirming = hasActions && Actions.IsConfirmingDiscard;
            if (_popup != null)
            {
                if (confirming)
                {
                    var pending = Actions.PendingDiscard;
                    string pieceName = board != null ? board.DisplayName(pending) : pending.ToString();
                    _popupText.text = string.Format(confirmFormat, pieceName.Replace("\n", " "));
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

        private TMP_Text NewText(Transform parent, string name, string text, Vector2 anchorMin, Vector2 anchorMax)
        {
            var rt = NewRect(name, parent, anchorMin, anchorMax);
            var t = CmtText.Add(rt.gameObject, text, 44, Color.black);
            CmtText.SetAutoSize(t, 8, 44);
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
