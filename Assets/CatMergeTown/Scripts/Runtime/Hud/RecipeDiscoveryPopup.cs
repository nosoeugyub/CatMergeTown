using CatMergeTown.Ads;
using CatMergeTown.Data;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// "새 레시피 발견!" 팝업 (12-09 이종머지, 기획 초안). 레시피를 처음 만들었을 때 한 번 뜬다 — 뒤 딤드, 재료 2개 → 결과물.
    /// 공용 팝업과 같은 배경과 버튼을 쓰며, 아이콘이 없으면 이름을 표시한다.
    /// </summary>
    public class RecipeDiscoveryPopup : MonoBehaviour
    {
        public const string RootName = "RecipeDiscoveryPopup";
        public const string Title = "새 레시피 발견!";

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color OkColor = new Color(0.45f, 0.78f, 0.4f);

        private RectTransform _root;
        private TMP_Text _formula;
        private Image _iconA, _iconB, _iconOut;
        private TMP_Text _nameA, _nameB, _nameOut;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public RecipeRow Recipe { get; private set; }

        /// <summary>"재료 + 재료 → 결과물" 한 줄.</summary>
        public string FormulaText => _formula != null ? _formula.text : null;

        public void Open(GameDatabase db, RecipeRow recipe)
        {
            if (recipe == null) return;
            Recipe = recipe;
            Build();
            string a = ItemName(db, recipe.InA), b = ItemName(db, recipe.InB), o = ItemName(db, recipe.Out);
            _formula.text = $"{a} + {b} → {o}";
            Apply(db, recipe.InA, _iconA, _nameA, a);
            Apply(db, recipe.InB, _iconB, _nameB, b);
            Apply(db, recipe.Out, _iconOut, _nameOut, o);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (_root.parent == transform) transform.SetAsLastSibling();
            if (UiTween.Live) UiTween.ScaleFromTo(_root.Find("Panel"), 0.6f, 1f, 0.3f, UiTween.OutBack);
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public static string ItemName(GameDatabase db, ItemRef item) =>
            db != null && db.TryGetItem(item, out var row) && !string.IsNullOrEmpty(row.Name) ? row.Name : item.ToString();

        private static void Apply(GameDatabase db, ItemRef item, Image icon, TMP_Text label, string name)
        {
            var sprite = db?.Icons?.GetItemIcon(item);
            CmtImage.ApplyIcon(icon, sprite);
            label.text = name;
        }

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            FullBleedRect.Attach(_root);
            CmtImage.CreateSolidImage(_root, DimColor);

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(900f, 720f);
            var skin = GetComponent<AdPopupController>();
            CmtImage.CreateSlicedImage(panel, skin != null ? skin.PopupSprite : null, PanelColor);
            var title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.83f), new Vector2(0.95f, 0.97f)), Title, 56, new Color(0.2f, 0.5f, 0.2f));
            title.fontStyle = FontStyles.Bold;
            if (skin != null && skin.PopupSprite != null) PopupSkin.RibbonTitle(panel, title, 0.76f);

            MakeSlot(panel, "InA", 0.04f, 0.30f, out _iconA, out _nameA);
            AdUi.Text(AdUi.Rect("Plus", panel, new Vector2(0.30f, 0.45f), new Vector2(0.38f, 0.72f)), "+", 64, new Color32(124, 74, 35, 255));
            MakeSlot(panel, "InB", 0.38f, 0.64f, out _iconB, out _nameB);
            AdUi.Text(AdUi.Rect("Arrow", panel, new Vector2(0.64f, 0.45f), new Vector2(0.72f, 0.72f)), "→", 64, new Color32(124, 74, 35, 255));
            MakeSlot(panel, "Out", 0.72f, 0.98f, out _iconOut, out _nameOut);

            _formula = AdUi.Text(AdUi.Rect("Formula", panel, new Vector2(0.05f, 0.25f), new Vector2(0.95f, 0.36f)), "", 30, new Color(0.35f, 0.3f, 0.25f));
            AdUi.Button("OkButton", panel, new Vector2(0.3f, 0.05f), new Vector2(0.7f, 0.2f), skin != null ? skin.PrimaryButtonSprite : null, OkColor, "좋아요", 40, Close, out _);
            _root.gameObject.SetActive(false);
        }

        private static void MakeSlot(RectTransform panel, string name, float x0, float x1, out Image icon, out TMP_Text label)
        {
            var slot = AdUi.Rect(name, panel, new Vector2(x0, 0.38f), new Vector2(x1, 0.8f));
            icon = CmtImage.CreateIconImage(AdUi.Rect("Icon", slot, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 1f)));
            icon.raycastTarget = false;
            label = AdUi.Text(AdUi.Rect("Name", slot, new Vector2(0f, 0f), new Vector2(1f, 0.28f)), "", 28, new Color32(92, 53, 26, 255));
        }
    }
}
