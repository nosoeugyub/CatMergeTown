using CatMergeTown.Ads;
using CatMergeTown.UI;
using CatMergeTown.Economy;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 상단 HUD (메커닉 §5 "상단: 에너지(숫자 + 다음 회복까지 남은 시간), 골드").
    /// - 에너지: 같은 HUD 안의 EnergyBarView (T-017, 숫자·남은 시간·광고 [+]) 가 매 프레임 그린다.
    /// - 골드: GoldWallet.Changed 를 받아 즉시 갱신.
    /// - 복구율 바는 12-04 T-105 에서 뺐다 (복구율 삭제 → 마을 완료 = 섬 홈 해금 건물). 씬의 restoreRoot 칸은 숨긴다.
    /// 골드 칸(goldRoot)은 씬에 빈 RectTransform 으로 두고, 안쪽 UI 는 처음 필요할 때 코드로 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public class TopHudView : MonoBehaviour
    {
        [SerializeField] private RectTransform goldRoot;
        [SerializeField] private RectTransform restoreRoot;

        [Header("UI 아트 (T-038) — 비어 있으면 단색")]
        [SerializeField] private Sprite goldSprite;
        [SerializeField] private Sprite restoreSprite;

        [Header("임시 표시 (아트 연결 전)")]
        [SerializeField] private Color itemColor = new Color(1f, 1f, 1f, 0.85f);
        [SerializeField] private Color barBackColor = new Color(0.35f, 0.3f, 0.25f, 0.6f);
        [SerializeField] private Color barFillColor = new Color(0.45f, 0.8f, 0.4f, 1f);

        private TMP_Text _goldText;
        private int _shownGold = -1;
        // 코인이 날아가는 동안(이 시각까지)은 Refresh 가 숫자를 덮어쓰지 않는다.
        // 개수로 세면 코인이 도착 전에 사라질 때(화면 전환 등) 0 으로 돌아오지 않아 골드 표시가 영영 멈춘다 (2배 보상 버그).
        private float _flyUntil;
        private static Sprite _coinSprite;
        private static Sprite _energySprite;

        private GoldWallet _gold;
        private OrderService _orders;

        public TMP_Text GoldText => _goldText;

        // ───────── 다이아 칸 (12-08: 복구율 바 자리를 다이아 + 상점 입구로) ─────────
        private TMP_Text _diamondText;
        private Button _diamondButton;
        public TMP_Text DiamondText => _diamondText;
        public Button DiamondButton => _diamondButton;

        /// <summary>다이아 칸을 눌렀다 → 상점 열기 (GameSaveBootstrap 이 상점 팝업에 연결한다).</summary>
        public event System.Action ShopRequested;

        private void OnDiamondsChanged(int amount)
        {
            if (_diamondText != null) _diamondText.text = amount.ToString(); // 12-11 규칙 1: 아이콘(막대 왼쪽 다이아) + 숫자만
        }

        public void SetRoots(RectTransform gold, RectTransform restore)
        {
            goldRoot = gold;
            restoreRoot = restore;
        }

        public void SetArt(Sprite gold, Sprite restore)
        {
            goldSprite = gold;
            restoreSprite = restore;
        }

        /// <summary>골드 출처에 연결한다 (마을 시작 때마다). restore 는 쓰지 않는다 (복구율 삭제, 호출부 호환용).</summary>
        public void Bind(GoldWallet gold, OrderService orders, RestoreService restore)
        {
            Unbind();
            BuildUi();
            _gold = gold;
            _orders = orders;
            if (_gold != null) _gold.Changed += OnGoldChanged;
            if (_orders != null) _orders.OrderCompleted += OnOrderCompleted;
            Refresh();
        }

        public void Unbind() => Unbind(false);

        /// <summary>
        /// keepGold: 마을을 떠날 때(완료 화면·로비) 골드는 계속 따라간다. 골드 지갑은 마을과 상관없이 하나라서,
        /// 끊으면 완료 화면의 2배 보상처럼 마을을 떠난 뒤 들어오는 골드가 상단에 반영되지 않는다.
        /// </summary>
        public void Unbind(bool keepGold)
        {
            if (_orders != null) _orders.OrderCompleted -= OnOrderCompleted;
            _orders = null;
            if (keepGold) return;
            if (_gold != null) _gold.Changed -= OnGoldChanged;
            _gold = null;
        }

        private void OnDestroy()
        {
            Diamonds.Changed -= OnDiamondsChanged;
            Unbind();
        }

        // 비행이 끝났는데 코인이 도착하지 못했어도(사라짐) 최종 값으로 맞춘다.
        private void Update()
        {
            if (_flyUntil > 0f && Time.unscaledTime >= _flyUntil)
            {
                _flyUntil = 0f;
                Refresh();
            }
        }

        private void OnGoldChanged(int _) => Refresh();

        private void OnOrderCompleted(OrderCompletedEvent _) => Refresh();

        /// <summary>현재 값으로 다시 그린다.</summary>
        public void Refresh()
        {
            BuildUi();
            if (_gold == null) _goldText.text = "-";
            else if (!UiTween.Live) { _shownGold = _gold.Amount; _goldText.text = HudFormat.Gold(_gold.Amount); }
            else if (Time.unscaledTime >= _flyUntil && _shownGold != _gold.Amount)
            {
                int from = _shownGold < 0 ? _gold.Amount : _shownGold;
                _shownGold = _gold.Amount;
                UiTween.CountTo(_goldText, from, _gold.Amount, 0.4f, 0f, v => _goldText.text = HudFormat.Gold(v));
            }
        }

        // ───────── 재화 날아가기 (T-087) ─────────

        /// <summary>한 번에 날리는 코인 수 상한.</summary>
        public const int MaxCoins = 8;

        /// <summary>
        /// 납품 보상 연출: fromWorld(주문 카드)에서 코인이 포물선으로 골드 칸 아이콘까지 날아가고,
        /// 도착할 때마다 숫자가 올라가며 골드 칸이 튄다. 플레이 중이 아니면 아무것도 하지 않는다.
        /// </summary>
        public void PlayGoldFly(Vector3 fromWorld, int gold)
        {
            if (!UiTween.Live || gold <= 0 || _gold == null) return;
            BuildUi();
            var goldRect = goldRoot != null ? goldRoot : Child("Gold");
            var canvas = goldRect.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var layer = canvas.rootCanvas.transform;

            int end = _gold.Amount;
            int start = Mathf.Max(0, end - gold);
            UiTween.Kill(_goldText);
            _shownGold = start;
            _goldText.text = HudFormat.Gold(start);

            // 도착점 = 골드 칸 왼쪽 동전 그림 (ui_hud_gold 의 왼쪽 원)
            var corners = new Vector3[4];
            goldRect.GetWorldCorners(corners);
            var target = Vector3.Lerp(corners[0], corners[1], 0.5f);
            target.x += (corners[2].x - corners[0].x) * 0.12f;
            float h = corners[1].y - corners[0].y;

            int count = Mathf.Clamp(gold / 5 + 3, 3, MaxCoins);
            _flyUntil = Time.unscaledTime + 0.12f + count * 0.06f + 0.55f + 0.05f;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var coin = NewCoin(layer, h * 0.9f);
                UiFx.AttachTrail(coin, h * 0.9f, UiFx.SparkleGold); // 12-03: 날아가는 코인 뒤 반짝이 꼬리
                var jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * h * 0.6f;
                UiTween.ScaleFromTo(coin, 0f, 1f, 0.18f, UiTween.OutBack, index * 0.05f);
                UiTween.FlyArc(coin, fromWorld + jitter, target, h * Random.Range(1.5f, 3f), 0.55f, 0.12f + index * 0.06f, () =>
                {
                    Destroy(coin.gameObject);
                    int value = index == count - 1 ? end : start + gold * (index + 1) / count;
                    _shownGold = value;
                    _goldText.text = HudFormat.Gold(value);
                    UiTween.Punch(goldRect, 0.12f, 0.25f);
                    if (index == count - 1)
                    {
                        UiFx.SparkleBurst(layer, target, h * 1.2f, UiFx.SparkleGold, 18); // 12-03: 골드 칸 도착 반짝
                        UiFx.ShineOnce(goldRect.GetComponent<Graphic>(), 0.4f);
                        Haptics.Heavy();
                        Refresh(); // 그사이 골드가 또 바뀌었으면 맞춘다
                    }
                });
            }
        }

        /// <summary>
        /// 에너지 아이콘 (리소스 없이 코드로 그림: 하늘색 원 + 노란 번개). 단독 에너지 아이콘 아트가 없어서
        /// 완료 화면 등에서 색 칸 대신 쓴다 (플레이테스트: 보상 아이콘이 단색 사각형).
        /// </summary>
        public static Sprite EnergySprite()
        {
            if (_hudEnergyIcon == null && _hudEnergyBar != null) _hudEnergyIcon = LeftIconOf(_hudEnergyBar);
            return _hudEnergyIcon != null ? _hudEnergyIcon : CodeEnergySprite();
        }

        /// <summary>코드로 그린 에너지 아이콘 (하늘색 원 + 노란 번개).</summary>
        public static Sprite CodeEnergySprite()
        {
            if (_energySprite != null) return _energySprite;
            const int n = 256; // 64 는 큰 화면에서 계단이 보였다 (밉맵으로 작게 그려도 매끈하게)
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            var rim = new Color32(40, 110, 190, 255);
            var body = new Color32(90, 180, 245, 255);
            var bolt = new Color32(255, 225, 70, 255);
            // 번개 다각형 (0~1, 아래가 0)
            var poly = new[] { new Vector2(0.58f, 0.92f), new Vector2(0.28f, 0.46f), new Vector2(0.48f, 0.46f),
                               new Vector2(0.40f, 0.08f), new Vector2(0.74f, 0.58f), new Vector2(0.53f, 0.58f) };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                Color32 col;
                if (d > 1f) col = new Color32(0, 0, 0, 0);
                else if (d > 0.86f) col = rim;
                else col = Inside(poly, new Vector2(x / (float)(n - 1), y / (float)(n - 1))) ? bolt : body;
                if (d > 0.96f && d <= 1f) col.a = (byte)(255 * (1f - (d - 0.96f) / 0.04f));
                px[y * n + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply();
            _energySprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return _energySprite;
        }

        private static bool Inside(Vector2[] poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        private static RectTransform NewCoin(Transform layer, float size)
        {
            var rt = AdUi.Rect("FlyCoin", layer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rt.sizeDelta = new Vector2(size, size);
            rt.SetAsLastSibling();
            var img = CmtImage.CreateIconImage(rt.gameObject, CoinSprite(), Color.white); // 아이콘 규격: Simple + Preserve Aspect
            img.raycastTarget = false;
            return rt;
        }

        // ───────── 아이콘 하나로 (12-08 피드백 "완료 팝업의 에너지 그림이 다르다") ─────────
        // 상단 바 그림(ui_hud_gold / ui_hud_energy)의 왼쪽 원 아이콘을 잘라 게임 전체의 코인·에너지 아이콘으로 쓴다.
        // 바 그림이 아직 없으면(테스트·조립 전) 코드로 그린 그림.

        private static Sprite _hudGoldBar, _hudEnergyBar, _hudCoinIcon, _hudEnergyIcon;

        /// <summary>상단 바 그림을 알려 준다 (TopHudView·EnergyBarView 가 화면을 만들 때).</summary>
        public static void RegisterHudArt(Sprite goldBar, Sprite energyBar)
        {
            if (goldBar != null && goldBar != _hudGoldBar) { _hudGoldBar = goldBar; _hudCoinIcon = null; }
            if (energyBar != null && energyBar != _hudEnergyBar) { _hudEnergyBar = energyBar; _hudEnergyIcon = null; }
        }

        private static readonly System.Collections.Generic.Dictionary<Sprite, Sprite> _leftIcons = new System.Collections.Generic.Dictionary<Sprite, Sprite>();

        /// <summary>왼쪽 원의 가로 지름 / 막대 그림 높이 (그림에서 잰 값: 골드·다이아 103/96, 에너지 98/96. 세로보다 조금 넓다).</summary>
        private static float LeftIconAspect(Sprite bar) => (bar.name.Contains("energy") ? 98f : 103f) / 96f;

        /// <summary>
        /// 바 그림의 왼쪽 원 아이콘만 둥글게 오려 낸 그림. 자를 수 없으면 null.
        /// 12-12 A05: 예전에는 높이만큼의 정사각으로 잘라 원 오른쪽이 잘리고 막대 조각이 남았다.
        /// </summary>
        public static Sprite LeftIconOf(Sprite bar)
        {
            if (bar == null || bar.texture == null) return null;
            if (_leftIcons.TryGetValue(bar, out var cached) && cached != null) return cached;
            Rect r;
            try { r = bar.textureRect; }
            catch (System.Exception) { return null; } // 아틀라스에 빽빽하게 묶인 그림
            if (Mathf.Min(r.height, r.width) < 8f) return null;
            var cut = new Rect(r.x, r.y, Mathf.Min(Mathf.Round(r.height * LeftIconAspect(bar)), r.width), r.height);
            // 그래픽 장치가 없으면(테스트 -nographics) 그림을 읽을 수 없다 → 자리만 자른다
            var tex = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ? null : CutEllipse(bar.texture, cut);
            var icon = tex != null
                ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), bar.pixelsPerUnit)
                : Sprite.Create(bar.texture, cut, new Vector2(0.5f, 0.5f), bar.pixelsPerUnit);
            icon.name = bar.name + "_icon";
            _leftIcons[bar] = icon;
            return icon;
        }

        /// <summary>그림의 한 칸을 복사해 칸에 꽉 차는 타원 밖을 투명하게 한다 (읽기 꺼진 그림도 GPU 로 복사).</summary>
        private static Texture2D CutEllipse(Texture src, Rect cut)
        {
            int w = Mathf.RoundToInt(cut.width), h = Mathf.RoundToInt(cut.height);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(src, rt, new Vector2(cut.width / src.width, cut.height / src.height), new Vector2(cut.x / src.width, cut.y / src.height));
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);

            var px = tex.GetPixels32();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float inside = (1f - Mathf.Sqrt(dx * dx + dy * dy)) * h * 0.5f; // 가장자리에서 안쪽으로 몇 px 인가
                int i = y * w + x;
                px[i].a = (byte)(px[i].a * Mathf.Clamp01(inside));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>코인 아이콘: 상단 골드 바의 동전 그림 (없으면 코드로 그린 금화).</summary>
        public static Sprite CoinSprite()
        {
            if (_hudCoinIcon == null && _hudGoldBar != null) _hudCoinIcon = LeftIconOf(_hudGoldBar);
            return _hudCoinIcon != null ? _hudCoinIcon : CodeCoinSprite();
        }

        /// <summary>코드로 그린 금화 (테두리 + 안쪽 원 + 하이라이트).</summary>
        public static Sprite CodeCoinSprite()
        {
            if (_coinSprite != null) return _coinSprite;
            const int n = 256; // 64 는 큰 화면에서 계단이 보였다 (밉맵으로 작게 그려도 매끈하게)
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            var rim = new Color32(176, 112, 32, 255);
            var body = new Color32(255, 204, 64, 255);
            var inner = new Color32(240, 176, 40, 255);
            var shine = new Color32(255, 240, 170, 255);
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                Color32 col;
                if (d > 1f) col = new Color32(0, 0, 0, 0);
                else if (d > 0.86f) col = rim;
                else if (d > 0.62f) col = body;
                else col = inner;
                // 왼쪽 위 하이라이트
                float hx = x - c * 0.6f, hy = y - c * 1.4f;
                if (d <= 0.86f && hx * hx + hy * hy < c * c * 0.05f) col = shine;
                if (d > 0.96f && d <= 1f) col.a = (byte)(255 * (1f - (d - 0.96f) / 0.04f)); // 가장자리 부드럽게
                px[y * n + x] = col;
            }
            tex.SetPixels32(px);
            tex.Apply();
            _coinSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 400f);
            return _coinSprite;
        }

        // ───────── UI ─────────

        public void BuildUi()
        {
            if (_goldText != null) return;
            RegisterHudArt(goldSprite, null);
            var gold = goldRoot != null ? goldRoot : Child("Gold");

            AddBarShadow(gold, goldSprite);
            var goldBg = AdUi.Stretch("Background", gold);
            var goldImg = AdUi.Image(goldBg, goldSprite, itemColor);
            goldImg.raycastTarget = false;
            SliceFitHeight.Attach(goldImg); // 왼쪽 아이콘이 홀쭉해지지 않게
            _goldText = AdUi.Text(AdUi.Rect("Value", gold, new Vector2(0.3f, 0f), new Vector2(0.95f, 1f)), "-", 44, Color.black);
            _goldText.fontStyle = FontStyles.Bold;
            HudNumber(_goldText);
            AddHudIcon(gold, CoinSprite());
            // 복구율 바 삭제 (12-04 T-105) → 12-08: 그 자리를 다이아 칸(누르면 상점)으로 쓴다
            if (restoreRoot != null)
            {
                restoreRoot.gameObject.SetActive(true);
                // 12-11 A01: 다이아 막대(골드 막대와 같은 틀 + 다이아 아이콘). 없으면 예전 그림 (ImageSettingsTests 예외)
                var diamondBar = CurrencyIcons.DiamondBar();
                if (diamondBar != null) AddBarShadow(restoreRoot, diamondBar);
                var bg = AdUi.Stretch("DiamondBackground", restoreRoot);
                var bgImg = AdUi.Image(bg, diamondBar != null ? diamondBar : restoreSprite, itemColor);
                if (diamondBar != null) SliceFitHeight.Attach(bgImg); // 왼쪽 아이콘이 홀쭉해지지 않게 (골드와 같게)
                _diamondButton = restoreRoot.gameObject.GetComponent<Button>();
                if (_diamondButton == null) _diamondButton = restoreRoot.gameObject.AddComponent<Button>();
                _diamondButton.targetGraphic = bgImg;
                _diamondButton.onClick.AddListener(() => ShopRequested?.Invoke());
                _diamondText = AdUi.Text(AdUi.Rect("DiamondValue", restoreRoot, new Vector2(0.3f, 0f), new Vector2(0.95f, 1f)), "", 44, Color.black); // 골드 숫자와 같은 자리·크기·색
                _diamondText.fontStyle = FontStyles.Bold;
                _diamondText.raycastTarget = false;
                HudNumber(_diamondText);
                if (diamondBar != null) AddHudIcon(restoreRoot, LeftIconOf(diamondBar));
                OnDiamondsChanged(Diamonds.Amount);
                Diamonds.Changed -= OnDiamondsChanged;
                Diamonds.Changed += OnDiamondsChanged;
            }
        }

        /// <summary>
        /// HUD 숫자 색을 셋 다 같게 (12-11 아트 A03). 막대 안쪽이 크림이라 흰 글자+외곽선은 비어 보였다 (캡처 확인)
        /// → 규칙 4: 크림 위 진갈색, 외곽선 없음.
        /// </summary>
        public static readonly Color HudNumberColor = new Color32(77, 43, 20, 255);

        public static void HudNumber(TMP_Text t)
        {
            if (t == null) return;
            t.color = HudNumberColor;
        }

        public const string HudIconName = "BigIcon", BarShadowName = "Shadow";

        /// <summary>
        /// 12-11 아트 A04: 숲·지붕 위에 막대가 떠서 잎과 섞였다 → 같은 막대 그림을 진갈색 반투명으로 6px 아래에 깔아 그림자.
        /// 막대 바탕보다 먼저(뒤에) 그린다.
        /// </summary>
        public static void AddBarShadow(RectTransform bar, Sprite sprite)
        {
            if (bar == null || sprite == null || bar.Find(BarShadowName) != null) return;
            var rt = AdUi.Stretch(BarShadowName, bar);
            rt.offsetMin = new Vector2(2f, -7f);
            rt.offsetMax = new Vector2(2f, -7f);
            var img = AdUi.Image(rt, sprite, BarShadowColor);
            img.color = BarShadowColor; // 그림이 있으면 흰색이 되므로 다시 칠한다 (같은 막대 모양 그림자)
            img.raycastTarget = false;
            SliceFitHeight.Attach(img);
            rt.SetAsFirstSibling();
        }

        public static readonly Color BarShadowColor = new Color(0.24f, 0.13f, 0.05f, 0.45f);

        /// <summary>
        /// 막대 왼쪽 원 아이콘을 ×1.4 로 크게 덮어 막대 위아래로 걸친다 (12-11 아트 A03).
        /// 높이 = 막대 1.4배, 가운데 = 원래 원 가운데(막대 높이 절반) → 피벗 x = 0.2/1.4 (정사각 기준, 원이 조금 넓어도 왼쪽 끝은 거의 같다).
        /// </summary>
        public static void AddHudIcon(RectTransform bar, Sprite icon)
        {
            if (bar == null || icon == null || bar.Find(HudIconName) != null) return;
            var rt = AdUi.Rect(HudIconName, bar, new Vector2(0f, -0.2f), new Vector2(0f, 1.2f));
            rt.pivot = new Vector2(0.2f / 1.4f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            fit.aspectRatio = icon.rect.width / icon.rect.height;
            CmtImage.CreateIconImage(rt.gameObject, icon, Color.white).raycastTarget = false;
        }

        private RectTransform Child(string name)
        {
            var t = transform.Find(name) as RectTransform;
            return t != null ? t : AdUi.Stretch(name, transform);
        }
    }
}
