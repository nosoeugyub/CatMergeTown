using CatMergeTown.Energy;
using CatMergeTown.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Ads
{
    /// <summary>
    /// 상단 에너지 바 (메커닉 §5 "에너지(숫자 + 다음 회복까지 남은 시간)") + 에너지 충전 광고 진입 [+] 버튼 (M8 노출 위치).
    /// [+] → 광고 확인 팝업(에너지 충전). 오늘 에너지 광고를 다 보면 [+] 가 비활성화된다.
    /// HUD 정식 배치 작업 전 임시 위치다. UI 는 처음 필요할 때 코드로 만든다.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnergyBarView : MonoBehaviour
    {
        [SerializeField] private AdPopupController popups;

        [Header("UI 아트 (T-038) — 비어 있으면 단색")]
        [SerializeField] private Sprite backgroundSprite;
        [SerializeField] private Sprite adButtonSprite;
        [SerializeField] private Sprite disabledButtonSprite;

        private static readonly Color AdFallback = new Color(1f, 0.8f, 0.3f);

        private TMP_Text _value;
        private TMP_Text _timer;
        private Button _adButton;
        private bool _plusBadge;

        public AdPopupController Popups
        {
            get => popups;
            set => popups = value;
        }

        public Button AdButton => _adButton;
        public TMP_Text ValueText => _value;
        public TMP_Text TimerText => _timer;

        public void SetArt(Sprite background, Sprite adButton, Sprite disabled)
        {
            backgroundSprite = background;
            adButtonSprite = adButton;
            disabledButtonSprite = disabled;
        }

        private void Update() => Refresh();

        /// <summary>숫자·남은 시간·[+] 활성을 다시 그린다.</summary>
        public void Refresh()
        {
            BuildUi();
            EnergyService energy = popups != null ? popups.Energy : null;
            if (energy == null)
            {
                _value.text = "-";
                _timer.text = "";
            }
            else
            {
                _value.text = Hud.HudFormat.EnergyCount(energy); // 12-11 "현재/상한" (상한을 넘으면 초록, 회복 멈춤)
                _timer.text = Hud.HudFormat.EnergyTimer(energy); // 상한 이상이면 표시하지 않음 (M4 일시정지)
            }
            bool can = popups != null && energy != null && popups.CanWatch(AdType.EnergyRefill);
            if (_plusBadge) { _adButton.interactable = can; _adButton.targetGraphic.color = can ? Color.white : new Color(0.62f, 0.62f, 0.62f); }
            else AdUi.SetEnabled(_adButton, can, adButtonSprite, disabledButtonSprite, AdFallback);
        }

        private void OnAdButton()
        {
            if (popups == null || !popups.CanWatch(AdType.EnergyRefill)) return;
            popups.OpenAdConfirm(AdType.EnergyRefill);
        }

        public void BuildUi()
        {
            if (_value != null) return;
            CatMergeTown.Hud.TopHudView.RegisterHudArt(null, backgroundSprite); // 12-08: 게임 전체 에너지 아이콘 = 이 바의 번개
            var root = (RectTransform)transform;
            CatMergeTown.Hud.TopHudView.AddBarShadow(root, backgroundSprite); // 12-11 아트 A04
            var bg = AdUi.Stretch("Background", root);
            SliceFitHeight.Attach(AdUi.Image(bg, backgroundSprite, Color.white)); // 12-11 A03: 골드·다이아와 같은 불투명 // 왼쪽 번개가 홀쭉해지지 않게
            bg.GetComponent<Image>().raycastTarget = false;

            _value = AdUi.Text(AdUi.Rect("Value", root, new Vector2(0.24f, 0f), new Vector2(0.48f, 1f)), "-", 44, Color.black);
            _value.fontStyle = FontStyles.Bold;
            _value.richText = true;
            CmtText.Fit(_value, TextSlots.HudEnergy); // "35/35" 가 칸에 들어가게 줄어든다
            CatMergeTown.Hud.TopHudView.HudNumber(_value); // 12-11 아트 A03: 골드·다이아와 같은 숫자
            CatMergeTown.Hud.TopHudView.AddHudIcon(root, CatMergeTown.Hud.TopHudView.LeftIconOf(backgroundSprite));
            _timer = AdUi.Text(AdUi.Rect("Timer", root, new Vector2(0.48f, 0f), new Vector2(0.76f, 1f)), "", 32,
                new Color(0.3f, 0.3f, 0.3f));
            // 12-11 아트 A06: 분홍 젤리 + 가는 '+' → 초록 원 배지 + 굵은 흰 '+', 막대 오른쪽 끝에 걸친다
            var plus = CatMergeTown.Board.BoardBadgeIcons.Plus();
            _plusBadge = plus != null;
            _adButton = _plusBadge
                ? AdUi.Button("AdButton", root, new Vector2(0.78f, -0.12f), new Vector2(1.04f, 1.12f), plus, AdFallback, "", 44, OnAdButton, out _)
                : AdUi.Button("AdButton", root, new Vector2(0.77f, 0.1f), new Vector2(0.98f, 0.9f), adButtonSprite, AdFallback, "+", 44, OnAdButton, out _);
            if (_plusBadge) ((Image)_adButton.targetGraphic).preserveAspect = true;
        }
    }
}
