using UnityEngine;

namespace CatMergeTown.Board
{
    /// <summary>
    /// 보드 칸 위 작은 표시 아이콘 (12-11 피드백 "조각·공사 중·잠김 글자 대신 아이콘").
    /// 자물쇠 = 잠긴 칸·잠긴 생산기, 망치 = 공사 중 구역 칸, 퍼즐 = 생산기 조각.
    /// 그림은 <c>Art/UI/ui_badge_lock|hammer|puzzle.png</c> 를 먼저 쓴다 (Addressables 라벨 badge, 로딩 때 미리 불러옴) —
    /// 디자이너는 같은 이름 PNG 로 덮어쓰면 바뀐다 (256 정사각, 둥근 배지, 바깥 투명).
    /// 아직 안 불러왔거나 파일이 없으면 코드로 그린 그림(<see cref="CodeLock"/> 등)을 쓴다.
    /// 처음 PNG 는 코드 그림을 뽑은 것이다 (테스트 <c>BoardRewardsTests.Preview_BadgeIcons</c> → Logs/BadgePreview).
    /// 코드 그림: 게임 그림체(갈색 테두리 + 크림색 원), 거리 함수(SDF)로 그려 가장자리가 매끈하다.
    /// </summary>
    public static class BoardBadgeIcons
    {
        private const int N = 256;
        private const float Aa = 1.5f / N; // 가장자리 부드럽게 (0~1 좌표)

        private static readonly Color Rim = new Color32(139, 90, 43, 255);
        private static readonly Color Cream = new Color32(255, 246, 226, 255);
        private static readonly Color Ink = new Color32(92, 56, 24, 255);
        private static readonly Color Gold = new Color32(232, 168, 64, 255);
        private static readonly Color GoldDark = new Color32(190, 122, 36, 255);
        private static readonly Color Steel = new Color32(160, 168, 178, 255);
        private static readonly Color SteelDark = new Color32(110, 118, 130, 255);
        private static readonly Color Wood = new Color32(176, 112, 56, 255);
        private static readonly Color Orange = new Color32(244, 150, 62, 255);

        /// <summary>Addressables 주소 (= 파일 이름).</summary>
        public const string LockName = "ui_badge_lock", HammerName = "ui_badge_hammer", PuzzleName = "ui_badge_puzzle";

        private static Sprite _lock, _hammer, _puzzle, _codeLock, _codeHammer, _codePuzzle;

        public static Sprite Lock() => _lock != null ? _lock : (_lock = Load(LockName)) ?? CodeLock(); // 못 찾으면 기억하지 않고 다음에 다시 찾는다
        public static Sprite Hammer() => _hammer != null ? _hammer : (_hammer = Load(HammerName)) ?? CodeHammer(); // 못 찾으면 기억하지 않고 다음에 다시 찾는다
        public static Sprite Puzzle() => _puzzle != null ? _puzzle : (_puzzle = Load(PuzzleName)) ?? CodePuzzle(); // 못 찾으면 기억하지 않고 다음에 다시 찾는다

        // 12-11 아트 폴리싱 2차: 버튼 배지 (Tools/ArtSpec/make_ui_badges_1211.py). 못 찾으면 null → 부르는 쪽이 예전 모양을 쓴다.
        public const string GearName = "ui_badge_gear", PlusName = "ui_badge_plus", CheckName = "ui_badge_check", BlankName = "ui_badge_blank";
        private static Sprite _gear, _plus, _check, _blank;
        public static Sprite Gear() => _gear != null ? _gear : (_gear = Load(GearName));
        public static Sprite Plus() => _plus != null ? _plus : (_plus = Load(PlusName));
        public static Sprite Check() => _check != null ? _check : (_check = Load(CheckName));
        public static Sprite Blank() => _blank != null ? _blank : (_blank = Load(BlankName));

        public static Sprite CodeLock() => _codeLock != null ? _codeLock : _codeLock = Draw("cmt_badge_lock", DrawLock);
        public static Sprite CodeHammer() => _codeHammer != null ? _codeHammer : _codeHammer = Draw("cmt_badge_hammer", DrawHammer);
        public static Sprite CodePuzzle() => _codePuzzle != null ? _codePuzzle : _codePuzzle = Draw("cmt_badge_puzzle", DrawPuzzle);

        /// <summary>
        /// 12-16 ART-P0: "옆에서 합치면 열리는 칸" 표시 = 작은 크림색 원 + 금색 반짝이.
        /// 지금은 코드 그림만 쓴다 (디자이너 PNG 가 오면 Lock 처럼 Load 를 먼저 하도록 바꾼다).
        /// </summary>
        public static Sprite Openable() => _openable != null ? _openable : _openable = Draw("cmt_badge_openable", DrawOpenable);
        private static Sprite _openable;

        private static Sprite Load(string name) => CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(name);

        // ───────── 그림 ─────────

        private delegate Color Painter(Vector2 p);

        private static Sprite Draw(string name, Painter paint)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = name };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                px[y * N + x] = paint(new Vector2((x + 0.5f) / N, (y + 0.5f) / N));
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 400f);
            s.name = name;
            return s;
        }

        /// <summary>바탕 원 배지: 크림색 + 갈색 테두리 + 아래쪽 옅은 그림자.</summary>
        private static Color Badge(Vector2 p)
        {
            var c = new Vector2(0.5f, 0.5f);
            Color col = Color.clear;
            col = Over(col, new Color(0f, 0f, 0f, 0.22f), Cover(Circle(p - (c + new Vector2(0f, -0.025f)), 0.47f)));
            col = Over(col, Rim, Cover(Circle(p - c, 0.47f)));
            col = Over(col, Cream, Cover(Circle(p - c, 0.40f)));
            return col;
        }

        private static Color DrawLock(Vector2 p)
        {
            var col = Badge(p);
            // 고리 (위쪽 반원 띠)
            var sc = new Vector2(0.5f, 0.55f);
            float arc = Mathf.Max(Mathf.Abs(Circle(p - sc, 0.13f)) - 0.035f, sc.y - p.y); // 위쪽 반원 띠
            float barL = RoundBox(p - new Vector2(0.37f, 0.49f), new Vector2(0.035f, 0.065f), 0.005f); // 아래로 곧게
            float barR = RoundBox(p - new Vector2(0.63f, 0.49f), new Vector2(0.035f, 0.065f), 0.005f);
            float shackle = Mathf.Min(arc, Mathf.Min(barL, barR));
            col = Over(col, Ink, Cover(shackle - 0.012f));
            col = Over(col, Steel, Cover(shackle));
            // 몸통
            float body = RoundBox(p - new Vector2(0.5f, 0.36f), new Vector2(0.19f, 0.14f), 0.04f);
            col = Over(col, Ink, Cover(body - 0.014f));
            col = Over(col, Gold, Cover(body));
            col = Over(col, GoldDark, Cover(Mathf.Max(body, p.y - 0.30f))); // 아래쪽 그늘
            // 열쇠 구멍
            float hole = Mathf.Min(Circle(p - new Vector2(0.5f, 0.39f), 0.035f), RoundBox(p - new Vector2(0.5f, 0.33f), new Vector2(0.014f, 0.045f), 0.01f));
            col = Over(col, Ink, Cover(hole));
            return col;
        }

        private static Color DrawHammer(Vector2 p)
        {
            var col = Badge(p);
            // 45도 기울인 망치: 자루(나무) + 머리(쇠)
            var q = Rotate(p - new Vector2(0.5f, 0.5f), 45f);
            float handle = RoundBox(q - new Vector2(0f, -0.07f), new Vector2(0.035f, 0.21f), 0.03f);
            col = Over(col, Ink, Cover(handle - 0.014f));
            col = Over(col, Wood, Cover(handle));
            float head = RoundBox(q - new Vector2(0f, 0.15f), new Vector2(0.15f, 0.06f), 0.025f);
            col = Over(col, Ink, Cover(head - 0.014f));
            col = Over(col, Steel, Cover(head));
            col = Over(col, SteelDark, Cover(Mathf.Max(head, -(q.y - 0.13f)))); // 아래 반쪽 그늘
            return col;
        }

        private static Color DrawPuzzle(Vector2 p)
        {
            var col = Badge(p);
            // 퍼즐 조각: 네모 + 위·오른쪽 혹 + 왼쪽 홈
            var c = new Vector2(0.47f, 0.46f);
            float sq = RoundBox(p - c, new Vector2(0.15f, 0.15f), 0.03f);
            float knobTop = Circle(p - (c + new Vector2(0f, 0.17f)), 0.065f);
            float knobRight = Circle(p - (c + new Vector2(0.17f, 0f)), 0.065f);
            float notchLeft = Circle(p - (c + new Vector2(-0.15f, 0f)), 0.055f);
            float shape = Mathf.Max(Mathf.Min(sq, Mathf.Min(knobTop, knobRight)), -notchLeft);
            col = Over(col, Ink, Cover(shape - 0.014f));
            col = Over(col, Orange, Cover(shape));
            col = Over(col, new Color(1f, 1f, 1f, 0.35f), Cover(Circle(p - (c + new Vector2(-0.06f, 0.07f)), 0.04f))); // 반짝
            return col;
        }

        private static Color DrawOpenable(Vector2 p)
        {
            var col = Badge(p);
            // 네 갈래 반짝이: 세로·가로 마름모 두 개를 합친다
            var q = p - new Vector2(0.5f, 0.5f);
            float tall = Diamond(q, 0.075f, 0.27f);
            float wide = Diamond(q, 0.27f, 0.075f);
            float star = Mathf.Min(tall, wide);
            col = Over(col, Ink, Cover(star - 0.016f));
            col = Over(col, Gold, Cover(star));
            col = Over(col, new Color(1f, 1f, 1f, 0.55f), Cover(Circle(q - new Vector2(-0.025f, 0.035f), 0.035f))); // 가운데 빛
            return col;
        }

        /// <summary>가로 반폭 a, 세로 반폭 b 마름모의 대략적인 거리 (안쪽 음수).</summary>
        private static float Diamond(Vector2 q, float a, float b) => (Mathf.Abs(q.x) / a + Mathf.Abs(q.y) / b - 1f) * Mathf.Min(a, b) * 0.9f;

        // ───────── 거리 함수 ─────────

        private static float Circle(Vector2 p, float r) => p.magnitude - r;

        private static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static Vector2 Rotate(Vector2 p, float deg)
        {
            float a = -deg * Mathf.Deg2Rad;
            return new Vector2(p.x * Mathf.Cos(a) - p.y * Mathf.Sin(a), p.x * Mathf.Sin(a) + p.y * Mathf.Cos(a));
        }

        /// <summary>거리 → 덮는 정도 (안 = 1, 밖 = 0, 경계는 부드럽게).</summary>
        private static float Cover(float d) => Mathf.Clamp01(0.5f - d / Aa);

        private static Color Over(Color dst, Color src, float k)
        {
            float a = src.a * k;
            if (a <= 0f) return dst;
            float outA = a + dst.a * (1f - a);
            if (outA <= 0f) return Color.clear;
            var rgb = (new Vector3(src.r, src.g, src.b) * a + new Vector3(dst.r, dst.g, dst.b) * dst.a * (1f - a)) / outA;
            return new Color(rgb.x, rgb.y, rgb.z, outA);
        }
    }
}
