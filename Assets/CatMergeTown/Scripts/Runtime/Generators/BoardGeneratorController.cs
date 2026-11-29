using System;
using CatMergeTown.Board;
using CatMergeTown.Energy;
using CatMergeTown.Timing;
using UnityEngine;
using UnityEngine.UI;

namespace CatMergeTown.Generators
{
    /// <summary>
    /// 머지 보드 화면의 생산기 탭 처리 (M3). BoardView 와 같은 오브젝트에 붙는다.
    /// - 보드 모델이 연결되면(마을 시작) GeneratorService 를 만든다.
    /// - 생산기 탭 → GeneratorService.Tap.
    /// - "보드가 가득 찼어요" / 쿨타임 남은 시간 + 광고 버튼을 임시 안내(토스트)로 띄운다.
    ///   정식 팝업 아트(T-038/T-039)와 광고 흐름(M8)은 해당 작업에서 이 이벤트들에 연결한다.
    /// 에너지 서비스는 Energy 로 주입할 수 있고, 없으면 기본 서비스(GameTime·기기 저장)를 만든다.
    /// </summary>
    [RequireComponent(typeof(BoardView))]
    public class BoardGeneratorController : MonoBehaviour
    {
        public const string ToastObjectName = "GeneratorToast";

        [Header("임시 안내 표시 (UI 연출 값 — 아트 연결 전)")]
        [Tooltip("안내가 떠 있는 시간(실제 초)")]
        [Min(0.1f)] [SerializeField] private float toastSeconds = 1.6f;

        private BoardView _view;
        private RectTransform _toast;
        private Text _toastText;
        private GameObject _adButton;
        private float _toastHideAt;
        private string _adGenId;

        public GeneratorService Service { get; private set; }

        /// <summary>에너지 서비스 (HUD 등과 같은 인스턴스를 쓰려면 마을 시작 전에 넣는다).</summary>
        public EnergyService Energy { get; set; }

        /// <summary>생산기 상태 저장소 (T-019 기기 저장 파일). null 이면 PlayerPrefs. 다음 마을 연결부터 적용.</summary>
        public IGeneratorStateStore StateStore { get; set; }

        private IGeneratorModifiers _modifiers;

        /// <summary>증강 보정 (M7 cooldown_down·capacity_up). 넣으면 지금 서비스와 이후 만드는 서비스에 적용된다.</summary>
        public IGeneratorModifiers Modifiers
        {
            get => _modifiers;
            set
            {
                _modifiers = value;
                if (Service != null) Service.Modifiers = value;
            }
        }

        /// <summary>쿨타임 중 탭 → 광고 버튼 노출 (M8 광고 작업이 구독한다).</summary>
        public event Action<GeneratorCooldownInfo> AdButtonShown;

        /// <summary>광고 버튼을 눌렀다 (gen_id). AdPopupController 가 광고 확인 팝업을 띄운다.</summary>
        public event Action<string> AdRequested;

        /// <summary>에너지가 모자라 생산하지 못했다 (gen_id). AdPopupController 가 에너지 부족 팝업을 띄운다.</summary>
        public event Action<string> EnergyShortageTapped;

        /// <summary>쿨타임 광고 버튼을 누를 수 있는가 (오늘 남은 횟수). 비어 있으면 항상 누를 수 있다.</summary>
        public Func<bool> CooldownAdAvailable { get; set; }

        private void Awake()
        {
            _view = GetComponent<BoardView>();
        }

        private void OnEnable()
        {
            _view.ModelBound += OnModelBound;
            _view.PieceTapped += OnPieceTapped;
            if (_view.Model != null && Service == null) OnModelBound(null, _view.Model);
        }

        private void OnDisable()
        {
            _view.ModelBound -= OnModelBound;
            _view.PieceTapped -= OnPieceTapped;
        }

        private void OnDestroy()
        {
            DisposeService();
        }

        private void Update()
        {
            if (_toast != null && _toast.gameObject.activeSelf && Time.unscaledTime >= _toastHideAt)
                _toast.gameObject.SetActive(false);
        }

        private void OnModelBound(BoardModel previous, BoardModel model)
        {
            var view = _view;
            DisposeService();
            if (view.Model == null || view.Database == null) return;
            if (Energy == null && view.Database.Config == null)
            {
                Debug.LogError("[CatMergeTown] GameConfig 가 없어 에너지 서비스를 만들 수 없다");
                return;
            }
            if (Energy == null) Energy = EnergyService.CreateDefault(view.Database.Config);

            Service = new GeneratorService(view.Database, view.Model, Energy, () => GameTime.Now,
                view.VillageId, StateStore ?? new PlayerPrefsGeneratorStateStore(), _modifiers);
            Service.BoardFull += OnBoardFull;
            Service.CooldownTapped += OnCooldownTapped;
            Service.EnergyShortage += OnEnergyShortage;
        }

        /// <summary>마을 데이터 삭제 후 생산기 서비스를 버린다 (T-018: 지운 저장본이 다시 쓰이지 않게). 다음 마을 연결 때 새로 만든다.</summary>
        public void ReleaseService() => DisposeService();

        private void DisposeService()
        {
            if (Service == null) return;
            Service.BoardFull -= OnBoardFull;
            Service.CooldownTapped -= OnCooldownTapped;
            Service.EnergyShortage -= OnEnergyShortage;
            Service.Dispose();
            Service = null;
        }

        private void OnPieceTapped(BoardPiece piece)
        {
            if (Service == null || piece == null || !piece.IsGenerator) return;
            var result = Service.Tap(piece);
            if (result == ProduceResult.Locked) Debug.Log($"[CatMergeTown] 잠긴 생산기 탭: {piece.GenId}");
        }

        private void OnBoardFull(string message) => ShowToast(message, null);

        // 에너지 0 팝업(기다리기·광고)은 AdPopupController 가 이 이벤트를 받아 띄운다 (T-017).
        private void OnEnergyShortage(string genId)
        {
            if (EnergyShortageTapped != null) EnergyShortageTapped.Invoke(genId);
            else Debug.Log($"[CatMergeTown] 에너지 부족으로 생산 안 됨: {genId}");
        }

        private void OnCooldownTapped(GeneratorCooldownInfo info)
        {
            ShowToast("충전 중 " + FormatTime(info.RemainingSec), info.ShowAdButton ? info.GenId : null);
            if (info.ShowAdButton) AdButtonShown?.Invoke(info);
        }

        /// <summary>남은 시간 표기 m:ss (게임 초, 올림).</summary>
        public static string FormatTime(double seconds)
        {
            int total = (int)Math.Ceiling(Math.Max(0d, seconds));
            return $"{total / 60}:{total % 60:00}";
        }

        // ───────── 임시 토스트 ─────────

        private void ShowToast(string message, string adGenId)
        {
            EnsureToast();
            _toastText.text = message;
            _adGenId = adGenId;
            _adButton.SetActive(adGenId != null);
            _adButton.GetComponent<Button>().interactable = adGenId != null && (CooldownAdAvailable?.Invoke() ?? true);
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
            _toastHideAt = Time.unscaledTime + toastSeconds * (adGenId != null ? 2f : 1f);
        }

        private void OnAdButton()
        {
            if (_adGenId == null) return;
            if (CooldownAdAvailable != null && !CooldownAdAvailable()) return;
            var id = _adGenId;
            _toast.gameObject.SetActive(false);
            if (AdRequested != null) AdRequested.Invoke(id);
            else Debug.Log($"[CatMergeTown] 광고(쿨타임 초기화) 요청: {id} — 광고 작업(M8) 연결 전");
        }

        private void EnsureToast()
        {
            if (_toast != null) return;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject(ToastObjectName, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            _toast = go.GetComponent<RectTransform>();
            _toast.SetParent(transform, false);
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 0.5f);
            _toast.sizeDelta = new Vector2(560f, 180f);
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.layer = go.layer;
            var trt = textGo.GetComponent<RectTransform>();
            trt.SetParent(_toast, false);
            trt.anchorMin = new Vector2(0f, 0.45f);
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            _toastText = textGo.GetComponent<Text>();
            _toastText.font = font;
            _toastText.fontSize = 44;
            _toastText.alignment = TextAnchor.MiddleCenter;
            _toastText.color = Color.white;
            _toastText.raycastTarget = false;

            _adButton = new GameObject("AdButton", typeof(RectTransform), typeof(Image), typeof(Button));
            _adButton.layer = go.layer;
            var brt = _adButton.GetComponent<RectTransform>();
            brt.SetParent(_toast, false);
            brt.anchorMin = new Vector2(0.2f, 0.08f);
            brt.anchorMax = new Vector2(0.8f, 0.42f);
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            _adButton.GetComponent<Image>().color = new Color(1f, 0.8f, 0.3f);
            _adButton.GetComponent<Button>().onClick.AddListener(OnAdButton);

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.layer = go.layer;
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.SetParent(brt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var label = labelGo.GetComponent<Text>();
            label.font = font;
            label.fontSize = 36;
            label.text = "광고 보고 바로 충전";
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.black;
            label.raycastTarget = false;

            go.SetActive(false);
        }
    }
}
