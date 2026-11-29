using System;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CatMergeTown.Ads
{
    /// <summary>광고 팝업·에너지 바가 런타임에 UI 를 만들 때 쓰는 작은 도우미 (씬 YAML 을 손으로 쓰지 않기 위해).</summary>
    internal static class AdUi
    {
        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one);

        public static Image Image(RectTransform rt, Sprite sprite, Color fallback)
        {
            var img = rt.gameObject.AddComponent<Image>();
            SetSprite(img, sprite, fallback);
            return img;
        }

        public static void SetSprite(Image img, Sprite sprite, Color fallback)
        {
            img.sprite = sprite;
            img.color = sprite != null ? Color.white : fallback;
            img.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        }

        /// <summary>한글 TMP 글자 (T-051: CmtText 를 거쳐 게임 폰트를 쓴다).</summary>
        public static TMP_Text Text(RectTransform rt, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
            => CmtText.Add(rt.gameObject, text, size, color, anchor);

        public static Button Button(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Sprite sprite,
            Color fallback, string label, int fontSize, UnityAction onClick, out TMP_Text labelText)
        {
            var rt = Rect(name, parent, anchorMin, anchorMax);
            var img = Image(rt, sprite, fallback);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);
            labelText = Text(Stretch("Label", rt), label, fontSize, Color.black);
            return btn;
        }

        /// <summary>버튼 켜기/끄기 — interactable 과 비활성 아트(ui_btn_disabled)를 함께 바꾼다.</summary>
        public static void SetEnabled(Button button, bool enabled, Sprite enabledSprite, Sprite disabledSprite, Color enabledFallback)
        {
            if (button == null) return;
            button.interactable = enabled;
            var img = button.targetGraphic as Image;
            if (img == null) return;
            if (enabled) SetSprite(img, enabledSprite, enabledFallback);
            else SetSprite(img, disabledSprite != null ? disabledSprite : enabledSprite, new Color(0.6f, 0.6f, 0.6f));
        }

        /// <summary>남은 시간 표기 m:ss (올림).</summary>
        public static string FormatTime(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0d, seconds));
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
