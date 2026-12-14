using System;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Cloud
{
    /// <summary>이 폰과 서버에 서로 다른 진행이 있을 때 어느 쪽으로 할지 묻는 창. 고르기 전에는 닫히지 않는다.</summary>
    public sealed class CloudChoiceView : MonoBehaviour
    {
        public Button ServerButton { get; private set; }
        public Button PhoneButton { get; private set; }

        public static CloudChoiceView Open(CloudSnapshot server, CloudSnapshot phone, AdPopupController skin, Action useServer, Action usePhone)
        {
            if (skin == null) return null;
            var root = AdUi.Stretch("CloudChoice", skin.transform);
            FullBleedRect.Attach(root);
            CmtImage.CreateSolidImage(root, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = true; // 뒤 화면 터치 막기
            var view = root.gameObject.AddComponent<CloudChoiceView>();
            view.Build(root, server, phone, skin, useServer, usePhone);
            root.SetAsLastSibling();
            return view;
        }

        public static string Describe(CloudSnapshot s)
        {
            var when = DateTimeOffset.FromUnixTimeSeconds(s.savedAtUnix).LocalDateTime;
            return $"끝낸 마을 {s.completedVillages}개 · 다이아 {s.diamonds}개\n{when.Month}월 {when.Day}일 {when:HH:mm} 저장";
        }

        private void Build(RectTransform root, CloudSnapshot server, CloudSnapshot phone, AdPopupController skin, Action useServer, Action usePhone)
        {
            var dark = new Color(0.35f, 0.25f, 0.2f);
            var panel = AdUi.Rect("Panel", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(900f, 980f);
            AdUi.Image(panel, skin.PopupSprite, new Color(1f, 0.97f, 0.9f));
            var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.88f), new Vector2(0.95f, 0.98f)), "어디서 이어 할까요?", 48, dark);
            PopupSkin.RibbonTitle(panel, title);
            AdUi.Text(AdUi.Rect("Body", panel, new Vector2(0.08f, 0.72f), new Vector2(0.92f, 0.86f)),
                "저장된 진행이 두 개 있어요.\n고르지 않은 진행은 사라져요.", 34, dark);
            ServerButton = Row(panel, "Server", 0.38f, "서버에 저장된 진행", Describe(server), skin, () => Pick(useServer));
            PhoneButton = Row(panel, "Phone", 0.06f, "이 폰의 진행", Describe(phone), skin, () => Pick(usePhone));
        }

        private static Button Row(RectTransform panel, string name, float y, string label, string detail, AdPopupController skin, Action pick)
        {
            AdUi.Text(AdUi.Rect(name + "Detail", panel, new Vector2(0.08f, y + 0.15f), new Vector2(0.92f, y + 0.3f)), detail, 32,
                new Color(0.35f, 0.25f, 0.2f));
            return AdUi.Button(name + "Button", panel, new Vector2(0.14f, y), new Vector2(0.86f, y + 0.14f), skin.PrimaryButtonSprite,
                new Color(0.6f, 0.85f, 0.7f), label, 38, () => pick(), out _);
        }

        private void Pick(Action action)
        {
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
            action?.Invoke();
        }
    }
}
