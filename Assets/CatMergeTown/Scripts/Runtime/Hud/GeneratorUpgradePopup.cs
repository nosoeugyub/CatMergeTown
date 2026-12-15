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
    /// 조각은 재료 보관함(Materials)에서 쓴다. 충전량, 충전 시간, 확률을 비교한다.
    /// </summary>
    public class GeneratorUpgradePopup : MonoBehaviour
    {
        public const string RootName = "GeneratorUpgradePopup";

        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new Color(1f, 0.97f, 0.9f);
        private static readonly Color UpgradeColor = new Color(0.45f, 0.78f, 0.4f);
        private static readonly Color CloseColor = new Color(0.85f, 0.85f, 0.85f);

        private RectTransform _root;
        private float _nextClick;
        private TMP_Text _title, _level, _pieces, _notice, _buttonLabel;
        private readonly TMP_Text[] _before = new TMP_Text[3], _after = new TMP_Text[3], _arrows = new TMP_Text[3];
        private RectTransform _panel, _materials, _fill;
        private Button _confirm;
        private Image _icon;
        private AdPopupController _skin;
        private static readonly Color Ink = new Color32(92, 53, 26, 255);
        private static readonly Color Green = new Color32(33, 125, 65, 255);
        public System.Func<string, Sprite> IconOf { get; set; }
        private Button _upgradeButton;

        public GeneratorService Service { get; private set; }
        public string GenId { get; private set; }
        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public Button UpgradeButton => _upgradeButton;
        public string Notice { get; private set; }
        public string PiecesText => _pieces != null ? _pieces.text : null;

        public void Open(GeneratorService service, string genId)
        {
            if (service == null || !service.Has(genId)) return;
            Service = service;
            GenId = genId;
            Build();
            _nextClick = 0f;
            Notice = "";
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
            Notice = ok ? $"Lv{Service.GetLevel(GenId)} 이 됐어요" :
                    !Service.IsUnlocked(GenId) ? "건물을 고쳐야 쓸 수 있어요" :
                    Service.GetPiecesToNext(GenId) == 0 ? "최고 레벨이에요" : "강화 조각이 모자라요";
            Refresh();
            if (ok && Application.isPlaying && _icon != null && IsOpen)
            {
                PlayerPrefs.SetInt("CMT.FirstUpgrade.v1",1);
                _notice.text = $"Lv.{Service.GetLevel(GenId)} 강화 성공!";
                UiFx.SparkleBurst(_panel, _icon.transform.position, 160f, UiFx.SparkleGold);
                StartCoroutine(Pop());
            }
            return ok;
        }

        private void OnUpgradeClick()
        {
            if (Time.unscaledTime < _nextClick || !IsOpen) return;
            _nextClick = Time.unscaledTime + .4f;
            Upgrade();
        }

        private System.Collections.IEnumerator Pop()
        {
            for (float t = 0; t < 0.32f; t += Time.unscaledDeltaTime)
            {
                _icon.transform.localScale = Vector3.one * (1f + .13f * Mathf.Sin(Mathf.PI * t / .32f));
                yield return null;
            }
            _icon.transform.localScale = Vector3.one;
        }

        private void Stat(int i, double a, double b, string suffix, bool max)
        {
            _before[i].text = max ? "" : a.ToString("0.#") + suffix;
            _arrows[i].text = max ? "" : "→";
            _after[i].text = b.ToString("0.#") + suffix;
            _after[i].color = !max && a != b ? Green : Ink;
        }

        private void Refresh()
        {
            if (_root == null || Service == null) return;
            int level = Service.GetLevel(GenId);
            bool max = GeneratorLevels.IsMax(level);
            int next = max ? level : level + 1;
            int cap = Service.GetCapacity(GenId);
            int need = Service.GetPiecesToNext(GenId);
            int have = Materials.Count(Service.PieceStore ?? Materials.Store, GeneratorLevels.PieceMaterialId);
            bool unlocked = Service.IsUnlocked(GenId);
            bool ready = Service.CanUpgrade(GenId);
            _title.text = DisplayName(GenId);
            _level.text = max ? $"Lv.{level}   최고 레벨" : $"Lv.{level}  →  Lv.{next}";
            CmtImage.ApplyIcon(_icon, IconOf?.Invoke(GenId));
            Stat(0, cap, cap + GeneratorLevels.CapacityBonus(next) - GeneratorLevels.CapacityBonus(level), "", max);
            Stat(1, Service.GetCooldownSec(GenId), Service.CooldownAtLevel(GenId, next), "초", max);
            Stat(2, Service.GetBonusOutputPct(GenId), Service.BonusAtLevel(next), "%", max);
            _materials.gameObject.SetActive(!max);
            _notice.rectTransform.anchorMin = new Vector2(.08f,max ? .254f : .19f);
            _notice.rectTransform.anchorMax = new Vector2(.92f,max ? .335f : .255f);
            _pieces.text = max ? $"강화 조각 {have}개" : $"강화 조각 {have} / {need}";
            _fill.anchorMax = new Vector2(need > 0 ? Mathf.Clamp01((float)have / need) : 0f, 1f);
            _fill.GetComponent<Image>().color = ready ? Green : new Color32(245,157,36,255);
            _notice.text = !unlocked ? "건물을 먼저 고쳐 주세요" : max ? "최고 레벨에 도달했어요!" :
                ready ? $"강화하면 조각 {need}개를 사용해요" : $"조각 {Mathf.Max(0,need-have)}개가 더 필요해요";
            if (ready && level == 1 && Application.isPlaying && !PlayerPrefs.HasKey("CMT.FirstUpgrade.v1"))
                _notice.text = $"조각 {need}개로 충전량을 {GeneratorLevels.CapacityPerLevel}만큼 늘려요!";
            _notice.color = ready || max ? Green : Ink;
            _upgradeButton.gameObject.SetActive(!max);
            _confirm.gameObject.SetActive(max);
            _buttonLabel.text = !unlocked ? "건물 수리 필요" : $"Lv.{next}로 강화";
            AdUi.SetEnabled(_upgradeButton, ready, _skin?.PrimaryButtonSprite, _skin?.DisabledButtonSprite, UpgradeColor);
            _buttonLabel.color = ready ? Color.white : Ink;
        }

        public System.Func<string, string> NameOf { get; set; }
        private string DisplayName(string genId) => NameOf?.Invoke(genId) ?? genId;

        private void Build()
        {
            if (_root != null) return;
            _skin = GetComponent<AdPopupController>();
            _root = AdUi.Stretch(RootName, transform);
            FullBleedRect.Attach(_root);
            CmtImage.CreateSolidImage(_root, DimColor);
            _panel = AdUi.Rect("Panel", _root, Vector2.one * .5f, Vector2.one * .5f);
            _panel.sizeDelta = new Vector2(920, 1060);
            CmtImage.CreateSlicedImage(_panel, _skin?.PopupSprite, PanelColor);
            RectTransform Box(string key, float x, float y, float w, float h) =>
                AdUi.Rect(key, _panel, new Vector2(x,y), new Vector2(x+w,y+h));
            TMP_Text Label(string key, string value, int font, float x, float y, float w, float h)
            {
                var text = AdUi.Text(Box(key,x,y,w,h),value,font,Ink);
                text.fontStyle = FontStyles.Bold;
                text.enableWordWrapping = false;
                CmtText.Fit(text, TextSlots.GeneratorUpgrade);
                text.fontSizeMax = font;
                text.raycastTarget = false;
                return text;
            }
            var header = Label("Header","생산기 강화",50,.15f,.884f,.70f,.085f);
            if (_skin != null && _skin.PopupSprite != null) PopupSkin.RibbonTitle(_panel, header, .66f);
            var close = AdUi.Button("CloseButton",_panel,new Vector2(.88f,.89f),new Vector2(1.01f,1.003f),
                null,CloseColor,"X",45,Close,out _);
            PopupSkin.CloseBadge(close);
            _icon = CmtImage.CreateIconImage(Box("Generator",.14f,.65f,.25f,.21f));
            _icon.raycastTarget = false;
            _title = Label("Title","",56,.40f,.75f,.48f,.09f);
            _level = Label("Level","",42,.40f,.67f,.48f,.08f);
            _level.color = Green;
            string[] names = { "최대 충전량","재충전 시간","2단계 생산 확률" };
            for (int i=0; i<3; ++i)
            {
                float y=.554f-.08f*i;
                CmtImage.CreateSolidImage(Box("Row"+i,.085f,y,.83f,.077f),new Color(1f,1f,1f,.61f)).raycastTarget=false;
                Label("Stat"+i,names[i],34,.11f,y,.37f,.077f).alignment=TextAlignmentOptions.MidlineLeft;
                _before[i]=Label("Before"+i,"",35,.48f,y,.16f,.077f);
                _arrows[i]=Label("Arrow"+i,"",33,.64f,y,.07f,.077f);
                _after[i]=Label("After"+i,"",38,.71f,y,.18f,.077f);
            }
            _materials=AdUi.Stretch("Materials",_panel);
            var puzzle=Box("Puzzle",.20f,.304f,.073f,.067f);
            puzzle.SetParent(_materials,false);
            CmtImage.CreateIconImage(puzzle,CatMergeTown.Data.IconService.UpgradePiece ?? CatMergeTown.Board.BoardBadgeIcons.Hammer(),Color.clear).raycastTarget=false;
            _pieces=Label("Pieces","",37,.28f,.30f,.52f,.073f);
            _pieces.transform.SetParent(_materials,false);
            var bar=Box("Track",.12f,.263f,.76f,.028f);
            bar.SetParent(_materials,false);
            CmtImage.CreateSolidImage(bar,new Color32(221,190,146,255)).raycastTarget=false;
            _fill=AdUi.Stretch("Fill",bar);
            CmtImage.CreateSolidImage(_fill,Green).raycastTarget=false;
            _notice=Label("Notice","",32,.08f,.19f,.84f,.065f);
            Vector2 lo=new Vector2(.18f,.052f), hi=new Vector2(.82f,.184f);
            _upgradeButton=AdUi.Button("UpgradeButton",_panel,lo,hi,null,UpgradeColor,"강화",42,OnUpgradeClick,out _buttonLabel);
            _upgradeButton.transition=Selectable.Transition.None;
            _buttonLabel.fontStyle=FontStyles.Bold;
            _confirm=AdUi.Button("Confirm",_panel,lo,hi,_skin?.PrimaryButtonSprite,UpgradeColor,"확인",42,Close,out _);
            _root.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            Vector2 size=_root.rect.size;
            _panel.localScale=Vector3.one*Mathf.Min(1f,Mathf.Min(size.x*.89f/920f,size.y*.89f/1060f));
        }
    }
}
