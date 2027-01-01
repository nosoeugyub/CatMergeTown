using System;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.Timing;
using CatMergeTown.UI;
using TMPro;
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
        [Tooltip("안내의 [광고 보고 바로 충전] 버튼 틀 (ui_btn_primary, 9-slice). 씬 조립이 넣는다 (T-073)")]
        [SerializeField] private Sprite adButtonSprite;

        public Sprite AdButtonSprite
        {
            get => adButtonSprite;
            set => adButtonSprite = value;
        }

        private BoardView _view;
        private RectTransform _toast;
        private TMP_Text _toastText;
        private GameObject _adButton;
        private float _toastHideAt;
        private string _adGenId;
        private BoardPiece _lastTapped;

        public GeneratorService Service { get; private set; }

        /// <summary>에너지 서비스 (HUD 등과 같은 인스턴스를 쓰려면 마을 시작 전에 넣는다).</summary>
        public EnergyService Energy { get; set; }

        /// <summary>생산기 상태 저장소 (T-019 기기 저장 파일). null 이면 PlayerPrefs. 다음 마을 연결부터 적용.</summary>
        public IGeneratorStateStore StateStore { get; set; }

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
            _view.PieceClicked += OnPieceSelected;
            _view.PieceDragStarted += OnPieceSelected;
            _view.ZoneCellTapped += OnZoneCellTapped;
            if (_view.Model != null && Service == null) OnModelBound(null, _view.Model);
        }

        private void OnDisable()
        {
            _view.ModelBound -= OnModelBound;
            _view.PieceTapped -= OnPieceTapped;
            _view.PieceClicked -= OnPieceSelected;
            _view.PieceDragStarted -= OnPieceSelected;
            _view.ZoneCellTapped -= OnZoneCellTapped;
        }

        /// <summary>12-10: 구역 잠금 칸 탭 → "부두를 고치면 열려요". 12-29: 둘째 줄에 지금 할 일("먼저 섬 홈에서 목공소부터!").</summary>
        private void OnZoneCellTapped(string zoneId, Vector2Int cell) =>
            ShowToast(CatMergeTown.Board.BoardZones.GuideText(_view != null ? _view.Database : null, zoneId,
                _view != null ? _view.VillageId : null, HomeProgress.DoneForBoard), null);

        /// <summary>
        /// 12-06: 다른 조각을 누르거나(선택) 아무 조각이나 끌기 시작하면 떠 있던 안내(충전 중 등)를 닫는다.
        /// 같은 생산기를 다시 누르면 뒤이은 탭 처리가 새 안내를 띄운다.
        /// </summary>
        private void OnPieceSelected(BoardPiece piece) => HideToast();

        /// <summary>안내 말풍선(충전 중·보드 꽉 참·잠김)이 보이는 중이다.</summary>
        public bool IsToastVisible => _toast != null && _toast.gameObject.activeSelf;

        public void HideToast()
        {
            if (_toast != null) _toast.gameObject.SetActive(false);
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
                view.VillageId, StateStore ?? new PlayerPrefsGeneratorStateStore());
            Service.BoardFull += OnBoardFull;
            Service.LockedTapped += OnLockedTapped;
            Service.CooldownTapped += OnCooldownTapped;
            Service.EnergyShortage += OnEnergyShortage;
        }

        /// <summary>마을 데이터 삭제 후 생산기 서비스를 버린다 (T-018: 지운 저장본이 다시 쓰이지 않게). 다음 마을 연결 때 새로 만든다.</summary>
        public void ReleaseService() => DisposeService();

        private void DisposeService()
        {
            if (Service == null) return;
            Service.BoardFull -= OnBoardFull;
            Service.LockedTapped -= OnLockedTapped;
            Service.CooldownTapped -= OnCooldownTapped;
            Service.EnergyShortage -= OnEnergyShortage;
            Service.Dispose();
            Service = null;
        }

        private void OnPieceTapped(BoardPiece piece)
        {
            if (Service == null || piece == null || !piece.IsGenerator) return;
            _lastTapped = piece;
            if (!piece.IsFragment && !piece.IsTempGenerator && Service.IsUnlocked(piece.GenId) && TryClaimFirstVillageRescue()) return;
            var result = Service.Tap(piece);
        }

        private void OnBoardFull(string message) => ShowToast(message, null);

        /// <summary>12-05: 잠긴 생산기 → "목공소를 복구하세요".</summary>
        public string LockedMessage(string genId)
        {
            var db = _view != null ? _view.Database : null;
            return db != null && db.Homes != null ? db.Homes.LockedGeneratorMessage(_view.VillageId, genId) : "섬 홈에서 건물을 복구하세요";
        }

        private void OnLockedTapped(string genId) => ShowToast(LockedMessage(genId), null);

        // 에너지 0 팝업(기다리기·광고)은 AdPopupController 가 이 이벤트를 받아 띄운다 (T-017).
        private void OnEnergyShortage(string genId)
        {
            if (TryClaimFirstVillageRescue()) return;
            if (EnergyShortageTapped != null) EnergyShortageTapped.Invoke(genId);
            else Debug.Log($"[CatMergeTown] 에너지 부족으로 생산 안 됨: {genId}");
        }

        /// <summary>Optional starter aid, usable even when the tapped producer is cooling down.</summary>
        public bool TryClaimFirstVillageRescue()
        {
            if (Energy == null || !Energy.TryGrantFirstVillageRescue(_view != null ? _view.VillageId : null)) return false;
            ShowToast($"첫 마을 선물! 에너지 +{Energy.FirstVillageRescueEnergy}", null);
            Haptics.Light();
            return true;
        }

        public void ShowEnergyAlternatives()
        {
            if (_view?.Model == null) return; // Not on a board screen.
            var screen = GetComponentInParent<CatMergeTown.Hud.BoardScreenController>();
            if (screen == null) screen = FindObjectOfType<CatMergeTown.Hud.BoardScreenController>(true);
            if (screen != null && screen.Board == _view && screen.Orders != null)
                foreach (var order in screen.Orders.OpenOrders)
                    if (screen.Orders.CanDeliver(order.OrderNo))
                    {
                        ShowNotice("완성한 주문은 에너지 없이 납품할 수 있어요.");
                        return;
                    }
            foreach (var pair in _view.Model.Pieces())
                if (!_view.Model.IsLocked(pair.Key) && BoardRewards.IsReward(pair.Value))
                {
                    ShowNotice("보드의 보상 조각은 에너지 없이 받을 수 있어요.");
                    return;
                }
            var homes = _view.Database?.Homes;
            if (homes != null && screen != null && screen.Board == _view && screen.Gold != null)
            {
                var village = _view.VillageId;
                var done = HomeProgress.DoneForBoard(village);
                foreach (var row in homes.GetVillage(village))
                {
                    int step = HomeProgress.StepsDone(village, row.TaskId);
                    if (step < RepairSteps.Count && !done.Contains(row.TaskId) && homes.IsAvailable(row, done) &&
                        screen.Gold.Amount >= RepairSteps.Cost(row.Cost, step))
                    {
                        ShowNotice(CatMergeTown.Lobby.FirstRepairGuide.HomeText);
                        return;
                    }
                }
            }
            if (_view.Model.TryFindMergePair(out _,out _, includeCross: false))
                ShowNotice("에너지 없이도 같은 아이템을 합칠 수 있어요.");
            else
                ShowNotice("에너지는 시간이 지나면 회복돼요.");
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

        /// <summary>안내 문구만 잠깐 띄운다 (새 기능 안내 등).</summary>
        public void ShowNotice(string message)
        {
            if (!string.IsNullOrEmpty(message)) ShowToast(message, null);
        }

        private void ShowToast(string message, string adGenId)
        {
            EnsureToast();
            _toastText.text = message;
            _adGenId = adGenId;
            _adButton.SetActive(adGenId != null);
            _adButton.GetComponent<Button>().interactable = adGenId != null && (CooldownAdAvailable?.Invoke() ?? true);
            string shown = Loc.Translate(message) ?? "";
            bool twoLines = shown.IndexOf('\n') >= 0 || (adGenId == null && shown.Length > 30); // 새 기능 안내 한 줄도 길면 넓게
            _toast.sizeDelta = new Vector2(twoLines ? WideToastWidth : ToastWidth,
                twoLines && shown.Length > LongToastChars ? LongToastHeight : ToastHeight);
            // 두 줄 안내는 말풍선 전체를 쓴다 (아래쪽은 광고 버튼 자리라 버튼이 없을 때만)
            ((RectTransform)_toastText.transform).anchorMin = new Vector2(0f, adGenId == null ? 0f : 0.45f);
            _toast.gameObject.SetActive(true);
            _toast.SetAsLastSibling();
            _toastText.ForceMeshUpdate(true, true);
            if (adGenId == null && _toastText.isTextOverflowing)
                _toast.sizeDelta = new Vector2(WideToastWidth, LongToastHeight);
            PlaceToast(adGenId != null);
            _toastHideAt = Time.unscaledTime + toastSeconds * (adGenId != null || twoLines ? 2f : 1f);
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

        public const float ToastWidth = 340f;
        public const float ToastHeight = 132f;

        /// <summary>두 줄 안내 말풍선 폭 (12-29 구역 잠금 안내).</summary>
        public const float WideToastWidth = 560f;

        /// <summary>새 기능 안내 두 개처럼 긴 알림은 상자를 높인다 (12-29: 글자가 상자 밖으로 넘쳤다).</summary>
        public const int LongToastChars = 45;
        public const float LongToastHeight = 220f;

        /// <summary>
        /// 쿨타임 안내는 누른 생산기 바로 위에 작은 말풍선으로 (플레이테스트: 보드 가운데 큰 회색 상자가 3칸을 가림).
        /// 생산기를 못 찾거나 일반 안내(보드 꽉 참)면 보드 위쪽 가운데.
        /// </summary>
        private void PlaceToast(bool nearGenerator)
        {
            var parent = (RectTransform)transform;
            var size = parent.rect.size;
            Vector2 pos = new Vector2(0f, size.y * 0.5f - _toast.sizeDelta.y * 0.5f - 8f);
            if (nearGenerator && _lastTapped != null && _view != null &&
                _view.PieceViews.TryGetValue(_lastTapped.Id, out var pv) && pv != null)
            {
                var prt = (RectTransform)pv.transform;
                Vector2 local = (Vector2)parent.InverseTransformPoint(prt.TransformPoint(prt.rect.center)) - parent.rect.center; // 가운데 기준 좌표
                float cell = prt.rect.height;
                pos = new Vector2(local.x, local.y + cell * 0.5f + _toast.sizeDelta.y * 0.5f + 6f);
                // 보드 밖으로 나가지 않게 (위가 모자라면 생산기 아래로)
                float halfW = Mathf.Max(0f, size.x * 0.5f - _toast.sizeDelta.x * 0.5f);
                pos.x = Mathf.Clamp(pos.x, -halfW, halfW);
                if (pos.y + _toast.sizeDelta.y * 0.5f > size.y * 0.5f) pos.y = local.y - cell * 0.5f - _toast.sizeDelta.y * 0.5f - 6f;
            }
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 0.5f);
            _toast.anchoredPosition = pos;
        }

        private void EnsureToast()
        {
            if (_toast != null) return;

            var go = new GameObject(ToastObjectName, typeof(RectTransform));
            go.layer = gameObject.layer;
            _toast = go.GetComponent<RectTransform>();
            _toast.SetParent(transform, false);
            _toast.anchorMin = _toast.anchorMax = new Vector2(0.5f, 0.5f);
            _toast.sizeDelta = new Vector2(ToastWidth, ToastHeight);
            CmtImage.CreateSolidImage(go, new Color(0.18f, 0.12f, 0.08f, 0.86f)).raycastTarget = false; // 안내 말풍선 바탕 (진한 갈색 단색, 칸 탭을 막지 않음)

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.layer = go.layer;
            var trt = textGo.GetComponent<RectTransform>();
            trt.SetParent(_toast, false);
            trt.anchorMin = new Vector2(0f, 0.45f);
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            _toastText = CmtText.Add(textGo, "", 34, Color.white);

            _adButton = new GameObject("AdButton", typeof(RectTransform));
            _adButton.layer = go.layer;
            var brt = _adButton.GetComponent<RectTransform>();
            brt.SetParent(_toast, false);
            brt.anchorMin = new Vector2(0.07f, 0.08f);
            brt.anchorMax = new Vector2(0.93f, 0.42f);
            brt.offsetMin = brt.offsetMax = Vector2.zero;
            var adImg = CmtImage.CreateSlicedImage(_adButton, adButtonSprite, new Color(1f, 0.8f, 0.3f));
            var adBtn = _adButton.AddComponent<Button>();
            adBtn.targetGraphic = adImg;
            adBtn.onClick.AddListener(OnAdButton);

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.layer = go.layer;
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.SetParent(brt, false);
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var adLabel = CmtText.Add(labelGo, "광고 보고 바로 충전", 26, Color.black);
            CmtText.Fit(adLabel, TextSlots.GeneratorBadge); // 말풍선이 작아져서 글자가 버튼을 넘지 않게 (생산기 글자 규격)

            go.SetActive(false);
        }
    }
}
