using CatMergeTown.AssetLoading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 창(팝업) 공통 꾸밈 (12-12 아트 A30): 창 위쪽 테두리에 걸친 제목 리본 + 둥근 닫기 배지.
    /// 그림(ui_ribbon_title·ui_badge_close)은 Addressables 라벨 badge 로 미리 불러온다.
    /// ui_btn_close 는 씬이 직접 써서 빌드 때 Addressables 등록에서 빠진다(T-054) → 같은 그림을 ui_badge_close 로 따로 둔다. 아직 없으면 아무것도 바꾸지 않고 false —
    /// 창을 열 때마다 불러도 된다 (한 번 입히면 다시 만들지 않는다).
    /// </summary>
    public static class PopupSkin
    {
        public const string RibbonSpriteName = "ui_ribbon_title", CloseSpriteName = "ui_badge_close";
        public const string RibbonName = "TitleRibbon";

        private const float RibbonHeight = 112f;
        private const float RibbonDrop = 22f;    // 리본 가운데가 창 위 끝보다 이만큼 아래
        private const float BodyLift = 10f;      // 리본 그림에서 글자 띠는 가운데보다 조금 위 (아래는 접힌 꼬리)
        private const float BodyHeight = 66f;
        private static readonly Color TitleColor = new Color32(255, 250, 236, 255);

        /// <summary>제목을 리본 위로 옮긴다. <paramref name="width"/> = 창 너비 대비 리본 너비.</summary>
        public static bool RibbonTitle(RectTransform box, TMP_Text title, float width = 0.7f)
        {
            if (box == null || title == null) return false;
            if (box.Find(RibbonName) != null) return true;
            var sprite = AddressableAssetStore.Find<Sprite>(RibbonSpriteName);
            if (sprite == null) return false;

            var go = new GameObject(RibbonName, typeof(RectTransform)) { layer = box.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(box, false);
            Place(rt, width, 0f, RibbonHeight, -RibbonDrop);
            var img = CmtImage.CreateSlicedImage(go, sprite, Color.white);
            img.raycastTarget = false;
            SliceFitHeight.Attach(img); // 접힌 끝이 찌그러지지 않게
            rt.SetSiblingIndex(title.transform.GetSiblingIndex()); // 글자 바로 뒤

            Place(title.rectTransform, width, 130f, BodyHeight, -RibbonDrop + BodyLift);
            title.color = TitleColor;
            title.alignment = TextAlignmentOptions.Center;
            return true;
        }

        private static void Place(RectTransform rt, float width, float inset, float height, float y)
        {
            rt.anchorMin = new Vector2(0.5f - width * 0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f + width * 0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(-inset, height);
            rt.anchoredPosition = new Vector2(0f, y);
        }

        /// <summary>글자 X 버튼을 둥근 닫기 배지로 바꾼다.</summary>
        public static bool CloseBadge(Button button)
        {
            if (button == null) return false;
            var img = button.targetGraphic as Image;
            var sprite = AddressableAssetStore.Find<Sprite>(CloseSpriteName);
            if (img == null || sprite == null) return false;
            if (img.sprite == sprite) return true;
            CmtImage.ApplyIcon(img, sprite);
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "";
            return true;
        }
    }
}
