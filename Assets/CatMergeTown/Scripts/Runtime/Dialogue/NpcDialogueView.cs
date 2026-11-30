using CatMergeTown.Orders;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Dialogue
{
    /// <summary>
    /// 주민 대사 표시 UI: 주민 스탠딩(없으면 실루엣) + 이름표 + 대사 1줄. 화면을 누르면 다음 대사로 넘어간다.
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

            if (portrait == null)
            {
                // 스탠딩: 대사 상자 왼쪽 위에 걸치게 작게 (T-090: 주문 카드·초상을 가리지 않게, M7 피드백 4)
                var rt = NewChild("Portrait", panelRt, new Vector2(0.02f, 0.235f), new Vector2(0.30f, 0.40f));
                portrait = CmtImage.CreateIconImage(rt); // Show 에서 채운다
                portrait.raycastTarget = false;
            }

            RectTransform box = panelRt.Find("LineBox") as RectTransform;
            if (box == null)
            {
                // T-090: 2~3줄 분량으로 낮게, 하단 [인벤토리]/[홈] 바 바로 위
                box = NewChild("LineBox", panelRt, new Vector2(0.03f, 0.10f), new Vector2(0.97f, 0.25f));
                var img = CmtImage.CreateSlicedImage(box, panelSprite, panelColor);
                img.color = panelColor; // 대사 상자 틀 색 (그림이 있어도 곱해서 쓴다)
                img.raycastTarget = false;
            }

            if (nameText == null)
            {
                // 이름표: 대사 상자 왼쪽 위
                var plate = NewChild("NamePlate", box, new Vector2(0.30f, 0.80f), new Vector2(0.62f, 1.08f));
                var plateImg = CmtImage.CreateSolidImage(plate, new Color(0.45f, 0.3f, 0.22f, 1f)); // 이름표 띠 (단색)
                plateImg.raycastTarget = false;
                nameText = NewText("Name", plate, nameFontSize, TextAnchor.MiddleCenter, Color.white);
            }

            if (lineText == null)
            {
                var area = NewChild("LineArea", box, new Vector2(0.05f, 0.10f), new Vector2(0.95f, 0.74f));
                lineText = NewText("Line", area, lineFontSize, TextAnchor.UpperLeft, new Color(0.25f, 0.18f, 0.14f, 1f));
                CmtText.Fit(lineText, TextSlots.DialogueLine);
            }

            // 인스펙터로 연결한 글자도 게임 한글 폰트를 쓴다 (T-051)
            CmtText.Apply(nameText);
            CmtText.Apply(lineText);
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
