using CatMergeTown.Orders;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Dialogue
{
    /// <summary>
    /// 주민 대사 표시 UI: 주민 스탠딩(없으면 실루엣) + 이름표 + 대사 1줄.
    /// T-098: 글자가 한 글자씩 나온다. 출력 중 화면을 누르면 전부 보이고, 다 보인 뒤(▼ 표시) 누르면 다음 줄 (마지막 줄이면 닫힌다).
    /// 시간이 지나도 다음 줄로 넘어가지 않는다 (DialogueTypewriter).
    /// T-094: 가십하버 느낌 — 화면 맨 아래까지 꽉 찬 상자, 이름표는 상자 맨 왼쪽 위, 주민은 상자 오른쪽 뒤에 반신으로 크게.
    /// 자식 UI 를 연결하지 않으면 처음 쓸 때 직접 만든다 (씬에는 빈 RectTransform 하나만 있으면 된다).
    /// 사용: Bind(orderService) → orderService.StartVillage() / TryDeliver(...) 하면 요청·감사 대사가 뜬다.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class NpcDialogueView : MonoBehaviour
    {
        [SerializeField] private DialogueDataSource dataSource;

        [Header("선택: 비워 두면 자동 생성")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text lineText;
        [Tooltip("다음 줄로 넘길 수 있을 때 보이는 표시 (비우면 ▼ 글자를 만든다)")]
        [SerializeField] private Graphic advanceMark;

        [Header("모양")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Color silhouetteColor = new Color(0.18f, 0.16f, 0.2f, 0.85f);
        [SerializeField] private Color panelColor = new Color(1f, 0.97f, 0.9f, 0.95f);
        [SerializeField] private int nameFontSize = 34;
        [SerializeField] private int lineFontSize = 38; // 12-05 폴리싱

        private DialogueDatabase _db;
        private OrderDialogueDirector _director;
        private bool _built;
        private readonly DialogueTypewriter _typer = new DialogueTypewriter();
        private float _markTime;
        private Vector2 _markBase;

        public DialogueDataSource DataSource
        {
            get => dataSource;
            set
            {
                dataSource = value;
                _db = null;
            }
        }

        public bool IsShowing { get; private set; }
        public DialogueLine CurrentLine { get; private set; }

        /// <summary>현재 대사에 스탠딩이 없어 실루엣으로 표시 중이다.</summary>
        public bool IsSilhouette { get; private set; }

        public string ShownName => nameText != null ? nameText.text : "";
        public string ShownText => lineText != null ? lineText.text : "";
        public Image Portrait => portrait;

        /// <summary>글자 출력 중이다 (이때 누르면 전부 보인다).</summary>
        public bool IsTyping => IsShowing && _typer.IsTyping;

        /// <summary>이번 줄 글자가 다 보였다 (이때 누르면 다음 줄).</summary>
        public bool IsLineComplete => IsShowing && _typer.IsComplete;

        /// <summary>지금 보이는 글자 수.</summary>
        public int VisibleChars => IsShowing ? _typer.VisibleChars : 0;

        /// <summary>다음 줄로 넘길 수 있다는 표시(▼)가 보인다.</summary>
        public bool IsAdvanceMarkVisible => advanceMark != null && advanceMark.gameObject.activeInHierarchy;

        /// <summary>글자 출력 속도 (초당 글자 수, DialogueDataSource.charsPerSecond).</summary>
        public float CharsPerSecond =>
            dataSource != null ? dataSource.charsPerSecond : DialogueDataSource.DefaultCharsPerSecond;
        public OrderDialogueDirector Director => _director;

        public DialogueDatabase Database
        {
            get
            {
                if (_db == null && dataSource != null)
                {
                    _db = DialogueDatabase.Load(dataSource);
                    foreach (var issue in _db.Issues) Debug.LogWarning(issue.ToString());
                }
                return _db;
            }
        }

        /// <summary>테스트·외부 로더용: 이미 읽은 대사 데이터를 쓴다.</summary>
        public void SetDatabase(DialogueDatabase db) => _db = db;

        /// <summary>주문 서비스에 연결한다. StartVillage 전에 부를 것.</summary>
        public void Bind(OrderService orders)
        {
            var db = Database;
            if (db == null)
            {
                Debug.LogError("[CatMergeTown] NpcDialogueView 에 DialogueDataSource 가 연결되지 않았다");
                return;
            }
            _director?.Dispose();
            _director = dataSource != null
                ? new OrderDialogueDirector(db, dataSource.requestExpression, dataSource.thanksExpression)
                : new OrderDialogueDirector(db);
            _director.QueueChanged += OnQueueChanged;
            _director.Bind(orders);
            EnsureBuilt();
            if (!IsShowing) Hide();
        }

        public void Unbind()
        {
            if (_director == null) return;
            _director.QueueChanged -= OnQueueChanged;
            _director.Dispose();
            _director = null;
            // 마을을 떠나면 떠 있던 대사도 닫는다. 남겨 두면 다음 마을 첫 화면에 이전 마을 대사가 그대로 보인다.
            if (IsShowing) Hide();
        }

        private void OnDestroy()
        {
            if (_director == null) return;
            _director.QueueChanged -= OnQueueChanged;
            _director.Dispose();
            _director = null;
        }

        private void OnQueueChanged()
        {
            if (!IsShowing) Next();
        }

        /// <summary>
        /// 화면 터치 1회 (대사 창 전체가 터치 영역). 글자 출력 중이면 전부 보이고, 다 보였으면 다음 줄로 (없으면 닫는다).
        /// </summary>
        public DialogueTapResult Tap()
        {
            if (!IsShowing || ApplyHold()) return DialogueTapResult.None;
            var result = _typer.Tap();
            if (result == DialogueTapResult.Advance) Next();
            else ApplyTyping();
            return result;
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        /// <summary>글자 출력 시간을 흘린다 (Update, 테스트에서는 직접). 다음 줄로는 넘어가지 않는다.</summary>
        public void Tick(float deltaSec)
        {
            if (!IsShowing || ApplyHold()) return;
            _typer.Tick(deltaSec);
            _markTime += Mathf.Max(0f, deltaSec);
            ApplyTyping();
        }

        private const float AdvanceMarkBob = 8f;

        /// <summary>보이는 글자 수와 ▼ 표시를 맞춘다.</summary>
        private void ApplyTyping()
        {
            if (lineText != null) lineText.maxVisibleCharacters = _typer.MaxVisibleCharacters;
            if (advanceMark == null) return;
            bool on = IsShowing && _typer.IsComplete;
            if (advanceMark.gameObject.activeSelf != on) advanceMark.gameObject.SetActive(on);
            if (!on) return;
            // 살짝 위아래로 움직여 "누르면 넘어간다" 를 알린다
            advanceMark.rectTransform.anchoredPosition =
                _markBase + new Vector2(0f, AdvanceMarkBob * Mathf.Abs(Mathf.Sin(_markTime * 4f)));
        }

        /// <summary>대기 중인 다음 대사를 보여 준다. 없으면 닫는다 (터치 판정 없이 바로 넘길 때).</summary>
        public void Next()
        {
            if (_director != null && _director.TryDequeue(out var line)) Show(line);
            else Hide();
        }

        /// <summary>대사 1줄을 바로 보여 준다.</summary>
        public void Show(DialogueLine line)
        {
            EnsureBuilt();
            CurrentLine = line;
            IsShowing = true;
            panel.SetActive(true);
            LayoutBottom();

            nameText.text = line.SpeakerName ?? "";
            lineText.text = line.Text ?? "";

            var sprite = dataSource != null ? dataSource.GetPortrait(line.NpcId, line.Expression) : null;
            ApplyPortrait(sprite);

            // T-098: 한 글자씩 — 넘김은 터치로만
            _typer.CharsPerSecond = CharsPerSecond;
            _typer.Begin(lineText.text);
            _markTime = 0f;
            ApplyTyping();
            ApplyHold();
        }

        // ───────── 잡아 두기 (T-099) ─────────

        /// <summary>
        /// T-099: true 인 동안 대사 창을 숨기고 글자 출력·터치를 멈춘다 (줄은 그대로 남는다).
        /// 섬 홈이 떠 있거나 섬 홈 튜토리얼(대사·[머지] 안내·보드 등장)이 도는 동안 — IslandHomeTutorialView 가 연결한다.
        /// 새 저장에서는 인트로 중에 마을 1 보드가 뒤에서 시작해 주문 1 요청 대사가 먼저 열린다. 터치로만 넘어가므로(T-098)
        /// 그대로 두면 보드가 열린 뒤 이미 다 출력된 줄이 남아 마을 1 튜토리얼 안내를 계속 가린다.
        /// 풀리면 지금 줄을 처음부터 한 글자씩 다시 보여 준다.
        /// </summary>
        public System.Func<bool> Hold { get; set; }

        /// <summary>대사 창이 지금 잡혀 있다 (Hold).</summary>
        public bool IsHeld => Hold != null && Hold();

        private bool _held;

        /// <summary>잡기 상태를 화면에 맞춘다. 잡혀 있으면 true. 풀리는 순간 지금 줄을 처음부터 다시 출력한다.</summary>
        private bool ApplyHold()
        {
            if (!IsShowing || panel == null) return false;
            bool held = IsHeld;
            if (held)
            {
                if (panel.activeSelf) panel.SetActive(false);
                _held = true;
                return true;
            }
            if (_held)
            {
                _held = false;
                panel.SetActive(true);
                LayoutBottom();
                _typer.Begin(lineText != null ? lineText.text : "");
                _markTime = 0f;
                ApplyTyping();
            }
            return false;
        }

        public void Hide()
        {
            EnsureBuilt();
            IsShowing = false;
            _held = false;
            _typer.Clear();
            ApplyTyping();
            panel.SetActive(false);
        }

        /// <summary>스프라이트가 없으면 실루엣(어두운 판)으로. 이름표는 항상 보인다.</summary>
        private void ApplyPortrait(Sprite sprite)
        {
            IsSilhouette = sprite == null;
            if (IsSilhouette) CmtImage.CreateSolidImage(portrait.gameObject, silhouetteColor); // 실루엣 판 (의도적인 단색)
            else CmtImage.ApplyIcon(portrait, sprite); // 스탠딩: Simple + Preserve Aspect
        }

        // ───────── 자동 생성 ─────────

        private void EnsureBuilt()
        {
            if (_built && panel != null && portrait != null && nameText != null && lineText != null) return;
            _built = true;
            var root = (RectTransform)transform;

            if (panel == null)
            {
                panel = NewChild("DialoguePanel", root, Vector2.zero, Vector2.one).gameObject;
                CmtImage.CreateSolidImage(panel, new Color(0f, 0f, 0f, 0.001f)); // 눌러서 넘기기용 (거의 투명)
                var button = panel.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => Tap()); // T-098: 출력 중 → 전부 보이기, 다 보임 → 다음 줄
            }
            var panelRt = (RectTransform)panel.transform;

            // T-094 (성엽님 B안, 가십하버 느낌): 화면 맨 아래까지 꽉 찬 대사 상자, 이름표는 상자 맨 왼쪽 위,
            // 주민은 상자 오른쪽 뒤에 반신으로 크게 선다 (아랫몸은 상자에 가려진다 → 초상이 상자보다 먼저 = 뒤에 그려진다).
            if (portrait == null)
            {
                var rt = NewChild("Portrait", panelRt, new Vector2(1f, 0f), new Vector2(1f, 0f));
                portrait = CmtImage.CreateIconImage(rt); // Show 에서 채운다
                portrait.raycastTarget = false;
            }

            RectTransform box = panelRt.Find("LineBox") as RectTransform;
            if (box == null)
            {
                box = NewChild("LineBox", panelRt, new Vector2(0f, 0f), new Vector2(1f, 0f));
                var img = CmtImage.CreateSlicedImage(box, panelSprite, panelColor);
                img.raycastTarget = false;
            }
            var boxImg = box.GetComponent<Image>();
            if (boxImg != null) boxImg.color = new Color(panelColor.r, panelColor.g, panelColor.b, 1f); // 불투명: 뒤에 선 주민 아랫몸을 가린다

            if (nameText == null)
            {
                // 이름표: 대사 상자 맨 왼쪽 위 (가운데 정렬 아님)
                var plate = NewChild("NamePlate", box, new Vector2(0f, 1f), new Vector2(0f, 1f));
                var plateImg = CmtImage.CreateSolidImage(plate, DialogueStyle.NamePlateColor); // 이름표 띠 (단색)
                plateImg.raycastTarget = false;
                nameText = NewText("Name", plate, nameFontSize, TextAnchor.MiddleCenter, Color.white);
            }

            if (lineText == null)
            {
                var area = NewChild("LineArea", box, new Vector2(0f, 0f), new Vector2(1f, 1f));
                lineText = NewText("Line", area, lineFontSize, TextAnchor.UpperLeft, new Color(0.25f, 0.18f, 0.14f, 1f));
                CmtText.Fit(lineText, TextSlots.DialogueLine);
            }

            if (advanceMark == null)
            {
                // 다음 줄 표시 ▼: 글자 영역 오른쪽 아래 (초상 왼쪽)
                var markRt = NewChild("AdvanceMark", box, new Vector2(1f, 0f), new Vector2(1f, 0f));
                var mark = CmtText.Add(markRt.gameObject, "▼", DialogueStyle.MarkSize, DialogueStyle.MarkColor,
                    TextAnchor.MiddleCenter);
                mark.enableAutoSizing = false;
                mark.raycastTarget = false;
                advanceMark = mark;
                markRt.gameObject.SetActive(false);
            }

            // 인스펙터로 연결한 글자도 게임 한글 폰트를 쓴다 (T-051)
            CmtText.Apply(nameText);
            CmtText.Apply(lineText);
            DialogueStyle.Name(nameText);
            DialogueStyle.Body(lineText);
            LayoutBottom();
        }

        [Header("T-094 대사 상자 배치 (캔버스 단위)")]
        [Tooltip("대사 상자 높이 (캔버스 단위)")]
        [SerializeField] private float boxHeight = 280f;
        [SerializeField] private Vector2 namePlateSize = new Vector2(240f, 76f);
        [SerializeField] private float namePlateLeft = 24f;
        [Tooltip("주민 초상 크기(정사각)와 상자 위로 보이는 높이 (나머지는 상자 뒤로 가려진다)")]
        [SerializeField] private float portraitSize = HalfBodyPortrait.Size; // 반신 규칙 하나 (T-093): 주문 카드 손님·인트로와 같은 크기
        [SerializeField] private float portraitVisible = HalfBodyPortrait.Visible;
        [Tooltip("글자 영역 가로 끝 (상자 너비 비율, 오른쪽은 초상 자리)")]
        [Range(0.4f, 0.97f)] [SerializeField] private float lineAreaRight = DialogueBoxSpec.TextRight;
        [Tooltip("다음 줄 표시(▼) 크기")]
        [SerializeField] private float advanceMarkSize = 40f;

        public const string LineBoxName = "LineBox";

        /// <summary>안전 영역 아래 끝에서 화면 아래 끝까지 거리 (캔버스 단위, 제스처 바·홈 바).</summary>
        private float BottomInset(RectTransform panelRt)
        {
            var top = SafeAreaMath.TopRect(panelRt);
            if (top == null || top == panelRt) return 0f;
            return Mathf.Max(0f, SafeAreaMath.RectIn(panelRt, top).yMin);
        }

        /// <summary>
        /// 12-08 피드백 "대사 창이 상황마다 다르다(맨 밑에 붙음, 글자는 절반 폭, ▼ 위치)" → 인트로·튜토리얼과 같은 규격(DialogueBoxSpec):
        /// 안전 영역 아래에서 띄운 상자, 이름표는 상자 왼쪽 위 탭, 글자는 상자 전체 폭, ▼ 는 상자 오른쪽 아래.
        /// 주민 반신은 상자 오른쪽 뒤에 서고 아랫몸은 상자에 가려진다.
        /// </summary>
        private void LayoutBottom()
        {
            if (panel == null) return;
            var panelRt = (RectTransform)panel.transform;
            var box = panelRt.Find(LineBoxName) as RectTransform;
            if (box == null) return;
            float inset = BottomInset(panelRt);
            float bottom = inset + DialogueBoxSpec.BottomMargin;
            box.anchorMin = new Vector2(DialogueBoxSpec.SideMargin, 0f);
            box.anchorMax = new Vector2(1f - DialogueBoxSpec.SideMargin, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.offsetMin = new Vector2(0f, bottom);
            box.offsetMax = new Vector2(0f, bottom + boxHeight);

            if (nameText != null && nameText.transform.parent is RectTransform plate && plate != box)
            {
                plate.anchorMin = DialogueBoxSpec.NamePlateMin;
                plate.anchorMax = DialogueBoxSpec.NamePlateMax;
                plate.pivot = new Vector2(0f, 0f);
                plate.offsetMin = plate.offsetMax = Vector2.zero;
            }
            if (lineText != null && lineText.transform.parent is RectTransform area && area != box)
            {
                area.anchorMin = new Vector2(DialogueBoxSpec.TextLeft, DialogueBoxSpec.TextBottom);
                area.anchorMax = new Vector2(lineAreaRight, DialogueBoxSpec.TextTop);
                area.offsetMin = area.offsetMax = Vector2.zero;
            }
            if (advanceMark != null && advanceMark.transform.parent == box)
            {
                var mrt = advanceMark.rectTransform;
                mrt.anchorMin = mrt.anchorMax = new Vector2(1f, 0f);
                mrt.pivot = new Vector2(1f, 0f);
                mrt.sizeDelta = new Vector2(advanceMarkSize, advanceMarkSize);
                _markBase = DialogueBoxSpec.MarkOffset;
                mrt.anchoredPosition = _markBase;
            }
            if (portrait != null)
            {
                var prt = (RectTransform)portrait.transform;
                prt.anchorMin = prt.anchorMax = new Vector2(1f, 0f);
                prt.pivot = new Vector2(1f, 0f);
                prt.sizeDelta = new Vector2(portraitSize, portraitSize);
                prt.anchoredPosition = new Vector2(-8f, bottom + boxHeight + portraitVisible - portraitSize);
            }
        }

        private Vector2 _laidOutFor = new Vector2(-1f, -1f);

        private void LateUpdate()
        {
            if (!IsShowing || panel == null) return;
            var top = SafeAreaMath.TopRect(panel.transform);
            var key = new Vector2(top != null ? top.rect.height : 0f, BottomInset((RectTransform)panel.transform));
            if ((key - _laidOutFor).sqrMagnitude < 0.01f) return;
            _laidOutFor = key;
            LayoutBottom();
        }

        private RectTransform NewChild(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        private TMP_Text NewText(string name, RectTransform parent, int size, TextAnchor anchor, Color color)
        {
            var rt = NewChild(name, parent, Vector2.zero, Vector2.one);
            var t = CmtText.Add(rt.gameObject, "", size, color, anchor);
            CmtText.SetTruncate(t);
            return t;
        }
    }
}
