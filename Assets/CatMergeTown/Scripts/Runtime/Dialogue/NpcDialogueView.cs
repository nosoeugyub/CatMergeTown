using CatMergeTown.Orders;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Dialogue
{
    /// <summary>
    /// 주민 대사 표시 UI: 주민 스탠딩(없으면 실루엣) + 이름표 + 대사 1줄. 화면을 누르면 다음 대사로 넘어간다.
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

        [Header("모양")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Color silhouetteColor = new Color(0.18f, 0.16f, 0.2f, 0.85f);
        [SerializeField] private Color panelColor = new Color(1f, 0.97f, 0.9f, 0.95f);
        [SerializeField] private int nameFontSize = 34;
        [SerializeField] private int lineFontSize = 38;

        private DialogueDatabase _db;
        private OrderDialogueDirector _director;
        private bool _built;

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
        }

        private void OnDestroy() => Unbind();

        private void OnQueueChanged()
        {
            if (!IsShowing) Next();
        }

        /// <summary>대기 중인 다음 대사를 보여 준다. 없으면 닫는다.</summary>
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
        }

        public void Hide()
        {
            EnsureBuilt();
            IsShowing = false;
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
                button.onClick.AddListener(Next);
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
                var plateImg = CmtImage.CreateSolidImage(plate, new Color(0.77f, 0.38f, 0.24f, 1f)); // 이름표 띠 (단색)
                plateImg.raycastTarget = false;
                nameText = NewText("Name", plate, nameFontSize, TextAnchor.MiddleCenter, Color.white);
            }

            if (lineText == null)
            {
                var area = NewChild("LineArea", box, new Vector2(0f, 0f), new Vector2(1f, 1f));
                lineText = NewText("Line", area, lineFontSize, TextAnchor.UpperLeft, new Color(0.25f, 0.18f, 0.14f, 1f));
                CmtText.Fit(lineText, TextSlots.DialogueLine);
            }

            // 인스펙터로 연결한 글자도 게임 한글 폰트를 쓴다 (T-051)
            CmtText.Apply(nameText);
            CmtText.Apply(lineText);
            LayoutBottom();
        }

        [Header("T-094 대사 상자 배치 (캔버스 단위)")]
        [Tooltip("안전 영역 아래 끝부터 상자 위쪽까지 높이. 상자는 그 아래 화면 끝(제스처 바)까지 늘어난다")]
        [SerializeField] private float boxHeight = 330f;
        [SerializeField] private Vector2 namePlateSize = new Vector2(230f, 72f);
        [SerializeField] private float namePlateLeft = 24f;
        [Tooltip("주민 초상 크기(정사각)와 상자 위로 보이는 높이 (나머지는 상자 뒤로 가려진다)")]
        [SerializeField] private float portraitSize = CatMergeTown.Hud.OrderPanelView.PortraitSize; // 주문 카드 손님과 같은 크기
        [SerializeField] private float portraitVisible = CatMergeTown.Hud.OrderPanelView.PortraitVisible;
        [Tooltip("글자 영역 가로 끝 (상자 너비 비율, 오른쪽은 초상 자리)")]
        [Range(0.4f, 0.95f)] [SerializeField] private float lineAreaRight = 0.64f;

        public const string LineBoxName = "LineBox";

        /// <summary>안전 영역 아래 끝에서 화면 아래 끝까지 거리 (캔버스 단위, 제스처 바·홈 바).</summary>
        private float BottomInset(RectTransform panelRt)
        {
            var top = SafeAreaMath.TopRect(panelRt);
            if (top == null || top == panelRt) return 0f;
            return Mathf.Max(0f, SafeAreaMath.RectIn(panelRt, top).yMin);
        }

        /// <summary>상자를 화면 맨 아래까지, 이름표·글자·초상을 상자 기준으로 맞춘다 (안전 영역이 바뀌면 다시).</summary>
        private void LayoutBottom()
        {
            if (panel == null) return;
            var panelRt = (RectTransform)panel.transform;
            var box = panelRt.Find(LineBoxName) as RectTransform;
            if (box == null) return;
            float inset = BottomInset(panelRt);
            box.anchorMin = new Vector2(0f, 0f);
            box.anchorMax = new Vector2(1f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.offsetMin = new Vector2(0f, -inset);
            box.offsetMax = new Vector2(0f, boxHeight);

            if (nameText != null && nameText.transform.parent is RectTransform plate && plate != box)
            {
                plate.anchorMin = plate.anchorMax = new Vector2(0f, 1f);
                plate.pivot = new Vector2(0f, 0.5f);
                plate.sizeDelta = namePlateSize;
                plate.anchoredPosition = new Vector2(namePlateLeft, 0f);
            }
            if (lineText != null && lineText.transform.parent is RectTransform area && area != box)
            {
                area.anchorMin = new Vector2(0.04f, 0f);
                area.anchorMax = new Vector2(lineAreaRight, 1f);
                area.offsetMin = new Vector2(0f, inset + 28f);
                area.offsetMax = new Vector2(0f, -namePlateSize.y * 0.5f - 18f);
            }
            if (portrait != null)
            {
                var prt = (RectTransform)portrait.transform;
                prt.anchorMin = prt.anchorMax = new Vector2(1f, 0f);
                prt.pivot = new Vector2(1f, 0f);
                prt.sizeDelta = new Vector2(portraitSize, portraitSize);
                prt.anchoredPosition = new Vector2(-8f, boxHeight + portraitVisible - portraitSize);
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
