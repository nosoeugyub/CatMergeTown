using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Dialogue;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Tutorial
{
    /// <summary>
    /// 마을 1 튜토리얼 안내 화면과 입장 증강 안내 1줄 (T-025, 레벨 §5).
    /// - 보드 화면 위에 손가락(▼)·강조 테두리·안내 상자를 겹쳐 그린다. 대상: 1 주문 카드 → 2 밀 바구니 → 3 밀 → 4 납품 버튼 → 4-1 복구율 바.
    /// - 1단계(주문 소개)·4-1단계(복구율)는 안내 상자(화면 전체)를 눌러 넘긴다. 2~4단계는 안내한 조작만 다음으로 넘긴다 (TutorialFlow).
    ///   납품 단계 전에는 주문 패널을 막는다 (주문을 미리 내 단계를 건너뛰지 않게).
    /// - T-098: 안내 문구는 한 글자씩 나온다. 누르는 단계에서 출력 중 누르면 전부 보이고, 다 보인 뒤(▼ 표시) 누르면 다음 단계.
    ///   시간으로는 넘어가지 않는다 (DialogueTypewriter).
    /// - 주민 대사(NpcDialogueView)나 증강 화면이 떠 있는 동안에는 안내를 숨기고 글자 출력도 멈춘다.
    /// - 첫 증강 화면: 레벨 §5 안내 문구 + 리롤 설명 1줄. 입장 증강 화면: TutorialScript.entryHints (마을 2 1줄).
    /// 캔버스 바로 아래(전체 화면, 보드 화면 위)에 둔다. UI 는 처음 쓸 때 코드로 만든다.
    /// 메뉴 CatMergeTown/Setup/Add Tutorial To Main Scene 이 씬에 넣는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class TutorialGuideView : MonoBehaviour
    {
        public const string OverlayObjectName = "TutorialOverlay";

        [SerializeField] private BoardScreenController controller;
        [SerializeField] private AugmentSelectionView augmentView;
        [SerializeField] private TutorialScript script;

        private TutorialFlow _flow;
        private BoardScreenController _subscribed;
        private AugmentSelectionView _subscribedAugment;
        private CanvasGroup _orderPanelGroup;
        private float _time;

        // UI
        private RectTransform _root;
        private Button _tapCatcher;
        private RectTransform _box;
        private TMP_Text _speaker;
        private TMP_Text _text;
        private RectTransform _highlight;
        private RectTransform _finger;
        private Image _tapImage;
        private TMP_Text _advanceMark;
        private readonly DialogueTypewriter _typer = new DialogueTypewriter();

        /// <summary>주문 소개 단계 탭 덮개 색 (화면을 살짝 어둡게).</summary>
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.7f); // 12-11 아트 A26: 대상만 뚫린 딤이라 더 진하게 (0.25 → 0.7). 리니어 색 공간이라 0.55 는 화면에서 30% 만 어두워 보였다 (캡처 픽셀 확인) → 0.7 ≈ 42%
        private readonly Image[] _dims = new Image[4]; // 위·아래·왼쪽·오른쪽
        private bool _dimOn;
        private static readonly string[] DimNames = { "DimTop", "DimBottom", "DimLeft", "DimRight" };

        /// <summary>복구율 단계 탭 덮개 색: 복구 연출이 보이도록 거의 투명 (누르기만 받는다).</summary>
        private static readonly Color ClearColor = new Color(0f, 0f, 0f, 0.001f);

        public BoardScreenController Controller
        {
            get => controller;
            set
            {
                if (controller == value) return;
                Unsubscribe();
                controller = value;
                if (isActiveAndEnabled) Subscribe();
            }
        }

        public AugmentSelectionView AugmentView
        {
            get => augmentView;
            set
            {
                if (augmentView == value) return;
                Unsubscribe();
                augmentView = value;
                if (isActiveAndEnabled) Subscribe();
            }
        }

        public TutorialScript Script
        {
            get => script != null ? script : TutorialScript.DefaultInstance;
            set => script = value;
        }

        /// <summary>지금 마을의 튜토리얼 진행 (튜토리얼 마을이 아니면 IsActive false).</summary>
        public TutorialFlow Flow => _flow;

        public bool IsOverlayVisible => _root != null && _root.gameObject.activeSelf;
        public string ShownText => IsOverlayVisible && _text != null ? _text.text : "";
        public string ShownSpeaker => IsOverlayVisible && _speaker != null ? _speaker.text : "";
        public bool IsFingerVisible => IsOverlayVisible && _finger != null && _finger.gameObject.activeSelf;
        public bool IsTapCatcherActive => IsOverlayVisible && _tapCatcher != null && _tapCatcher.gameObject.activeSelf;

        /// <summary>안내 문구 글자 출력 중이다.</summary>
        public bool IsTyping => IsOverlayVisible && _typer.IsTyping;

        /// <summary>안내 문구가 다 보였다.</summary>
        public bool IsTextComplete => IsOverlayVisible && _typer.IsComplete;

        /// <summary>지금 보이는 안내 글자 수.</summary>
        public int VisibleChars => IsOverlayVisible ? _typer.VisibleChars : 0;

        /// <summary>눌러서 넘길 수 있다는 표시(▼)가 보인다.</summary>
        public bool IsAdvanceMarkVisible => IsOverlayVisible && _advanceMark != null && _advanceMark.gameObject.activeSelf;

        /// <summary>손가락·강조가 가리키는 대상 (없으면 null).</summary>
        public RectTransform HighlightTarget { get; private set; }

        public RectTransform HighlightRect => _highlight;

        /// <summary>납품 단계 전이라 주문 패널을 막고 있다.</summary>
        public bool IsOrderPanelBlocked => _orderPanelGroup != null && !_orderPanelGroup.interactable;

        // ───────── 연결 ─────────

        private void OnEnable() => Subscribe();

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            _flow?.Dispose();
            _flow = null;
        }

        /// <summary>보드 화면·증강 화면에 연결한다 (EditMode 테스트는 직접 부른다). 이미 시작한 마을이 있으면 바로 붙는다.</summary>
        public void Subscribe()
        {
            if (controller != null && _subscribed != controller)
            {
                controller.VillageStarted += OnVillageStarted;
                _subscribed = controller;
                if (controller.Orders != null) OnVillageStarted(controller);
            }
            if (augmentView != null && _subscribedAugment != augmentView)
            {
                augmentView.Opened += OnAugmentOpened;
                _subscribedAugment = augmentView;
                if (augmentView.IsOpen) OnAugmentOpened(augmentView.CurrentRequest);
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed != null) _subscribed.VillageStarted -= OnVillageStarted;
            _subscribed = null;
            if (_subscribedAugment != null) _subscribedAugment.Opened -= OnAugmentOpened;
            _subscribedAugment = null;
        }

        private void OnVillageStarted(BoardScreenController c)
        {
            if (_flow != null)
            {
                _flow.StepChanged -= OnStepChanged;
                _flow.Dispose();
            }
            var store = c.TutorialStore ?? (Application.isPlaying
                ? new PlayerPrefsTutorialProgressStore()
                : (ITutorialProgressStore)new MemoryTutorialProgressStore());
            _flow = new TutorialFlow(Script, store) { AugmentHold = c.SetAugmentScreenHold };
            _flow.StepChanged += OnStepChanged;
            var board = c.Board;
            _flow.Bind(board != null ? board.VillageId : null, board != null ? board.Model : null, c.Orders, c.AugmentTriggers,
                FindGenerators(c));
            // 마을 연결 중(EnterVillage — 저장 복원)에 증강 화면이 먼저 열렸으면 새 진행 기준으로 안내를 다시 넣는다.
            if (augmentView != null && augmentView.IsOpen) OnAugmentOpened(augmentView.CurrentRequest);
            else Refresh();
        }

        private static GeneratorService FindGenerators(BoardScreenController c)
        {
            var gen = c != null && c.Board != null ? c.Board.GetComponent<BoardGeneratorController>() : null;
            return gen != null ? gen.Service : null;
        }

        private void OnStepChanged(TutorialStep step) => Refresh();

        // ───────── 증강 화면 안내 ─────────

        private void OnAugmentOpened(AugmentRequest request)
        {
            if (augmentView == null) return;
            string guide = GuideFor(request);
            if (!string.IsNullOrEmpty(guide)) augmentView.SetGuide(guide);
            // 12-08 피드백: 첫 튜토리얼 카드 화면은 하나를 고르게 유도 (첫 카드만 반짝 + 손가락, 리롤 숨김)
            if (IsTutorialAugment(request)) augmentView.SetForcedPick(0);
            Refresh();
        }

        /// <summary>튜토리얼 첫 증강 화면이다.</summary>
        public bool IsTutorialAugment(AugmentRequest request) =>
            _flow != null && _flow.IsActive && _flow.Step == TutorialStep.AugmentIntro && request.VillageId == Script.villageId;

        /// <summary>증강 화면 안내 문구: 튜토리얼 첫 증강(안내) 또는 마을 첫 증강 안내 1줄.</summary>
        public string GuideFor(AugmentRequest request)
        {
            if (_flow != null && _flow.IsActive && _flow.Step == TutorialStep.AugmentIntro && request.VillageId == Script.villageId)
            {
                var config = controller != null && controller.Board != null && controller.Board.Database != null
                    ? controller.Board.Database.Config
                    : null;
                return Script.FormatAugmentIntro(config != null ? config.rerollPerVillage : 1);
            }
            // 12-06: 입장 증강 삭제 → 그 마을 첫 증강 화면에 안내 1줄 (장착 칸 설명)
            return request.Sequence == 1 ? Script.GetEntryHint(request.VillageId) : null;
        }

        // ───────── 매 프레임 ─────────

        private void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>안내를 갱신하고 글자 출력 시간을 흘린다 (Update, 테스트에서는 직접). 시간으로 단계를 넘기지는 않는다 (T-098).</summary>
        public void Tick(float deltaSec)
        {
            _time += Mathf.Max(0f, deltaSec);
            if (_flow != null && _flow.IsActive && _flow.Generators == null) _flow.AttachGenerators(FindGenerators(controller));
            if (IsOverlayVisible && !IsInterrupted()) _typer.Tick(deltaSec);
            Refresh();
        }

        /// <summary>주민 대사·증강 화면이 떠 있다 → 안내를 숨기고 기다린다.</summary>
        private bool IsInterrupted()
        {
            if (Hold != null && Hold()) return true; // T-097: 섬 홈 안내·보드 등장이 끝날 때까지
            var dialogue = controller != null ? controller.Dialogue : null;
            if (dialogue != null && dialogue.IsShowing) return true;
            return augmentView != null && augmentView.IsOpen;
        }

        /// <summary>
        /// T-097: true 를 돌려주는 동안 안내를 숨기고 글자 출력도 멈춘다 (섬 홈 튜토리얼·로비가 떠 있는 동안·보드 등장 중).
        /// </summary>
        public System.Func<bool> Hold { get; set; }

        /// <summary>안내가 지금 잡혀 있다 (Hold).</summary>
        public bool IsHeld => Hold != null && Hold();

        /// <summary>지금 단계 안내 문구를 처음부터 다시 한 글자씩 보여 준다 (T-097: 보드 등장 뒤 첫 단계 시작).</summary>
        public void RestartText()
        {
            _typer.Clear();
            Refresh();
        }

        /// <summary>1단계를 글자 출력과 상관없이 바로 넘긴다 (디버그·기존 호출용). 화면 터치는 <see cref="Tap"/>.</summary>
        public bool TapIntro() => _flow != null && _flow.ConfirmOrderIntro();

        /// <summary>
        /// 안내 상자(화면 전체 탭 영역) 터치 1회 (T-098). 누르는 단계(주문 소개·복구율)에서만 받는다.
        /// 글자 출력 중이면 전부 보이고(RevealedAll), 다 보였으면 다음 단계로 넘긴다(Advance).
        /// </summary>
        public DialogueTapResult Tap()
        {
            if (_flow == null || !_flow.IsTapStep || !IsOverlayVisible || IsInterrupted()) return DialogueTapResult.None;
            var result = _typer.Tap();
            if (result == DialogueTapResult.Advance) _flow.ConfirmTapStep();
            Refresh();
            return result;
        }

        // ───────── 그리기 ─────────

        public void Refresh()
        {
            BuildUi();
            bool active = _flow != null && _flow.IsActive;
            ApplyOrderPanelBlock(active && _flow.BlocksDelivery);

            var step = active ? _flow.Step : TutorialStep.Done;
            bool boardStep = step >= TutorialStep.OrderIntro && step <= TutorialStep.RestoreFx;
            bool show = active && boardStep && !IsInterrupted();
            _root.gameObject.SetActive(show);
            if (!show)
            {
                HighlightTarget = null;
                return;
            }

            string text = _flow.CurrentText;
            if (_typer.Text != text)
            {
                _typer.CharsPerSecond = Script.charsPerSecond;
                _typer.Begin(text); // 새 안내 → 처음부터 한 글자씩
            }
            _text.text = text;
            _speaker.text = step == TutorialStep.OrderIntro ? IntroSpeaker() : "";
            _speaker.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(_speaker.text));
            bool tapStep = _flow.IsTapStep;
            _tapCatcher.gameObject.SetActive(tapStep);
            _tapImage.color = ClearColor; // 12-11 아트 A26: 덮개 자체는 탭만 받고, 어둡게는 대상 둘레 4장이 한다
            _dimOn = step != TutorialStep.RestoreFx;
            ApplyTyping(tapStep);

            HighlightTarget = FindTarget(step);
            PlaceHighlight(HighlightTarget, step != TutorialStep.RestoreFx);
            PlaceDim();
            PlaceBox(step);
        }

        /// <summary>
        /// 레이아웃 테스트용 (T-049): 튜토리얼 진행과 상관없이 step 단계처럼 target 을 강조하고 안내 상자를 배치해 보여 준다.
        /// 플레이 중에는 다음 Refresh 가 실제 진행 상태로 되돌린다.
        /// </summary>
        public void ShowLayoutPreview(TutorialStep step, string speaker, string text, RectTransform target)
        {
            BuildUi();
            _root.gameObject.SetActive(true);
            _text.text = text ?? "";
            _typer.CharsPerSecond = 0f;
            _typer.Begin(_text.text); // 미리보기는 전부 보인다
            _speaker.text = speaker ?? "";
            _speaker.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(_speaker.text));
            bool tapStep = step == TutorialStep.OrderIntro || step == TutorialStep.RestoreFx;
            _tapCatcher.gameObject.SetActive(tapStep);
            _tapImage.color = ClearColor; // 12-11 아트 A26: 덮개 자체는 탭만 받고, 어둡게는 대상 둘레 4장이 한다
            _dimOn = step != TutorialStep.RestoreFx;
            ApplyTyping(tapStep);
            HighlightTarget = target;
            PlaceHighlight(target, step != TutorialStep.RestoreFx);
            PlaceDim();
            PlaceBox(step);
        }

        /// <summary>안내 상자·이름표·손가락·강조 테두리 RectTransform (T-049 레이아웃 확인용, BuildUi 전에는 null).</summary>
        public RectTransform BoxRect => _box;
        public RectTransform NamePlateRect => _speaker != null ? (RectTransform)_speaker.transform.parent : null;
        public RectTransform FingerRect => _finger;

        /// <summary>보이는 글자 수와 ▼ 표시 (누르는 단계에서 글자가 다 보였을 때만).</summary>
        private void ApplyTyping(bool tapStep)
        {
            _text.maxVisibleCharacters = _typer.MaxVisibleCharacters;
            bool mark = tapStep && _typer.IsComplete;
            _advanceMark.gameObject.SetActive(mark);
            if (mark)
                _advanceMark.rectTransform.anchoredPosition =
                    new Vector2(-12f, 10f + TutorialBoxLayout.FingerBob * 0.5f * Mathf.Abs(Mathf.Sin(_time * 4f)));
        }

        private string IntroSpeaker()
        {
            if (!string.IsNullOrEmpty(Script.orderIntroSpeaker)) return Script.orderIntroSpeaker;
            var order = controller != null && controller.Orders != null ? controller.Orders.Progress.GetOrder(Script.orderNo) : null;
            if (order == null) return "";
            var db = controller.Dialogue != null ? controller.Dialogue.Database : null;
            return db != null ? db.GetDisplayName(order.NpcId) : order.NpcId;
        }

        private RectTransform FindTarget(TutorialStep step)
        {
            if (controller == null) return null;
            switch (step)
            {
                case TutorialStep.OrderIntro: return OrderCard(false);
                case TutorialStep.Deliver: return OrderCard(true);
                case TutorialStep.TapGenerator:
                    return _flow != null && _flow.NeedsAssembly
                        ? PieceView(p => p.IsFragment && p.GenId == Script.generatorId) // 12-10 조각 조립 안내
                        : PieceView(p => p.IsGenerator && !p.IsFragment && p.GenId == Script.generatorId);
                case TutorialStep.Merge: return PieceView(p => p.IsItem && p.Item.Tier == 1);
                case TutorialStep.RestoreFx:
                    return controller.Hud != null && controller.Hud.GoldText != null
                        ? controller.Hud.GoldText.rectTransform
                        : null;
                default: return null;
            }
        }

        private RectTransform OrderCard(bool deliverButton)
        {
            var panel = controller.OrderPanel;
            if (panel == null) return null;
            foreach (var card in panel.Cards)
            {
                if (card == null || card.OrderNo != Script.orderNo || card.Root == null || !card.Root.activeInHierarchy) continue;
                if (deliverButton && card.DeliverButton != null) return (RectTransform)card.DeliverButton.transform;
                return (RectTransform)card.Root.transform;
            }
            return null;
        }

        private RectTransform PieceView(System.Func<BoardPiece, bool> match)
        {
            var board = controller.Board;
            if (board == null || board.PieceViews == null) return null;
            RectTransform best = null;
            int bestId = int.MaxValue;
            foreach (var kv in board.PieceViews)
            {
                var v = kv.Value;
                if (v == null || v.Piece == null || !match(v.Piece) || v.IsDragging) continue;
                if (kv.Key < bestId)
                {
                    bestId = kv.Key;
                    best = (RectTransform)v.transform;
                }
            }
            return best;
        }

        private void PlaceHighlight(RectTransform target, bool showFinger)
        {
            bool on = target != null;
            _highlight.gameObject.SetActive(on);
            _finger.gameObject.SetActive(on && showFinger);
            if (!on) return;

            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 min = _root.InverseTransformPoint(corners[0]);
            Vector2 max = _root.InverseTransformPoint(corners[2]);
            float pulse = 1f + TutorialBoxLayout.HighlightPulse * Mathf.Sin(_time * 6f);
            Vector2 center = (min + max) * 0.5f;
            Vector2 size = (max - min) * pulse + TutorialBoxLayout.HighlightPadding;
            _highlight.anchorMin = _highlight.anchorMax = new Vector2(0.5f, 0.5f);
            _highlight.anchoredPosition = center - RootCenterOffset();
            _highlight.sizeDelta = size;

            float bob = TutorialBoxLayout.FingerBob * Mathf.Sin(_time * 5f);
            _finger.anchorMin = _finger.anchorMax = new Vector2(0.5f, 0.5f);
            _finger.anchoredPosition = new Vector2(center.x, max.y + TutorialBoxLayout.FingerGap + bob) - RootCenterOffset();
        }

        /// <summary>
        /// 12-11 아트 A26: 화면 전체 딤 → 강조 테두리 안만 뚫린 딤. 덮개(TapCatcher) 좌표로 구멍을 구해 둘레 4장을 놓는다.
        /// 강조 대상이 없으면 위 장 하나가 화면 전체를 덮는다.
        /// </summary>
        private void PlaceDim()
        {
            if (_dims[0] == null) return;
            var tap = (RectTransform)_tapCatcher.transform;
            var r = tap.rect;
            bool hole = _highlight.gameObject.activeSelf;
            Vector2 lo = r.min, hi = r.min;
            if (hole)
            {
                var c = new Vector3[4];
                _highlight.GetWorldCorners(c);
                lo = tap.InverseTransformPoint(c[0]);
                hi = tap.InverseTransformPoint(c[2]);
                lo = Vector2.Max(lo, r.min); hi = Vector2.Min(hi, r.max);
            }
            for (int i = 0; i < _dims.Length; i++)
            {
                _dims[i].color = DimColor;
                _dims[i].gameObject.SetActive(_dimOn && (hole || i == 0));
            }
            if (!_dimOn) return;
            if (!hole)
            {
                Set(_dims[0], Vector2.zero, Vector2.zero);
                return;
            }
            float bottom = lo.y - r.yMin, top = r.yMax - hi.y, left = lo.x - r.xMin, right = r.xMax - hi.x;
            Set(_dims[0], new Vector2(0f, r.height - top), Vector2.zero);                      // 위: 구멍 위쪽 전부
            Set(_dims[1], Vector2.zero, new Vector2(0f, -(r.height - bottom)));               // 아래: 구멍 아래쪽 전부
            Set(_dims[2], new Vector2(0f, bottom), new Vector2(-(r.width - left), -top));      // 왼쪽: 구멍 높이만
            Set(_dims[3], new Vector2(r.width - right, bottom), new Vector2(0f, -top));        // 오른쪽
        }

        private static void Set(Image img, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        // anchoredPosition 은 부모 가운데 기준 → InverseTransformPoint(피벗 기준) 와 맞춘다.
        private Vector2 RootCenterOffset() => _root.rect.center;

        private void PlaceBox(TutorialStep step)
        {
            // T-090: 보드가 주문 카드 바로 아래로 올라와 가운데(0.42)에 두면 강조 칸·화살표를 가린다.
            //  - 주문 소개: 주문 카드 바로 아래
            //  - 보드 단계: 보드 맨 아래(하단 바 바로 위). 강조 칸이 그 높이에 있으면 주문 카드 바로 아래로
            //  - 복구율 단계: 위쪽 대표 장소 아래 (그대로)
            // 위치 값은 TutorialScript(boxBottomY 0.10 · boxUnderOrdersY 0.44 · boxRestoreY 0.58 · boxHeight 0.1), 규칙은 TutorialBoxLayout.ChooseY.
            // 앵커는 안전 영역(튜토리얼 화면 루트) 비율이라 16:9~20:9 어디서나 안전 영역 안에 있다 (T-049).
            var s = Script;
            float? highlightBottom = null;
            float height = _root != null ? _root.rect.height : 0f;
            if (_highlight.gameObject.activeSelf && height > 1f)
            {
                float cy = 0.5f + _highlight.anchoredPosition.y / height;
                float half = _highlight.sizeDelta.y * 0.5f / height;
                highlightBottom = cy - half;
            }
            float y = TutorialBoxLayout.ChooseY(s, step, highlightBottom, OrdersBottom01(step, highlightBottom));
            TutorialBoxLayout.BoxAnchors(s, y, out var min, out var max);
            _box.anchorMin = min;
            _box.anchorMax = max;
            _box.offsetMin = _box.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// 주문 카드(주문 영역) 아래 경계 (튜토리얼 화면 루트 높이 비율). 주문 패널이 있으면 그 사각형,
        /// 없으면(미리보기) 주문 소개 단계의 강조 대상 아래쪽. 모르면 null.
        /// </summary>
        private float? OrdersBottom01(TutorialStep step, float? highlightBottom)
        {
            var panel = controller != null ? controller.OrderPanel : null;
            var prt = panel != null ? panel.transform as RectTransform : null;
            if (prt != null && _root != null && _root.rect.height > 1f)
            {
                var c = new Vector3[4];
                prt.GetWorldCorners(c);
                float localY = _root.InverseTransformPoint(c[0]).y - _root.rect.yMin;
                return localY / _root.rect.height;
            }
            if ((step == TutorialStep.OrderIntro || step == TutorialStep.Deliver) && highlightBottom.HasValue) return highlightBottom;
            return null;
        }

        private void ApplyOrderPanelBlock(bool block)
        {
            var panel = controller != null ? controller.OrderPanel : null;
            if (panel == null) return;
            if (_orderPanelGroup == null || _orderPanelGroup.gameObject != panel.gameObject)
            {
                if (!block) return;
                _orderPanelGroup = panel.GetComponent<CanvasGroup>();
                if (_orderPanelGroup == null) _orderPanelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }
            _orderPanelGroup.interactable = !block;
            _orderPanelGroup.blocksRaycasts = !block;
        }

        // ───────── UI 만들기 ─────────

        public void BuildUi()
        {
            if (_root != null) return;
            var s = Script;
            _root = AdUi.Stretch(OverlayObjectName, transform);

            // 1단계: 화면 전체를 눌러 넘긴다 (거의 투명)
            // 화면 전체 반투명 덮개 + 탭 (단색, 버튼 틀 아님)
            var tapRt = AdUi.Stretch("TapCatcher", _root);
            FullBleedRect.Attach(tapRt); // 노치·홈 바 아래까지 덮는다 (T-049)
            _tapImage = CmtImage.CreateSolidImage(tapRt, DimColor);
            _tapCatcher = tapRt.gameObject.AddComponent<Button>();
            _tapCatcher.targetGraphic = _tapImage;
            _tapCatcher.transition = Selectable.Transition.None;
            _tapCatcher.onClick.AddListener(() => Tap()); // T-098: 출력 중 → 전부 보이기, 다 보임 → 다음 단계
            for (int i = 0; i < _dims.Length; i++)
            {
                _dims[i] = CmtImage.CreateSolidImage(AdUi.Stretch(DimNames[i], tapRt), DimColor); // 대상 둘레 어둡게 (12-11 A26)
                _dims[i].raycastTarget = false;
            }

            _highlight = AdUi.Rect("Highlight", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            const float t = 8f;
            Bar("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -t), Vector2.zero, s.highlightColor);
            Bar("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, t), s.highlightColor);
            Bar("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(t, 0f), s.highlightColor);
            Bar("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-t, 0f), Vector2.zero, s.highlightColor);

            _finger = AdUi.Rect("Finger", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _finger.sizeDelta = TutorialBoxLayout.FingerSize;
            if (s.fingerSprite != null)
            {
                var img = CmtImage.CreateIconImage(_finger, s.fingerSprite, Color.white);
                img.raycastTarget = false;
            }
            else
            {
                var arrow = AdUi.Text(AdUi.Stretch("Arrow", _finger), "▼", 96, s.highlightColor);
                arrow.raycastTarget = false;
                // TMP 글자에는 UI.Outline 이 듣지 않으므로 TMP 외곽선(머티리얼 변형)을 쓴다.
                arrow.outlineColor = new Color(0f, 0f, 0f, 0.6f);
                arrow.outlineWidth = 0.2f;
            }

            TutorialBoxLayout.BoxAnchors(s, s.boxBottomY, out var boxMin, out var boxMax);
            _box = AdUi.Rect("Box", _root, boxMin, boxMax);
            var bg = CmtImage.CreateSlicedImage(_box, s.boxSprite, new Color(1f, 0.97f, 0.9f, 0.96f)); // ui_panel: Sliced
            bg.raycastTarget = false;
            _text = AdUi.Text(AdUi.Rect("Text", _box, new Vector2(DialogueBoxSpec.TextLeft, DialogueBoxSpec.TextBottom), new Vector2(DialogueBoxSpec.TextRight, DialogueBoxSpec.TextTop)), "", 36,
                new Color(0.25f, 0.18f, 0.14f, 1f));
            CmtText.Fit(_text, TextSlots.TutorialText);
            DialogueStyle.Body(_text); // 12-05 대화창 폴리싱
            _text.alignment = TextAlignmentOptions.MidlineLeft; // 12-08: 모든 대사 상자 왼쪽 정렬 (주문 대사·인트로와 같게)
            _text.raycastTarget = false;

            var plate = AdUi.Rect("NamePlate", _box, TutorialBoxLayout.NamePlateMin, TutorialBoxLayout.NamePlateMax);
            CmtImage.CreateSolidImage(plate, DialogueStyle.NamePlateColor).raycastTarget = false; // 이름표 띠 (단색)
            _speaker = AdUi.Text(AdUi.Stretch("Name", plate), "", 30, Color.white);
            DialogueStyle.Name(_speaker);
            _speaker.raycastTarget = false;

            // 다음으로 넘길 수 있다는 표시 ▼ (상자 오른쪽 아래)
            var markRt = AdUi.Rect("AdvanceMark", _box, new Vector2(1f, 0f), new Vector2(1f, 0f));
            markRt.pivot = new Vector2(1f, 0f);
            markRt.sizeDelta = new Vector2(40f, 40f);
            _advanceMark = AdUi.Text(markRt, "▼", 30, new Color(0.77f, 0.38f, 0.24f, 1f));
            _advanceMark.enableAutoSizing = false;
            _advanceMark.raycastTarget = false;
            markRt.gameObject.SetActive(false);

            _root.gameObject.SetActive(false);
        }

        private void Bar(string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color color)
        {
            var rt = AdUi.Rect(name, _highlight, aMin, aMax);
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            CmtImage.CreateSolidImage(rt, color).raycastTarget = false; // 강조 테두리 막대 (단색)
        }
    }
}
