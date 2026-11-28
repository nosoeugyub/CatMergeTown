using CatMergeTown.Orders;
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
        [SerializeField] private Text nameText;
        [SerializeField] private Text lineText;

        [Header("모양")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Color silhouetteColor = new Color(0.18f, 0.16f, 0.2f, 0.85f);
        [SerializeField] private Color panelColor = new Color(1f, 0.97f, 0.9f, 0.95f);
        [SerializeField] private int nameFontSize = 34;
        [SerializeField] private int lineFontSize = 38;

        private DialogueDatabase _db;
        private OrderDialogueDirector _director;
        private Font _font;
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
            portrait.sprite = sprite;
            portrait.color = IsSilhouette ? silhouetteColor : Color.white;
            portrait.preserveAspect = !IsSilhouette;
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
                var bg = panel.AddComponent<Image>();
                bg.color = new Color(0f, 0f, 0f, 0.001f); // 눌러서 넘기기용 (거의 투명)
                var button = panel.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(Next);
            }
            var panelRt = (RectTransform)panel.transform;

            if (portrait == null)
            {
                // 스탠딩: 아래쪽 대사 상자 위로 올라오게 왼쪽에 크게
                var rt = NewChild("Portrait", panelRt, new Vector2(0.02f, 0.28f), new Vector2(0.52f, 1f));
                portrait = rt.gameObject.AddComponent<Image>();
                portrait.raycastTarget = false;
            }

            RectTransform box = panelRt.Find("LineBox") as RectTransform;
            if (box == null)
            {
                box = NewChild("LineBox", panelRt, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.3f));
                var img = box.gameObject.AddComponent<Image>();
                img.sprite = panelSprite;
                img.type = panelSprite != null && panelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                img.color = panelColor;
                img.raycastTarget = false;
            }

            if (nameText == null)
            {
                // 이름표: 대사 상자 왼쪽 위
                var plate = NewChild("NamePlate", box, new Vector2(0.03f, 0.78f), new Vector2(0.45f, 1.12f));
                var plateImg = plate.gameObject.AddComponent<Image>();
                plateImg.color = new Color(0.45f, 0.3f, 0.22f, 1f);
                plateImg.raycastTarget = false;
                nameText = NewText("Name", plate, nameFontSize, TextAnchor.MiddleCenter, Color.white);
            }

            if (lineText == null)
            {
                var area = NewChild("LineArea", box, new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.74f));
                lineText = NewText("Line", area, lineFontSize, TextAnchor.UpperLeft, new Color(0.25f, 0.18f, 0.14f, 1f));
            }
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

        private Text NewText(string name, RectTransform parent, int size, TextAnchor anchor, Color color)
        {
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var rt = NewChild(name, parent, Vector2.zero, Vector2.one);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }
    }
}
