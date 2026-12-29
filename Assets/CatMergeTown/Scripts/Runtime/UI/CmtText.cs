using TMPro;
using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 게임 전체 글자(TextMeshPro) 도우미 (T-051).
    /// 런타임에 글자를 만드는 모든 코드는 <see cref="Add"/> 를 거친다 → 항상 한글 TMP 폰트 에셋을 쓴다.
    /// 폰트 에셋은 에디터 메뉴 CatMergeTown/Setup/Korean TMP Font 가 만든다 (Resources 아래라 빌드에 포함된다).
    /// TMP Settings 의 기본 폰트도 같은 에셋이라, 혹시 직접 만든 TMP_Text 도 같은 폰트로 시작한다.
    /// </summary>
    public static class CmtText
    {
        /// <summary>Resources.Load 경로 (Assets/CatMergeTown/Resources/ 기준, 확장자 없음).</summary>
        public const string FontResourcePath = "CatMergeTown/Fonts/CatMergeTownKR SDF";

        private static TMP_FontAsset _font;

        /// <summary>게임 한글 폰트 에셋. 아직 만들지 않았으면 null (그때는 TMP 기본 폰트가 쓰인다).</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<TMP_FontAsset>(FontResourcePath);
                return _font;
            }
        }

        /// <summary>
        /// go 에 TextMeshProUGUI 를 붙이고 게임 폰트·크기·색·정렬을 맞춘다.
        /// 기본: 줄바꿈 켬, 넘침 허용, 입력 받지 않음 (예전 UI.Text 도우미와 같은 동작).
        /// T-052: 자동 크기 켬 — size 가 최대, TextFitConfig 기본 최소(size × 비율, 바닥 readableMinSize)까지 칸에 맞춰 줄어든다.
        /// 칸별로 다른 최소·최대가 필요하면 <see cref="Fit"/> 으로 규칙을 입힌다.
        /// </summary>
        public static TextMeshProUGUI Add(GameObject go, string text, float size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = go.GetComponent<TextMeshProUGUI>();
            if (t == null) t = go.AddComponent<TextMeshProUGUI>();
            Apply(t);

            size = Mathf.Clamp(Mathf.Round(size * Scale()), TextFitConfig.StandardMin, StandardMax()); // 규격 18~32 × 전체 배율 (12-05)
            t.text = text ?? "";
            t.fontSize = size;
            t.color = color;
            t.alignment = ToAlignment(anchor);
            t.raycastTarget = false;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            var config = TextFitConfig.Active;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = config != null ? config.DefaultMinFor(size) : size;
            return t;
        }

        /// <summary>
        /// 칸별 자동 크기 규칙(TextFitConfig.rules 의 slot)을 입힌다 (T-052). 규칙이 없으면 Add 의 기본(정한 크기 ~ 기본 최소)을 둔다.
        /// 최소는 어떤 경우에도 readableMinSize 보다 작지 않다.
        /// </summary>
        public static void Fit(TMP_Text t, string slot)
        {
            if (t == null) return;
            var config = TextFitConfig.Active;
            float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize; // Add 로 만든 글자는 이미 배율이 들어 있다
            float min = config != null ? config.DefaultMinFor(max) : max;
            if (config != null && config.TryGetRule(slot, out var rule))
            {
                if (rule.max > 0f) max = Mathf.Round(rule.max * Scale());
                min = rule.min;
                if (rule.padding > 0f) t.margin = Vector4.one * rule.padding;
            }
            ApplyAutoSize(t, min, max);
            // 12-04 T-111: 대화·안내 칸 규칙만 규격 최대(32)를 넘을 수 있다 (TextFitConfig.DialogueMaxSize × 배율까지)
            if ((slot == TextSlots.DialogueLine || slot == TextSlots.TutorialText) && max > t.fontSizeMax)
                t.fontSizeMax = Mathf.Min(max, Mathf.Round(TextFitConfig.DialogueMaxSize * Scale()));
            t.fontSize = t.fontSizeMax;
        }

        private static readonly System.Collections.Generic.Dictionary<string, TMP_FontAsset> LocaleFonts =
            new System.Collections.Generic.Dictionary<string, TMP_FontAsset>();
        public static TMP_FontAsset FontForLocale(string code)
        {
            if (code == Loc.Korean || code == Loc.English || code == Loc.Auto) return Font;
            string fontCode = code == "ja" || code == "zh-TW" || code == "th" ? code : "latin";
            if (LocaleFonts.TryGetValue(fontCode, out var cached) && cached != null) return cached;
            var source = Resources.Load<Font>("CatMergeTown/Fonts/Locales/" + fontCode);
            if (source == null) return Font;
            // Choose the locale font first (Japanese and Traditional Chinese use different glyph forms).
            var local = TMP_FontAsset.CreateFontAsset(source);
            if (local == null) return Font;
            local.name = "Moka-" + fontCode + "-dynamic";
            local.isMultiAtlasTexturesEnabled = true;
            if (Font != null) local.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { Font };
            LocaleFonts[fontCode] = local;
            return local;
        }

        public static void ApplyLocaleFont(TMP_Text text, string code)
        {
            if (text == null) return;
            var f = FontForLocale(code);
            if (f != null && text.font != f) text.font = f;
        }

        /// <summary>글자에 게임 폰트를 입힌다 (폰트 에셋이 없으면 그대로 둔다).</summary>
        public static void Apply(TMP_Text t)
        {
            if (t == null) return;
            ApplyLocaleFont(t, Loc.Language);
            Loc.Attach(t);
        }

        /// <summary>글자 외곽선 (T-087: 배경 위에 바로 올리는 문구 가독성). width 는 TMP 외곽선 두께(0~1).</summary>
        public static void SetOutline(TMP_Text t, Color color, float width)
        {
            if (t == null) return;
            // 저장된 씬의 꺼져 있는 글자는 Awake 전이라, 폰트 에셋을 다시 만든 뒤 예전 머티리얼 참조가 비어 있을 수 있다
            // (로딩 씬 "화면을 터치하여 시작"). 폰트의 머티리얼로 채우지 않으면 fontMaterial 이 예외를 낸다 → 씬 조립·빌드 실패.
            if (t.fontSharedMaterial == null)
            {
                if (t.font == null || t.font.material == null) return;
                t.fontSharedMaterial = t.font.material;
            }
            // 글자마다 머티리얼 사본을 만들어 외곽선 값을 넣는다 (공유 폰트 머티리얼은 그대로).
            var m = t.fontMaterial;
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetColor(ShaderUtilities.ID_OutlineColor, color);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, width); // 외곽선이 글자 면을 파먹지 않게 면을 같은 만큼 키운다
            t.fontMaterial = m;
            t.UpdateMeshPadding();
        }

        /// <summary>
        /// 칸에 맞춰 글자 크기를 줄인다 (예전 resizeTextForBestFit). 최소는 TextFitConfig.readableMinSize 보다 작아지지 않는다 (T-052).
        /// 칸 이름이 있으면 <see cref="Fit"/> 을 쓴다 (값이 설정 에셋에 모인다).
        /// </summary>
        public static void SetAutoSize(TMP_Text t, float min, float max)
        {
            if (t == null) return;
            ApplyAutoSize(t, min, Mathf.Round(max * Scale())); // 코드에 적힌 최대는 배율 전 값 (12-05)
        }

        private static void ApplyAutoSize(TMP_Text t, float min, float max)
        {
            var config = TextFitConfig.Active;
            float floor = config != null ? config.readableMinSize : TextFitConfig.StandardMin;
            max = Mathf.Clamp(max, floor, StandardMax()); // 규격: 어떤 칸도 32 × 배율을 넘지 않는다
            t.enableAutoSizing = true;
            t.fontSizeMin = Mathf.Clamp(min, floor, max);
            t.fontSizeMax = max;
        }

        /// <summary>규격 최대 글자 크기 × 전체 배율 (기본 32 × 1.2 = 38).</summary>
        public static float StandardMax()
        {
            var c = TextFitConfig.Active;
            return c != null ? c.ScaledMax : Mathf.Round(TextFitConfig.StandardMax * TextFitConfig.DefaultFontScale);
        }

        /// <summary>전체 글자 배율 (12-05, TextFitConfig.fontScale).</summary>
        public static float Scale()
        {
            var c = TextFitConfig.Active;
            return c != null ? Mathf.Max(1f, c.fontScale) : TextFitConfig.DefaultFontScale;
        }

        /// <summary>넘치는 줄은 잘라낸다 (예전 VerticalWrapMode.Truncate).</summary>
        public static void SetTruncate(TMP_Text t)
        {
            if (t != null) t.overflowMode = TextOverflowModes.Truncate;
        }

        public static TextAlignmentOptions ToAlignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }
    }

    /// <summary>
    /// 12-05 대화창 폴리싱: 보드 주민 대사·섬 홈 안내·튜토리얼·사연 창·인트로가 같은 글자 모양을 쓴다.
    /// 글꼴은 그대로(Noto Sans CJK = 한·일·중·영 글로벌), 본문을 굵게·진한 갈색·줄 간격 넉넉히, 이름표는 같은 주황 띠.
    /// </summary>
    /// <summary>
    /// 대사 상자 규격 하나 (12-08 피드백 "대사 창 일관화"): 인트로·섬 홈 튜토리얼·보드 튜토리얼·주문 대사가 같이 쓴다.
    /// - 상자는 화면 가로 4% 안쪽, 안전 영역 아래에서 BottomMargin 만큼 띄운다 (맨 밑에 붙지 않는다).
    /// - 이름표는 상자 왼쪽 위 모서리에 걸친 탭 (상자 높이 기준 NamePlateMin~Max).
    /// - 글자는 상자 전체 폭(왼쪽 정렬), ▼ 는 상자 오른쪽 아래.
    /// </summary>
    public static class DialogueBoxSpec
    {
        public const float SideMargin = 0.04f;
        public const float BottomMargin = 36f;
        public static readonly Vector2 NamePlateMin = new Vector2(0.03f, 0.9f);
        public static Vector2 NamePlateMax => new Vector2(Loc.ExpandedLocaleLayout ? 0.46f : 0.3f, 1.2f);
        public const float TextLeft = 0.05f, TextRight = 0.95f, TextBottom = 0.12f, TextTop = 0.84f;
        public static readonly Vector2 MarkOffset = new Vector2(-22f, 16f);
    }

    public static class DialogueStyle
    {
        public static readonly Color BodyColor = new Color(0.29f, 0.18f, 0.11f, 1f);
        public static readonly Color NamePlateColor = new Color(0.77f, 0.38f, 0.24f, 1f);
        public static readonly Color MarkColor = new Color(0.77f, 0.38f, 0.24f, 1f);
        public const float LineSpacing = 10f;
        public const float NameSize = 34f;
        public const float MarkSize = 34f;

        /// <summary>대사 본문: 굵게, 진한 갈색, 줄 간격, 굵은 획 여백.</summary>
        public static void Body(TMP_Text t)
        {
            if (t == null) return;
            t.fontStyle = FontStyles.Bold;
            t.color = BodyColor;
            t.lineSpacing = Loc.ExpandedLocaleLayout ? 7f : LineSpacing;
            float verticalPadding = Loc.ExpandedLocaleLayout ? 6f : 0f;
            float horizontalPadding = TextFitConfig.BoldInkPadding + (Loc.ExpandedLocaleLayout ? 5f : 0f);
            t.margin = new Vector4(horizontalPadding, verticalPadding, horizontalPadding, verticalPadding);
        }

        /// <summary>이름표 글자: 굵게, 흰색.</summary>
        public static void Name(TMP_Text t)
        {
            if (t == null) return;
            t.fontStyle = FontStyles.Bold;
            t.color = Color.white;
            t.margin = new Vector4(TextFitConfig.BoldInkPadding, 0f, TextFitConfig.BoldInkPadding, 0f);
        }
    }
}
