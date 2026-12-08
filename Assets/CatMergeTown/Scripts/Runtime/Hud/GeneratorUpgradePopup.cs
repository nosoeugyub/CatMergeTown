using CatMergeTown.Ads;
using CatMergeTown.Economy;
using CatMergeTown.Generators;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 생산기 업그레이드 팝업 (4차, 12-08 확정). 보드 생산기 오른쪽 위 레벨 칩을 누르면 열린다.
    /// 위: 생산기 이름 · 레벨. 가운데: 지금 효과 → 다음 효과, 보유 조각 / 필요 조각. 아래: [올리기] [닫기].
    /// 조각은 재료 보관함(Materials)에서 쓴다. 그림이 정해지기 전이라 단색 상자로 그린다 (뒤는 딤드).
    /// </summary>
    public class GeneratorUpgradePopup : MonoBehaviour
    {
        public const string RootName = "GeneratorUpgradePopup";

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color UpgradeColor = new Color(0.45f, 0.78f, 0.4f);
        private static readonly Color CloseColor = new Color(0.85f, 0.85f, 0.85f);

        private RectTransform _root;
        private TMP_Text _title, _current, _next, _pieces, _notice;
        private Button _upgradeButton;

        public GeneratorService Service { get; private set; }
        public string GenId { get; private set; }
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public Button UpgradeButton => _upgradeButton;
        public string Notice => _notice != null ? _notice.text : null;
        public string PiecesText => _pieces != null ? _pieces.text : null;

        public void Open(GeneratorService service, string genId)
        {
            if (service == null || !service.Has(genId)) return;
            Service = service;
            GenId = genId;
            Build();
            _notice.text = "";
            Refresh();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            if (_root.parent == transform) transform.SetAsLastSibling();
        }

        public void Close()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        /// <summary>[올리기] 버튼과 같은 동작.</summary>
        public bool Upgrade()
        {
            if (Service == null) return false;
            bool ok = Service.TryUpgrade(GenId);
            if (_notice != null)
                _notice.text = ok ? $"Lv{Service.GetLevel(GenId)} 이 됐어요" :
                    !Service.IsUnlocked(GenId) ? "건물을 고쳐야 쓸 수 있어요" :
                    Service.GetPiecesToNext(GenId) == 0 ? "최고 레벨이에요" : "생산기 조각이 모자라요";
            Refresh();
            return ok;
        }

        private void Refresh()
        {
            if (_root == null || Service == null) return;
            int level = Service.GetLevel(GenId);
            int baseCap = Service.GetCapacity(GenId) - GeneratorLevels.CapacityBonus(level);
            string name = DisplayName(GenId);
            _title.text = GeneratorLevels.IsMax(level) ? $"{name}  Lv{level} (왕관)" : $"{name}  Lv{level}";
            _current.text = "지금: " + GeneratorLevels.Describe(level, baseCap);
            int need = GeneratorLevels.PiecesToNext(level);
            int have = Materials.Count(GeneratorLevels.PieceMaterialId);
            if (need == 0)
            {
                _next.text = "최고 레벨이에요";
                _pieces.text = $"생산기 조각 {have}개";
            }
            else
            {
                _next.text = $"Lv{level + 1}: " + GeneratorLevels.Describe(level + 1, baseCap);
                _pieces.text = $"생산기 조각 {have} / {need}";
            }
            _upgradeButton.interactable = Service.CanUpgrade(GenId);
        }

        /// <summary>표시 이름 (generators.csv name). 없으면 gen_id.</summary>
        public System.Func<string, string> NameOf { get; set; }

        private string DisplayName(string genId) => NameOf?.Invoke(genId) ?? genId;

        private void Build()
        {
            if (_root != null) return;
            _root = AdUi.Stretch(RootName, transform);
            FullBleedRect.Attach(_root);
            CmtImage.CreateSolidImage(_root, DimColor);

            var panel = AdUi.Rect("Panel", _root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            panel.sizeDelta = new Vector2(860f, 760f);
            CmtImage.CreateSolidImage(panel, PanelColor);
            _title = AdUi.Text(AdUi.Rect("Title", panel, new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.97f)), "", 50, Color.black);
            _title.fontStyle = FontStyles.Bold;
            _current = AdUi.Text(AdUi.Rect("Current", panel, new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.8f)), "", 36, Color.black);
            _next = AdUi.Text(AdUi.Rect("Next", panel, new Vector2(0.05f, 0.55f), new Vector2(0.95f, 0.67f)), "", 36, new Color(0.2f, 0.5f, 0.2f));
            _pieces = AdUi.Text(AdUi.Rect("Pieces", panel, new Vector2(0.05f, 0.4f), new Vector2(0.95f, 0.52f)), "", 40, new Color(0.45f, 0.3f, 0.1f));
            _pieces.fontStyle = FontStyles.Bold;
            _notice = AdUi.Text(AdUi.Rect("Notice", panel, new Vector2(0.05f, 0.28f), new Vector2(0.95f, 0.38f)), "", 30, new Color(0.35f, 0.35f, 0.35f));
            _upgradeButton = AdUi.Button("UpgradeButton", panel, new Vector2(0.08f, 0.05f), new Vector2(0.52f, 0.22f), null, UpgradeColor,
                "올리기", 40, () => Upgrade(), out _);
            AdUi.Button("CloseButton", panel, new Vector2(0.58f, 0.05f), new Vector2(0.92f, 0.22f), null, CloseColor, "닫기", 40, Close, out _);
            _root.gameObject.SetActive(false);
        }
    }
}
