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
        /// </summary>
        public static TextMeshProUGUI Add(GameObject go, string text, float size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = go.GetComponent<TextMeshProUGUI>();
            if (t == null) t = go.AddComponent<TextMeshProUGUI>();
            Apply(t);
            t.text = text ?? "";
            t.fontSize = size;
            t.color = color;
            t.alignment = ToAlignment(anchor);
            t.raycastTarget = false;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>글자에 게임 폰트를 입힌다 (폰트 에셋이 없으면 그대로 둔다).</summary>
        public static void Apply(TMP_Text t)
        {
            if (t == null) return;
            var f = Font;
            if (f != null && t.font != f) t.font = f;
        }

        /// <summary>칸에 맞춰 글자 크기를 줄인다 (예전 resizeTextForBestFit).</summary>
        /// <summary>글자 외곽선 (T-087: 배경 위에 바로 올리는 문구 가독성). width 는 TMP 외곽선 두께(0~1).</summary>
        public static void SetOutline(TMP_Text t, Color color, float width)
        {
            if (t == null) return;
            // 글자마다 머티리얼 사본을 만들어 외곽선 값을 넣는다 (공유 폰트 머티리얼은 그대로).
            var m = t.fontMaterial;
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetColor(ShaderUtilities.ID_OutlineColor, color);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, width); // 외곽선이 글자 면을 파먹지 않게 면을 같은 만큼 키운다
            t.fontMaterial = m;
            t.UpdateMeshPadding();
        }

        public static void SetAutoSize(TMP_Text t, float min, float max)
        {
            if (t == null) return;
            t.enableAutoSizing = true;
            t.fontSizeMin = min;
            t.fontSizeMax = max;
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
}
