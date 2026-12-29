using System;
using System.Collections.Generic;
using CatMergeTown.Ads;
using CatMergeTown.UI;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using CatMergeTown.Save;
using CatMergeTown.Villages;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatMergeTown.Lobby
{
    /// <summary>
    /// 로비 지도 화면 (T-021, 컨셉 §4 마을 완료 루프·콘텐츠 §2-3 로비·§2-5 로비 카메라 이동).
    /// - 마을 완료 → 마을 데이터 삭제(BoardScreenController.VillageLeft) → 곧바로 로비를 열고,
    ///   카메라가 완료한 마을 핀에서 다음에 해금된 마을 핀으로 GameConfig.lobbyCameraSec(1초) 동안 빠르게 출발해 천천히 멈춘다. 이동 중 탭은 막는다.
    /// - 앱을 로비 상태로 켰을 때(GameSaveBootstrap.LobbyRequested) 는 카메라 이동 없이 다음 마을을 비춘다.
    /// - 핀: 해금·미완료 = 누르면 입장(GameSaveBootstrap.EnterVillage), 완료·미해금 = 누를 수 없다.
    /// - 들어갈 마을이 없으면(마을 2 완료) "다음 마을 준비 중" 문구 (볼륨 §3).
    /// 화면은 플레이 시 코드가 만든다 (씬에는 빈 오브젝트와 참조만). 별도 Canvas(sortingOrder)로 보드 화면 위에 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public partial class LobbyScreenView : MonoBehaviour
    {
        public const string RootName = "LobbyRoot";
        public const string BackdropName = "Backdrop";

        [SerializeField] private GameSaveBootstrap boot;
        [SerializeField] private BoardScreenController screen;
        [SerializeField] private LobbyLayout layout;

        [Tooltip("선택: GameSaveBootstrap 에 데이터가 없을 때 쓰는 설정 (로비 카메라 시간·스킵)")]
        [SerializeField] private GameConfig config;

        [Tooltip("보드 화면 위에 그리는 순서 (타이틀보다 낮게)")]
        [SerializeField] private int sortingOrder = 50;

        [Tooltip("선택: 마을 완료 화면 (T-022). 있으면 그 화면을 닫은 뒤에 로비를 연다")]
        [SerializeField] private VillageCompleteScreenView completeScreen;

        private bool _subscribed;

        [Header("T-089 로비 진입 경로")]
        [Tooltip("하단 [홈] 버튼(VillageInventoryPanel.HomeClicked)으로 로비를 연다")]
        [SerializeField] private bool openFromHomeButton = true;

        [Tooltip("오프닝이 끝나면(스킵 포함) 로비를 연다 → 첫 마을 핀을 눌러 입장 (인트로 → 메인 로비 → 마을 1)")]
        [SerializeField] private bool openAfterOpening = true;

        private CatMergeTown.Inventory.VillageInventoryPanel _homeSource;
        private CatMergeTown.Opening.OpeningView _opening;
        private string _waitingVillageId;
        private RectTransform _root, _viewport, _mapContent, _comingSoon, _bubble;

        /// <summary>섬 위에 서 있는 캐릭터 (나비·주민). 지도 크기에 맞춰 키를 맞추고, 숨쉬기·좌우 거닐기를 한다.</summary>
        private sealed class Standee
        {
            public RectTransform Rt;
            public string VillageId;   // null = 항상 보임 (나비)
            public string NpcId;       // 주민 번호 (걷기 그림·산책길 찾기)
            public float Phase;
            public float HeightScale = 1f;
            public Image Img;
            public List<Sprite> Frames; // 동작 프레임 (없으면 한 장 + 숨쉬기)
            public List<Sprite> WalkFrames; // 12-11 활기: 걷는 동안 쓰는 걷기 8장 (Art/Characters/Anim/Nxx/walk_Nxx_*). 없으면 Frames + 깡충
            public float Depth = 1f;    // 12-11 원근 배율 (마을 그림 아래쪽일수록 크다)
            public RectTransform Shadow; // 12-11 발밑 그림자 (주민 바로 뒤 형제)
            public bool LifeDriven;      // 12-11 활기: 방문객·산책하는 주민처럼 길을 따라 걷는다 (위치는 LobbyScreenView.Life 가 정한다)
            public bool Moving;
            public float Face = -1f;     // 보는 쪽 (+1 오른쪽). 주민 원화·걷기 그림은 모두 왼쪽을 본다
            public float Turn = -1f;     // 지금 그림이 돌아 있는 정도 (Face 로 부드럽게 간다)
            public float WalkCycle;      // 걸은 거리 ÷ 걷기 한 바퀴 거리 (걷기 그림 번호)
            public float DustTimer;
            public float JumpStart = -100f; // 12-11 터치: 폴짝 시작 시각 (_lifeTime)
        }
        private readonly List<Standee> _standees = new List<Standee>();
        private RectTransform _standeeLayer;
        private readonly List<(LobbyLayout.VillageArt art, Image image)> _villageArts = new List<(LobbyLayout.VillageArt, Image)>();
        private readonly List<(string villageId, LobbyLayout.VillageObjectArt obj, Image image)> _villageObjects = new List<(string, LobbyLayout.VillageObjectArt, Image)>();

        // 로비를 만드는 시점에는 Addressables 미리 불러오기가 끝나지 않았을 수 있다 → 그림을 찾을 때까지 매 프레임 다시 찾는다
        private readonly List<(Image img, string key, bool sliced)> _pendingSprites = new List<(Image, string, bool)>();

        private void ResolvePendingSprites()
        {
            for (int i = _pendingSprites.Count - 1; i >= 0; i--)
            {
                var (img, key, sliced) = _pendingSprites[i];
                if (img == null) { _pendingSprites.RemoveAt(i); continue; }
                var sp = CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>(key);
                if (sp == null) continue;
                if (sliced) CmtImage.ApplySliced(img, sp, img.color);
                else CmtImage.ApplyIcon(img, sp);
                _pendingSprites.RemoveAt(i);
            }
        }

        /// <summary>섬 위 주민 수 (보이는 것만).</summary>
        public int VisibleResidentCount
        {
            get { int n = 0; foreach (var st in _standees) if (st.VillageId != null && st.Rt.gameObject.activeSelf) n++; return n; }
        }
        private Button _skipOverlay;
        private TMP_Text _comingSoonText, _bubbleText;
        private Image _mapImage;
        private readonly Dictionary<string, PinView> _pins = new Dictionary<string, PinView>();

        private sealed class PinView
        {
            public RectTransform Rect;
            public Image Image;
            public Button Button;
            public TMP_Text Label;
        }

        public GameSaveBootstrap Boot
        {
            get => boot;
            set => boot = value;
        }

        public BoardScreenController Screen
        {
            get => screen;
            set => screen = value;
        }

        public LobbyLayout Layout
        {
            get => layout;
            set => layout = value;
        }

        public GameConfig Config
        {
            get => config;
            set => config = value;
        }

        /// <summary>마을 완료 화면 (T-022). 연결은 Attach 전에 한다 (Attach 이후에 바꾸면 Detach→Attach).</summary>
        public VillageCompleteScreenView CompleteScreen
        {
            get => completeScreen;
            set
            {
                if (completeScreen == value) return;
                bool was = _subscribed;
                if (was) Detach();
                completeScreen = value;
                if (was) Attach();
            }
        }

        /// <summary>마을 완료 화면이 닫히기를 기다리며 로비 열기를 미루고 있다.</summary>
        public bool IsWaitingForCompleteScreen => _waitingVillageId != null;

        public bool IsShown => _root != null && _root.gameObject.activeSelf;

        /// <summary>지금 재생 중이거나 마지막으로 재생한 카메라 이동 (로비를 열 때 카메라 이동이 없으면 null).</summary>
        public LobbyCameraMove CameraMove { get; private set; }

        public bool IsCameraMoving => IsShown && CameraMove != null && CameraMove.IsPlaying;

        /// <summary>카메라가 비추는 지도 위치 (정규화).</summary>
        public Vector2 CameraPosition { get; private set; } = new Vector2(0.5f, 0.5f);

        /// <summary>카메라가 향하는(입장할 수 있는) 다음 마을. 없으면 null = "다음 마을 준비 중".</summary>
        public string TargetVillageId { get; private set; }

        public bool IsComingSoonShown => IsShown && _comingSoon != null && _comingSoon.gameObject.activeSelf;
        public string ComingSoonMessage => _comingSoonText != null ? _comingSoonText.text : null;

        /// <summary>핀을 눌러 마을에 들어갔다 (인자 = 마을 ID).</summary>
        public event Action<string> VillageEntered;

        /// <summary>로비가 열렸다 (카메라 이동 여부와 무관).</summary>
        public event Action Shown;

        private GameDatabase Database => boot != null ? boot.Database : (screen != null && screen.Board != null ? screen.Board.Database : null);
        private VillageProgressService Progress => boot != null && boot.Progress != null ? boot.Progress : (screen != null ? screen.VillageProgress : null);

        private GameConfig ActiveConfig
        {
            get
            {
                var db = Database;
                return db != null && db.Config != null ? db.Config : config;
            }
        }

        // GameSaveBootstrap(DefaultExecutionOrder -500) 의 Start 에서 LobbyRequested 가 나가므로 그 전에 구독한다.
        private void Awake() => Attach();

        private void OnEnable() => Attach();

        private void OnDisable() => Detach();

        private void OnDestroy() => Detach();

        /// <summary>저장 부트스트랩(LobbyRequested)과 보드 화면(VillageLeft)에 연결한다. EditMode 테스트는 직접 부른다.</summary>
        public void Attach()
        {
            if (_subscribed) return;
            if (boot == null) boot = FindObjectOfType<GameSaveBootstrap>();
            if (screen == null) screen = boot != null && boot.Screen != null ? boot.Screen : FindObjectOfType<BoardScreenController>();
            if (boot != null) boot.LobbyRequested += OnLobbyRequested;
            if (screen != null) screen.VillageLeft += OnVillageLeft;
            if (completeScreen != null) completeScreen.Closed += OnCompleteScreenClosed;
            if (Application.isPlaying)
            {
                if (openFromHomeButton)
                {
                    _homeSource = boot != null && boot.InventoryPanel != null
                        ? boot.InventoryPanel
                        : FindObjectOfType<CatMergeTown.Inventory.VillageInventoryPanel>(true);
                    if (_homeSource != null) _homeSource.HomeClicked += OnHomeClicked;
                }
                // 로비 = 섬 지도 하나가 곧 홈 (가십하버처럼): 지도 위 복구 퀘스트 + [머지] 버튼. 마을 장면으로 넘어가지 않는다.
                if (layout != null && layout.homes != null && layout.homes.Count > 0 && GetComponent<LobbyQuestLayer>() == null)
                {
                    gameObject.AddComponent<LobbyQuestLayer>().Init(this);
                    gameObject.AddComponent<HomeRestoreHint>().Init(this, _homeSource); // 골드가 모이면 보드 [홈] 에 알림
                    gameObject.AddComponent<FirstRepairGuide>().Init(this, _homeSource); // 12-06 튜토리얼 연장: 첫 건물 복구까지 손가락 안내
                }
                // T-097 섬 홈 튜토리얼: 첫 마을 집터 → 대사 → [머지] 안내 (퀘스트 층 뒤에 붙여 그 위에 그린다)
                if (layout != null && !layout.pinsEnterVillage && GetComponent<IslandHomeTutorialView>() == null)
                    gameObject.AddComponent<IslandHomeTutorialView>().Init(this);
                if (openAfterOpening)
                {
                    _opening = FindObjectOfType<CatMergeTown.Opening.OpeningView>(true);
                    if (_opening != null) _opening.Finished += OnOpeningFinished;
                }
            }
            _subscribed = boot != null || screen != null;
        }

        public void Detach()
        {
            if (!_subscribed) return;
            if (boot != null) boot.LobbyRequested -= OnLobbyRequested;
            if (screen != null) screen.VillageLeft -= OnVillageLeft;
            if (completeScreen != null) completeScreen.Closed -= OnCompleteScreenClosed;
            if (_homeSource != null) _homeSource.HomeClicked -= OnHomeClicked;
            if (_opening != null) _opening.Finished -= OnOpeningFinished;
            _homeSource = null;
            _opening = null;
            _subscribed = false;
        }

        /// <summary>[홈]: 카메라 이동 없이 로비를 연다. 지금 마을 핀을 누르면 보드가 그대로 이어진다.</summary>
        /// <summary>보드의 [홈] 이 로비를 연다 (마을 홈이 있으면 마을 홈이 받는다 → false).</summary>
        public bool HomeButtonOpensLobby { get; set; } = true;

        private void OnHomeClicked()
        {
            if (HomeButtonOpensLobby && !IsShown) ShowOnStart();
        }

        /// <summary>섬 지도(로비)를 바로 연다 (마을 홈의 [섬] 버튼).</summary>
        public void OpenFromVillage()
        {
            if (!IsShown) ShowOnStart();
        }


        /// <summary>오프닝 끝 → 로비 (다음 마을 = 마을 1 핀을 비춘다). 보드는 뒤에 이미 열려 있다.</summary>
        private void OnOpeningFinished(bool skipped)
        {
            if (!IsShown) ShowOnStart();
        }

        private void OnLobbyRequested(string nextVillageId) => ShowOnStart();

        private void OnVillageLeft(string completedVillageId)
        {
            // 마을 완료 화면(보상·보상 2배 광고)을 먼저 보여 주고, 닫히면 로비를 연다 (T-022).
            if (completeScreen != null && completeScreen.WillShowFor(completedVillageId))
            {
                _waitingVillageId = completedVillageId;
                return;
            }
            ShowAfterCompletion(completedVillageId);
        }

        private void OnCompleteScreenClosed(string completedVillageId)
        {
            if (_waitingVillageId == null) return;
            string id = _waitingVillageId;
            _waitingVillageId = null;
            ShowAfterCompletion(id);
        }

        // ───────── 열기·닫기 ─────────

        /// <summary>
        /// 마을 완료 직후 로비 (M6 처리 순서 3): 완료한 마을 핀 → 다음 마을 핀으로 카메라 이동.
        /// 다음 마을이 없으면 카메라는 완료한 마을에 머물고 "다음 마을 준비 중" 을 보여 준다.
        /// </summary>
        public void ShowAfterCompletion(string completedVillageId)
        {
            Prepare();
            var from = PinPosition(completedVillageId);
            if (TargetVillageId != null)
            {
                var cfg = ActiveConfig;
                float sec = cfg != null ? cfg.lobbyCameraSec : 0f;
                bool skippable = cfg == null || cfg.lobbyCameraSkippable;
                IsGlidingByUser = false;
                CameraMove = new LobbyCameraMove(from, PinPosition(TargetVillageId), sec, skippable);
                CameraMove.Finished += OnCameraFinished;
                CameraPosition = CameraMove.Position;
                if (CameraMove.Duration <= 0f) CameraMove.Tick(0f);
            }
            else
            {
                CameraMove = null;
                CameraPosition = from;
            }
            Present();
        }

        /// <summary>앱을 켰을 때 로비 (카메라 이동 없이 다음 마을, 없으면 마지막 완료 마을을 비춘다).</summary>
        public void ShowOnStart()
        {
            Prepare();
            CameraMove = null;
            CameraPosition = PinPosition(TargetVillageId ?? LastCompletedVillageId());
            Present();
        }

        /// <summary>
        /// 레이아웃 테스트용 (T-049): 저장·카메라 연출 없이 로비를 연다. targetVillageId 가 null 이면 "다음 마을 준비 중".
        /// 데이터베이스가 연결돼 있으면 핀도 그린다.
        /// </summary>
        public void ShowLayoutPreview(string targetVillageId)
        {
            BuildUi();
            TargetVillageId = targetVillageId;
            RebuildPins();
            CameraMove = null;
            CameraPosition = PinPosition(targetVillageId);
            _root.gameObject.SetActive(true);
            RefreshUi();
            ApplyCamera();
        }

        /// <summary>지도 그림 RectTransform (T-049 레이아웃 확인용, BuildUi 전에는 null).</summary>
        public RectTransform MapRect => _mapContent;
        /// <summary>섬 위 주민·나비가 사는 중첩 캔버스 (동작 프레임을 바꿔도 큰 지도 캔버스를 다시 그리지 않게).</summary>
        public RectTransform StandeeLayer => _standeeLayer;

        /// <summary>로비 화면 루트 (퀘스트 층이 버튼·골드를 붙인다).</summary>
        public RectTransform RootRect => _root;

        /// <summary>지금 진행할 마을 (다음 마을, 없으면 마지막으로 연 마을).</summary>
        public string CurrentVillageId => TargetVillageId ?? LastCompletedVillageId();

        /// <summary>[머지] 가 지금 마을 보드 진입을 요청했다 (인자 = 마을 ID). 누를 때마다 한 번.</summary>
        public event Action<string> MergeRequested;

        /// <summary>섬 홈 [머지] 버튼 (LobbyQuestLayer 가 있고 로비를 연 뒤에만, 아니면 null).</summary>
        public Button MergeButton
        {
            get { var q = GetComponent<LobbyQuestLayer>(); return q != null ? q.MergeButton : null; }
        }

        /// <summary>T-097: true 인 동안 지도 끌기·핀·퀘스트 입력을 막는다 (섬 홈 튜토리얼 안내 중). [머지] 는 MergeLock.</summary>
        public Func<bool> InputLock { get; set; }

        /// <summary>T-097: true 인 동안 [머지] 를 막는다 (섬 홈 튜토리얼 대사 중).</summary>
        public Func<bool> MergeLock { get; set; }

        /// <summary>복구 연출 중 지도·말풍선·[머지] 를 막는다 (LobbyQuestLayer 가 넣는다).</summary>
        public Func<bool> QuestLock { get; set; }

        private bool IsQuestLocked => QuestLock != null && QuestLock();

        public bool IsInputLocked => IsQuestLocked || (InputLock != null && InputLock());
        public bool IsMergeLocked => IsQuestLocked || (MergeLock != null && MergeLock());

        /// <summary>마을 핀 끝 위치 (지도 정규화 좌표). 배치가 없으면 지도 가운데.</summary>
        public Vector2 GetPinPosition(string villageId) => PinPosition(villageId);

        /// <summary>카메라를 지도 위치로 바로 옮긴다 (카메라 연출 중이면 그 연출을 끝낸다).</summary>
        public void FocusCamera(Vector2 mapPosition)
        {
            if (CameraMove != null && CameraMove.IsPlaying) CameraMove.Skip();
            CameraPosition = mapPosition;
            RefreshUi();
            ApplyCamera();
        }

        /// <summary>카메라만 옮긴다 (화면 다시 그리기 없이 — 복구 연출이 매 프레임 부른다).</summary>
        public void MoveCamera(Vector2 mapPosition)
        {
            CameraPosition = mapPosition;
            ApplyCamera();
        }

        /// <summary>복구 오브젝트 그림 (없으면 null).</summary>
        public RectTransform GetVillageObject(string villageId, string taskId)
        {
            foreach (var (vid, o, img) in _villageObjects)
                if (vid == villageId && o.taskId == taskId && img != null) return img.rectTransform;
            return null;
        }

        /// <summary>지도 위 그림의 가운데 → 지도 정규화 좌표.</summary>
        public Vector2 MapPositionOf(RectTransform rt)
        {
            Vector2 local = _mapContent.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            var r = _mapContent.rect;
            return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        }

        /// <summary>[머지]: 지금 마을의 머지 보드로 (로비를 닫는다).</summary>
        public bool OpenMerge()
        {
            if (IsMergeLocked) return false;
            string id = CurrentVillageId;
            if (id == null) return false;
            MergeRequested?.Invoke(id);
            if (boot == null || !boot.EnterVillage(id)) return false;
            Hide();
            VillageEntered?.Invoke(id);
            return true;
        }

        public void Hide()
        {
            if (_root != null) _root.gameObject.SetActive(false);
            // 12-10: 섬 홈에서 고친 건물이 연 보드 구역을, 보드가 보이는 지금 걷어 낸다
            if (screen != null && screen.Board != null) screen.Board.PlayPendingZoneReveal();
        }

        private void Prepare()
        {
            BuildUi();
            TargetVillageId = LobbyRules.FindEnterableVillage(Database, Progress);
            RebuildPins();
        }

        private void Present()
        {
            _root.gameObject.SetActive(true);
            RefreshUi();
            ApplyCamera();
            Shown?.Invoke();
        }

        private string LastCompletedVillageId()
        {
            var p = Progress;
            if (p == null || p.CompletedVillageIds.Count == 0) return null;
            return p.CompletedVillageIds[p.CompletedVillageIds.Count - 1];
        }

        private Vector2 PinPosition(string villageId)
        {
            if (layout != null && layout.TryGetPosition(villageId, out var pos)) return pos;
            return new Vector2(0.5f, 0.5f);
        }

        // ───────── 입력 ─────────

        /// <summary>카메라 이동 중 탭 → 즉시 이동이 끝난 상태. 스킵하지 않았으면 false.</summary>
        public bool TapSkip()
        {
            if (!IsCameraMoving || IsInputLocked) return false;
            if (!CameraMove.Skip()) return false;
            CameraPosition = CameraMove.Position;
            RefreshUi();
            ApplyCamera();
            return true;
        }

        /// <summary>핀 누르기. 해금·미완료 마을이면 입장하고 로비를 닫는다. 카메라 이동 중·완료·미해금이면 false.</summary>
        public bool TapPin(string villageId)
        {
            if (!IsShown || IsCameraMoving || IsInputLocked) return false;
            if (layout != null && !layout.pinsEnterVillage) return false; // T-096 섬 홈: 핀으로 들어가지 않는다 ([머지] 버튼만)
            if (LobbyRules.GetPinState(Progress, villageId) != LobbyPinState.Open) return false;
            if (boot == null || !boot.EnterVillage(villageId)) return false;
            Hide();
            VillageEntered?.Invoke(villageId);
            return true;
        }

        public LobbyPinState GetPinState(string villageId) => LobbyRules.GetPinState(Progress, villageId);

        /// <summary>핀 버튼이 지금 눌리는가 (화면 표시 기준).</summary>
        public bool IsPinInteractable(string villageId) =>
            _pins.TryGetValue(villageId ?? "", out var pin) && pin.Button != null && pin.Button.interactable;

        /// <summary>카메라 연출 진행 (플레이 중 Update 가 부른다. EditMode 테스트는 직접 부른다).</summary>
        public void Tick(float deltaTime)
        {
            if (!IsCameraMoving) return;
            CameraMove.Tick(deltaTime);
            CameraPosition = CameraMove.Position;
            ApplyCamera();
        }

        // ───────── [목표로] 부드럽게 끌어서 이동 (12-08 피드백) ─────────

        /// <summary>[목표로] 이동 시간 (초). 빠르게 출발해 천천히 멈춘다.</summary>
        public const float GlideSec = 0.6f;

        /// <summary>지금 카메라 이동이 [목표로] 버튼으로 시작한 것이다 (마을 완료 연출이 아니다 → 고정 UI 는 숨기지 않는다).</summary>
        public bool IsGlidingByUser { get; private set; }

        /// <summary>카메라를 지도 위치로 쭉 끌어 옮긴다 (뚝 옮기지 않는다). 연출·입력 잠금 중이면 false.</summary>
        public bool GlideCamera(Vector2 mapPosition, float sec = GlideSec)
        {
            if (!IsShown || IsCameraMoving || IsInputLocked) return false;
            StopInertia();
            var size = _mapContent != null ? _mapContent.sizeDelta : Vector2.zero;
            var to = size.x > 0f && size.y > 0f ? ClampCamera(mapPosition, size) : mapPosition;
            CameraMove = new LobbyCameraMove(CameraPosition, to, sec, true);
            CameraMove.Finished += OnCameraFinished;
            IsGlidingByUser = true;
            if (CameraMove.Duration <= 0f) CameraMove.Tick(0f);
            RefreshUi();
            return true;
        }

        private void OnCameraFinished()
        {
            IsGlidingByUser = false;
            CameraPosition = CameraMove != null ? CameraMove.Position : CameraPosition;
            RefreshUi();
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
            TickInertia(Time.unscaledDeltaTime);
            if (_pendingSprites.Count > 0) ResolvePendingSprites();
            AnimateStandees(Time.unscaledTime);
            TickLife(Time.unscaledDeltaTime); // 12-11 마을 활기
        }

        private const float TurnPerSec = 20f; // 좌우(2)를 도는 데 0.1초
        private float _standeeTime;

        /// <summary>주민 생활 연출: 제자리 숨쉬기(살짝 통통) + 산책길(LobbyScreenView.Life)을 걸을 때는 가는 쪽을 보며 걷기 그림을 넘긴다.</summary>
        public void AnimateStandees(float t)
        {
            if (_mapContent == null || !IsShown) return;
            float mapW = _mapContent.sizeDelta.x;
            float dt = Mathf.Max(0f, t - _standeeTime); // 돌아서는 빠르기도 받은 시간으로 (연속 캡처·테스트에서도 실제와 같게)
            _standeeTime = t;
            foreach (var st in _standees)
            {
                if (!st.Rt.gameObject.activeSelf) continue;
                float h = st.Rt.sizeDelta.y;
                bool walking = st.LifeDriven && st.Moving;
                if (walking && st.WalkFrames == null && st.NpcId != null)
                {
                    var loaded = FxFrames("walk_" + st.NpcId, 8); // 미리 불러오기가 끝난 뒤에 찾는다
                    if (loaded != null) st.WalkFrames = new List<Sprite>(loaded);
                }
                bool walkAnim = walking && st.WalkFrames != null && st.WalkFrames.Count > 1;
                float hop = walking && !walkAnim ? Mathf.Abs(Mathf.Sin(t * 5f + st.Phase)) * h * 0.035f : 0f; // 걸음
                hop += JumpHeight(_lifeTime - st.JumpStart) * h; // 12-11 터치·복구 축하 폴짝
                st.Rt.anchoredPosition = new Vector2(0f, hop);
                var frames = walkAnim ? st.WalkFrames : st.Frames; // 걷기 그림이 몸을 올렸다 내린다
                bool animated = frames != null && frames.Count > 1;
                if (animated && st.Img != null)
                {
                    int fi = walkAnim ? Mathf.FloorToInt(Mathf.Repeat(st.WalkCycle, 1f) * frames.Count) % frames.Count // 걸은 거리만큼 넘긴다
                        : FrameIndex(t, st.Phase, layout != null ? layout.residentFps : 10f, frames.Count);
                    var frame = frames[fi];
                    if (frame != null && st.Img.sprite != frame) st.Img.sprite = frame;
                }
                float breathe = animated ? 1f : 1f + Mathf.Sin(t * 2.2f + st.Phase) * 0.02f; // 동작 프레임이 있으면 그림이 움직인다
                st.Turn = Mathf.MoveTowards(st.Turn, st.Face, dt * TurnPerSec); // 종이 인형처럼 휙 돌아선다
                float flip = Mathf.Abs(st.Turn) < 0.15f ? 0.15f * Mathf.Sign(st.Face) : st.Turn;
                st.Rt.localScale = new Vector3(-flip * (2f - breathe), breathe, 1f); // 그림이 왼쪽을 보므로 오른쪽으로 갈 때 뒤집는다
                if (st.Shadow != null)
                {
                    if (st.Shadow.gameObject.activeSelf != st.Rt.gameObject.activeSelf) st.Shadow.gameObject.SetActive(st.Rt.gameObject.activeSelf);
                    if (st.LifeDriven && st.Shadow.anchorMin != st.Rt.anchorMin) { st.Shadow.anchorMin = st.Rt.anchorMin; st.Shadow.anchorMax = st.Rt.anchorMax; } // 걷는 방문객
                    var sp = Vector2.zero;
                    if (st.Shadow.anchoredPosition != sp) st.Shadow.anchoredPosition = sp;
                    float k = 1f - hop / Mathf.Max(1f, h) * 4f; // 폴짝 뛰면 그림자가 살짝 작아진다
                    st.Shadow.localScale = new Vector3(k, k, 1f);
                }
            }
            AnimateRepairHighlights(t);
        }

        // ───────── 12-11 폴리싱 3-3: 고칠 수 있는 건물 밝기 펄스 ─────────

        private readonly HashSet<string> _highlighted = new HashSet<string>();
        private readonly HashSet<Image> _pulsing = new HashSet<Image>();

        /// <summary>밝기 펄스 주기(초)와 가장 어두울 때 밝기 (가십하버 슬롯 밝기 1↔1.2 를 곱셈 색으로 흉내: 0.78↔1).</summary>
        public const float RepairPulsePeriod = 1.6f, RepairPulseLow = 0.78f;

        /// <summary>그 마을 과제의 복구 오브젝트를 깜빡이게 한다 (골드가 모여 고칠 수 있을 때, LobbyQuestLayer 가 부른다).</summary>
        public void SetRepairHighlight(string villageId, string taskId, bool on)
        {
            string key = villageId + "/" + taskId;
            if (on) _highlighted.Add(key);
            else _highlighted.Remove(key);
        }

        /// <summary>그 과제 오브젝트가 지금 깜빡이는 중인가 (테스트용).</summary>
        public bool IsRepairHighlighted(string villageId, string taskId) => _highlighted.Contains(villageId + "/" + taskId);

        /// <summary>펄스 밝기 (0~1 주기에서 RepairPulseLow~1).</summary>
        public static float RepairPulse(float time)
        {
            float s = 0.5f + 0.5f * Mathf.Cos(time / RepairPulsePeriod * Mathf.PI * 2f);
            return Mathf.Lerp(RepairPulseLow, 1f, s);
        }

        private void AnimateRepairHighlights(float t)
        {
            foreach (var (vid, o, img) in _villageObjects)
            {
                if (img == null) continue;
                bool on = _highlighted.Contains(vid + "/" + o.taskId) && !LobbyQuestLayer.IsDone(vid, o.taskId);
                if (on)
                {
                    float v = RepairPulse(t);
                    var tint = StepTint(HomeProgress.StepsDone(vid, o.taskId));
                    img.color = new Color(tint.r * v, tint.g * v, tint.b * v, 1f);
                    float sc = 1f + (1f - v) * 0.12f; // 어두워질 때 살짝 커진다 (눌러 보라는 신호)
                    img.rectTransform.localScale = new Vector3(sc, sc, 1f);
                    _pulsing.Add(img);
                }
                else if (_pulsing.Remove(img))
                {
                    img.color = StepTint(HomeProgress.StepsDone(vid, o.taskId));
                    img.rectTransform.localScale = Vector3.one;
                }
            }
        }

        /// <summary>
        /// 12-14 나눠 고치기: 끝낸 단계별 밝기. 0 = 먼지 앉은 폐허, 1 = 치운 폐허(밝음), 2 = 고친 건물(아직 꾸미기 전이라 조금 흐림), 3 = 다 고침.
        /// 그림은 2단계(고치기)를 끝냈을 때 새 건물로 바뀐다.
        /// </summary>
        public static Color StepTint(int stepsDone) =>
            stepsDone <= 0 ? new Color(0.8f, 0.78f, 0.76f) : stepsDone == 2 ? new Color(0.86f, 0.84f, 0.82f) : Color.white;

        /// <summary>LobbyLayout.villageArts: 지도에서 비워 둔 마을 자리에 손그림 디오라마를 얹는다 (복구 단계별 그림).</summary>
        private void BuildVillageArts()
        {
            if (layout == null || layout.villageArts == null) return;
            var depthLayer = EnsureStandeeLayer();
            foreach (var a in layout.villageArts)
            {
                if (a == null || string.IsNullOrEmpty(a.villageId) || a.stages == null || a.stages.Count == 0) continue;
                var half = new Vector2(a.width, a.width * a.aspect) * 0.5f; // 지도는 정사각 → 지도 비율 = 그림 비율
                var rt = AdUi.Rect("VillageArt_" + a.villageId, _mapContent, a.mapPosition - half, a.mapPosition + half);
                var img = CmtImage.CreateIconImage(rt, a.stages[0], Color.clear); // 마을 손그림 (Art/Restore)
                img.raycastTarget = false; // 끌기는 지도가 받는다
                _villageArts.Add((a, img));
                if (a.objects == null) continue;
                // 복구 오브젝트: 화면 위쪽(뒤)부터 그려 아래쪽(앞) 오브젝트가 위에 겹친다
                var objs = new List<LobbyLayout.VillageObjectArt>(a.objects);
                objs.RemoveAll(o => o == null || (o.broken == null && o.repaired == null));
                objs.Sort((p, q) => q.rect.yMin.CompareTo(p.rect.yMin));
                var artMin = a.mapPosition - half;
                var artSize = half * 2f;
                foreach (var o in objs)
                {
                    // 12-11 폴리싱 2-3: 오브젝트를 주민과 같은 층(지도 좌표)에 둬서 발 위치로 앞뒤를 정렬한다
                    var ort = AdUi.Rect("VillageObj_" + o.taskId, depthLayer, artMin + Vector2.Scale(o.rect.min, artSize), artMin + Vector2.Scale(o.rect.max, artSize));
                    ort.pivot = new Vector2(0.5f, 0f); // 펄스 때 아래를 기준으로 커진다
                    var oimg = CmtImage.CreateIconImage(ort, o.broken != null ? o.broken : o.repaired, Color.clear); // 복구 오브젝트 그림
                    oimg.raycastTarget = false; // 고치면 켠다 (터치 반응, RefreshVillageArts)
                    _villageObjects.Add((a.villageId, o, oimg));
                    string avid = a.villageId;
                    var obj = o;
                    LifeTap.Attach(ort.gameObject, this, () => TapObject(avid, obj, oimg));
                }
            }
            depthLayer.SetAsLastSibling(); // 마을 그림 위
            RefreshVillageArts();
        }

        /// <summary>섬 위 마을 그림을 지금 복구 단계로 바꾼다 (홈 과제 완료 수 / 마을 완료).</summary>
        public void RefreshVillageArts()
        {
            foreach (var (a, img) in _villageArts)
            {
                if (img == null) continue;
                var home = layout != null ? layout.GetHome(a.villageId) : null;
                int total = home != null && home.tasks != null ? home.tasks.Count : 0;
                int done = total > 0 ? LobbyQuestLayer.DoneCount(a.villageId) : 0;
                bool completed = Progress != null && GetPinState(a.villageId) == LobbyPinState.Completed;
                int i = LobbyLayout.StageIndex(a.stages.Count, done, total, completed);
                var sprite = a.stages[Mathf.Clamp(i, 0, a.stages.Count - 1)];
                if (sprite != null) img.sprite = sprite;
            }
            foreach (var (vid, o, img) in _villageObjects)
            {
                if (img == null) continue;
                // 마을을 완료해도 안 고친 집은 낡은 채로 남는다 (12-03 성엽님: 나중에 와서 고친다)
                bool done = LobbyQuestLayer.IsDone(vid, o.taskId);
                int steps = HomeProgress.StepsDone(vid, o.taskId);
                var sprite = steps >= 2 && o.repaired != null ? o.repaired : o.broken != null ? o.broken : o.repaired;
                if (sprite != null) img.sprite = sprite;
                img.color = StepTint(steps);
                img.raycastTarget = done; // 12-11 고친 건물만 터치 반응
            }
            RefreshLife(); // 12-11 복구 수에 맞춰 마을 활기
        }

        /// <summary>동작 프레임 번호: 초당 fps 장, 주민마다 phase 만큼 어긋나게 (모두 같은 순간에 같은 동작을 하지 않게).</summary>
        public static int FrameIndex(float time, float phase, float fps, int count)
        {
            if (count <= 0) return 0;
            int i = Mathf.FloorToInt((time + phase) * Mathf.Max(1f, fps));
            return ((i % count) + count) % count;
        }

        /// <summary>
        /// 12-11 폴리싱 2-2·2-3·2-4: 주민 층 안을 발 위치(지도 y)로 앞뒤 정렬한다 — 위쪽(멀리)부터 그려 아래쪽(가까이)이 앞에 겹친다.
        /// 복구 오브젝트·주민·나비가 같은 층에 있다. 그림자는 주인 바로 뒤. 원근 배율도 여기서 정한다.
        /// 12-11 수정: 건물은 그림 아래 끝(바닥 앞 꼭짓점) 하나로 정렬하면, 바닥 앞쪽 세모(앞 벽 아래 땅)에 선 주민이
        /// 건물 뒤로 가려진다. 그 세모 안에 선 주민은 그 건물보다 앞으로 보낸다 (<see cref="SortKey"/>).
        /// </summary>
        private void SortDepth()
        {
            if (_standeeLayer == null) return;
            var items = new List<(float y, RectTransform rt, RectTransform shadow)>();
            var objRects = new List<Rect>();
            foreach (var (vid, o, img) in _villageObjects)
            {
                if (img == null) continue;
                var r = img.rectTransform;
                if (o.taskId == PierTask) { items.Add((float.MaxValue, r, null)); continue; } // 부두는 밟고 걷는 바닥 → 맨 뒤 (사람이 널빤지 밑으로 들어가지 않게)
                items.Add((r.anchorMin.y, r, null));
                objRects.Add(Rect.MinMaxRect(r.anchorMin.x, r.anchorMin.y, r.anchorMax.x, r.anchorMax.y));
            }
            foreach (var st in _standees)
            {
                if (st.Rt.parent != _standeeLayer) continue;
                float y = SortKey(new Vector2((st.Rt.anchorMin.x + st.Rt.anchorMax.x) * 0.5f, st.Rt.anchorMin.y), objRects);
                st.Depth = DepthScaleAt(st.Rt.anchorMin);
                if (st.Shadow == null)
                {
                    st.Shadow = AdUi.Rect(st.Rt.name + "_Shadow", _standeeLayer, st.Rt.anchorMin, st.Rt.anchorMax);
                    st.Shadow.pivot = new Vector2(0.5f, 0.5f);
                    CmtImage.CreateIconImage(st.Shadow, FootShadowSprite(), Color.clear).raycastTarget = false;
                }
                items.Add((y, st.Rt, st.Shadow));
            }
            foreach (var l in _lives) // 부두에 앉은 갈매기
                if (l.SitGull != null) items.Add((l.SitGullAt.y, l.SitGull.rectTransform, null));
            items.Sort((p, q) => q.y.CompareTo(p.y)); // 위쪽(먼 곳) 먼저
            int i = 0;
            foreach (var it in items)
            {
                if (it.shadow != null) it.shadow.SetSiblingIndex(i++);
                it.rt.SetSiblingIndex(i++);
            }
        }

        /// <summary>
        /// 마을 렌더 카메라 기울기: 바닥 앞 모서리가 화면에서 가로 1 에 세로 약 0.53 올라간다
        /// (Tools/Blender/village0x_iso.py — 방위 45°, 세로 z 가 sin 58° 로 보이는 정사영 → 바닥 깊이는 sin 32°).
        /// </summary>
        public const float FootprintSlope = 0.53f;

        /// <summary>
        /// 주민 발(foot, 지도 좌표)의 정렬 값 (작을수록 앞). 기본은 발 y.
        /// 건물 그림 칸(objects) 안에서 발이 바닥 앞 세모 — 아래 끝 가운데에서 좌우로 <see cref="FootprintSlope"/> 기울기로 올라가는 선 아래 — 에 있으면
        /// 그 건물 아래 끝보다 조금 작게 해서 건물 앞에 그린다. 세모 위(건물 몸통 쪽)면 건물 뒤.
        /// </summary>
        public static float SortKey(Vector2 foot, IList<Rect> objects)
        {
            float key = foot.y;
            if (objects == null) return key;
            foreach (var r in objects)
            {
                if (foot.x < r.xMin || foot.x > r.xMax || foot.y < r.yMin || foot.y > r.yMax) continue;
                float ground = r.yMin + FootprintSlope * Mathf.Abs(foot.x - r.center.x);
                if (foot.y <= ground) key = Mathf.Min(key, r.yMin - 0.0001f);
            }
            return key;
        }

        /// <summary>그 지도 위치의 원근 배율: 그 자리를 덮는 마을 그림의 아래 끝 = 1+d/2, 위 끝 = 1-d/2 (마을 그림 밖이면 1).</summary>
        private float DepthScaleAt(Vector2 mapPos)
        {
            if (layout == null || layout.villageArts == null) return 1f;
            foreach (var a in layout.villageArts)
            {
                if (a == null) continue;
                var half = new Vector2(a.width, a.width * a.aspect) * 0.5f;
                var min = a.mapPosition - half;
                var max = a.mapPosition + half;
                if (mapPos.x < min.x || mapPos.x > max.x || mapPos.y < min.y || mapPos.y > max.y) continue;
                return DepthScale(Mathf.InverseLerp(min.y, max.y, mapPos.y), layout.residentDepthScale);
            }
            return 1f;
        }

        /// <summary>원근 배율: t = 0(그림 아래, 가까이) → 1+d/2, t = 1(위, 멀리) → 1-d/2.</summary>
        public static float DepthScale(float t, float d) => 1f + d * (0.5f - Mathf.Clamp01(t));

        private static Sprite s_footShadow;

        /// <summary>발밑 그림자: 가운데가 진하고 가장자리로 흐려지는 납작한 타원 (코드로 그림, 그림 파일 없음).</summary>
        public static Sprite FootShadowSprite()
        {
            if (s_footShadow != null) return s_footShadow;
            const int w = 128, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "cmt_foot_shadow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a) * 0.42f; // 부드럽게
                    px[y * w + x] = new Color32(40, 28, 16, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_footShadow = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s_footShadow.name = "cmt_foot_shadow";
            return s_footShadow;
        }

        /// <summary>주민 하나의 화면 크기·원근 배율 (테스트용, 이름 Resident_N01 등). 없으면 (0,0,0).</summary>
        public Vector3 StandeeSizeAndDepth(string name)
        {
            foreach (var st in _standees)
                if (st.Rt != null && st.Rt.name == name) return new Vector3(st.Rt.sizeDelta.x, st.Rt.sizeDelta.y, st.Depth);
            return Vector3.zero;
        }

        /// <summary>주민·나비 층: 지도 위 중첩 캔버스 (정렬은 부모를 따르고 다시 그리기만 따로).</summary>
        private RectTransform EnsureStandeeLayer()
        {
            if (_standeeLayer != null) return _standeeLayer;
            _standeeLayer = AdUi.Stretch("Standees", _mapContent);
            var c = _standeeLayer.gameObject.AddComponent<Canvas>();
            var parentCanvas = _mapContent.GetComponentInParent<Canvas>();
            if (parentCanvas != null) c.additionalShaderChannels = parentCanvas.rootCanvas.additionalShaderChannels; // 글자 외곽선 채널
            _standeeLayer.gameObject.AddComponent<GraphicRaycaster>(); // 나비 말풍선 누르기
            return _standeeLayer;
        }

        /// <summary>LobbyLayout.residents 를 섬 위에 세운다. 동작 프레임(원화를 움직인 것)이 있으면 그걸 돌리고, 없으면 스탠딩 한 장.</summary>
        private void BuildResidents()
        {
            var layer = EnsureStandeeLayer();
            if (layout == null || layout.residents == null) return;
            int i = 0;
            foreach (var r in layout.residents)
            {
                if (r == null || string.IsNullOrEmpty(r.npcId)) continue;
                bool animated = r.frames != null && r.frames.Count > 0 && r.frames[0] != null;
                var rt = AdUi.Rect("Resident_" + r.npcId, layer, r.mapPosition, r.mapPosition);
                rt.pivot = new Vector2(0.5f, animated ? layout.residentFootFrac : 0f); // 발끝이 자리
                var img = CmtImage.CreateIconImage(rt, animated ? r.frames[0] : r.sprite, new Color(0f, 0f, 0f, 0f)); // 섬 위 주민 그림
                img.raycastTarget = true; // 12-11 터치하면 폴짝 + 한마디
                var st = new Standee { Rt = rt, VillageId = r.villageId, NpcId = r.npcId, Phase = 1.3f * i++, Img = img, Frames = animated ? r.frames : null };
                _standees.Add(st);
                LifeTap.Attach(rt.gameObject, this, () => TapStandee(st, ResidentTapLines.For(st.NpcId))); // 12-14: 동물·역할에 맞는 한마디
            }
            EnsureStrollers(); // 주민이 서야 산책을 시작한다
        }

        // 캔버스 크기가 정해진 뒤(첫 프레임)에도 맞도록 매 프레임 지도 위치를 다시 맞춘다.
        private void LateUpdate()
        {
            if (IsShown) ApplyCamera();
        }

        // ───────── 화면 ─────────

        private void RefreshUi()
        {
            if (_root == null) return;
            bool moving = IsCameraMoving;
            _skipOverlay.gameObject.SetActive(moving);
            _skipOverlay.transform.SetAsLastSibling();

            foreach (var st in _standees)
                if (st.VillageId != null) st.Rt.gameObject.SetActive(GetPinState(st.VillageId) != LobbyPinState.Locked);
            RefreshVillageArts();

            foreach (var kv in _pins)
            {
                var state = GetPinState(kv.Key);
                var pin = kv.Value;
                Sprite sprite = null;
                Color fallback = Color.gray;
                if (layout != null)
                {
                    switch (state)
                    {
                        case LobbyPinState.Open:
                            sprite = layout.pinOpen;
                            fallback = new Color(1f, 0.8f, 0.3f);
                            break;
                        case LobbyPinState.Completed:
                            sprite = layout.pinCompleted;
                            fallback = new Color(0.5f, 0.8f, 0.4f);
                            break;
                        default:
                            sprite = layout.pinLocked;
                            break;
                    }
                }
                CmtImage.ApplyIcon(pin.Image, sprite, fallback); // 마을 핀: Simple + Preserve Aspect
                pin.Button.interactable = state == LobbyPinState.Open && !moving && (layout == null || layout.pinsEnterVillage);
                // 핀으로 들어가지 않는 섬 홈(가십하버식)에서는 열린 마을 핀·이름표를 숨긴다 (퀘스트 말풍선과 겹치지 않게)
                pin.Rect.gameObject.SetActive(layout == null || layout.pinsEnterVillage || state != LobbyPinState.Open);
            }

            bool comingSoon = TargetVillageId == null;
            _comingSoon.gameObject.SetActive(comingSoon);
            _comingSoonText.text = layout != null ? layout.comingSoonText : "다음 마을 준비 중";

            _bubble.gameObject.SetActive(!comingSoon && (layout == null || layout.guideMapPosition.x < 0f)); // 섬 위 나비는 말풍선 없이 (가십하버처럼 장면 안 캐릭터만)
            if (!comingSoon) _bubbleText.text = layout != null && layout.guideMapPosition.x >= 0f ? VillageName(TargetVillageId) + "에 가 보자!" : VillageName(TargetVillageId);
        }

        private string VillageName(string villageId)
        {
            var db = Database;
            var row = db != null ? db.GetVillage(villageId) : null;
            return row != null && !string.IsNullOrEmpty(row.Name) ? row.Name : villageId;
        }

        /// <summary>CameraPosition(지도 정규화 좌표)이 화면 가운데 오도록 지도를 옮긴다. 지도 밖이 보이지 않게 가장자리에서 멈춘다.</summary>
        private void ApplyCamera()
        {
            if (_viewport == null || _mapContent == null) return;
            var vp = _viewport.rect.size;
            if (vp.x <= 0f || vp.y <= 0f) return;
            float zoom = EffectiveZoom;
            float aspect = 1f; // 높이 / 너비
            var sprite = _mapImage != null ? _mapImage.sprite : null;
            if (sprite != null && sprite.rect.width > 0f) aspect = sprite.rect.height / sprite.rect.width;
            var size = MapSizeFor(vp, zoom, aspect);
            _mapContent.sizeDelta = size;
            float standH = size.x * (layout != null ? layout.standeeHeight * layout.residentDisplayScale * layout.residentSizeFactor : 0.05f);
            foreach (var st in _standees)
            {
                float hh = standH * st.HeightScale * st.Depth;
                var sd = new Vector2(hh * 0.85f, hh);
                if (st.Rt.sizeDelta != sd) st.Rt.sizeDelta = sd;
                if (st.Shadow != null)
                {
                    var shd = new Vector2(hh * 0.62f, hh * 0.17f);
                    if (st.Shadow.sizeDelta != shd) st.Shadow.sizeDelta = shd;
                }
            }

            var offset = new Vector2(-(CameraPosition.x - 0.5f) * size.x, -(CameraPosition.y - 0.5f) * size.y);
            float maxX = Mathf.Max(0f, (size.x - vp.x) * 0.5f);
            float maxY = Mathf.Max(0f, (size.y - vp.y) * 0.5f);
            offset.x = Mathf.Clamp(offset.x, -maxX, maxX);
            offset.y = Mathf.Clamp(offset.y, -maxY, maxY);
            _mapContent.anchoredPosition = offset;
        }

        /// <summary>
        /// 손가락으로 끌어 섬을 둘러본다 (가십하버 홈처럼). delta = 화면 픽셀. 카메라 연출 중에는 무시.
        /// </summary>
        public void PanBy(Vector2 screenDelta)
        {
            if (IsCameraMoving || _mapContent == null || IsInputLocked) return;
            var canvas = _root != null ? _root.GetComponentInParent<Canvas>() : null;
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            var size = _mapContent.sizeDelta;
            if (size.x <= 0f || size.y <= 0f) return;
            var d = screenDelta / Mathf.Max(0.0001f, scale);
            var cam = CameraPosition - new Vector2(d.x / size.x, d.y / size.y);
            CameraPosition = ClampCamera(cam, size);
            ApplyCamera();
        }

        // ───────── 끌기 관성 (12-08 피드백 "지도 끌 때 뚝뚝 끊긴다") ─────────

        /// <summary>손을 뗀 뒤 지도가 미끄러지는 속도 (화면 픽셀/초).</summary>
        public Vector2 InertiaVelocity { get; private set; }

        /// <summary>관성이 줄어드는 빠르기 (1초에 e^-x 배). 클수록 빨리 멈춘다.</summary>
        public const float InertiaDecay = 5f;

        /// <summary>이 속도(픽셀/초)보다 느리면 멈춘다.</summary>
        public const float InertiaStopSpeed = 30f;

        /// <summary>한 번에 넘겨받는 최대 속도 (튀는 터치 값을 막는다).</summary>
        public const float InertiaMaxSpeed = 6000f;

        /// <summary>손을 떼는 순간의 속도로 지도를 계속 미끄러뜨린다 (다른 게임 지도처럼 서서히 멈춤).</summary>
        public void StartInertia(Vector2 screenVelocity)
        {
            InertiaVelocity = Vector2.ClampMagnitude(screenVelocity, InertiaMaxSpeed);
            if (InertiaVelocity.magnitude < InertiaStopSpeed) InertiaVelocity = Vector2.zero;
        }

        public void StopInertia() => InertiaVelocity = Vector2.zero;

        /// <summary>관성 진행 (플레이 중 Update 가 부른다. 테스트는 직접 부른다).</summary>
        public void TickInertia(float deltaTime)
        {
            if (InertiaVelocity == Vector2.zero || deltaTime <= 0f) return;
            if (!IsShown || IsCameraMoving || IsInputLocked) { InertiaVelocity = Vector2.zero; return; }
            var before = CameraPosition;
            PanBy(InertiaVelocity * deltaTime);
            InertiaVelocity *= Mathf.Exp(-InertiaDecay * deltaTime);
            // 가장자리에 닿아 더 못 가면 멈춘다
            if (InertiaVelocity.magnitude < InertiaStopSpeed || (CameraPosition - before).sqrMagnitude < 1e-12f) InertiaVelocity = Vector2.zero;
        }

        /// <summary>지도 가장자리 밖으로 끌려 가지 않게 카메라 범위를 제한한다 (밖으로 쌓이면 되돌릴 때 한참 끌어야 한다).</summary>
        private Vector2 ClampCamera(Vector2 cam, Vector2 size)
        {
            var vp = _viewport != null ? _viewport.rect.size : size;
            float hx = Mathf.Max(0f, (size.x - vp.x) * 0.5f) / size.x;
            float hy = Mathf.Max(0f, (size.y - vp.y) * 0.5f) / size.y;
            cam.x = Mathf.Clamp(cam.x, 0.5f - hx, 0.5f + hx);
            cam.y = Mathf.Clamp(cam.y, 0.5f - hy, 0.5f + hy);
            return cam;
        }

        // ───────── 두 손가락 확대·축소 (12-03) ─────────

        /// <summary>손가락으로 바꾼 확대 배율 (기본 1 = LobbyLayout.mapZoom 그대로).</summary>
        public float UserZoom { get; private set; } = 1f;

        /// <summary>가장 크게 볼 때 기본의 몇 배.</summary>
        public const float MaxUserZoom = 2f;

        /// <summary>가장 작게 볼 때 기본의 몇 배 (실제 지도는 화면을 덮는 크기보다 작아지지 않는다).</summary>
        public const float MinUserZoom = 0.5f;

        /// <summary>지도 너비 = 화면 너비 × 이 값 (1 이상).</summary>
        public float EffectiveZoom => Mathf.Max(1f, (layout != null ? Mathf.Max(1f, layout.mapZoom) : 2f) * UserZoom);

        /// <summary>
        /// 확대·축소 (factor &gt; 1 = 확대). screenFocus(화면 좌표) 아래의 지도 지점이 그 자리에 머물도록 카메라를 옮긴다.
        /// 카메라 연출·입력 잠금 중에는 무시한다.
        /// </summary>
        public void ZoomBy(float factor, Vector2 screenFocus)
        {
            if (IsCameraMoving || _mapContent == null || _viewport == null || IsInputLocked) return;
            if (factor <= 0f || float.IsNaN(factor)) return;
            float next = Mathf.Clamp(UserZoom * factor, MinUserZoom, MaxUserZoom);
            if (Mathf.Approximately(next, UserZoom)) return;

            var before = _mapContent.sizeDelta;
            var canvas = _root != null ? _root.GetComponentInParent<Canvas>() : null;
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 focus = Vector2.zero; // 화면 가운데에서 손가락 중심까지 (캔버스 단위)
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screenFocus, cam, out var local))
                focus = local - _viewport.rect.center;
            var point = before.x > 0f && before.y > 0f
                ? CameraPosition + new Vector2(focus.x / before.x, focus.y / before.y)
                : CameraPosition;

            UserZoom = next;
            ApplyCamera(); // 새 크기
            var after = _mapContent.sizeDelta;
            if (after.x > 0f && after.y > 0f)
                CameraPosition = ClampCamera(point - new Vector2(focus.x / after.x, focus.y / after.y), after);
            ApplyCamera();
        }

        /// <summary>확대 배율을 기본으로 되돌린다.</summary>
        public void ResetZoom()
        {
            UserZoom = 1f;
            ApplyCamera();
        }

        /// <summary>두 손가락 사이 거리 변화 → 확대 배율 (이전 거리 / 지금 거리). 너무 가까우면 1.</summary>
        public static float PinchFactor(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1)
        {
            float d0 = Vector2.Distance(a0, b0);
            float d1 = Vector2.Distance(a1, b1);
            return d0 < 1f || d1 < 1f ? 1f : d1 / d0;
        }

        /// <summary>
        /// 지도 끌기 입력 (지도 그림이 받은 드래그를 로비에 넘긴다).
        /// 두 손가락이면 끌기 대신 확대·축소 (12-03), 에디터는 마우스 휠로 확대·축소.
        /// </summary>
        private sealed class MapDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerDownHandler
        {
            public LobbyScreenView Owner;
            private Vector2 _last;
            private bool _pinching;
            private Vector2 _pa, _pb;
            private Vector2 _velocity;
            private float _lastTime;

            // 손가락을 대면 미끄러지던 지도가 바로 멈춘다
            public void OnPointerDown(PointerEventData e) => Owner?.StopInertia();

            public void OnBeginDrag(PointerEventData e)
            {
                // 12-08: 끌기 시작 판정 거리(몇 픽셀)만큼 움직인 것도 반영한다 (시작할 때 지도가 손가락보다 늦게 따라와 끊겨 보였다)
                _last = e.pressPosition;
                _velocity = Vector2.zero;
                _lastTime = Time.unscaledTime;
                Owner?.StopInertia();
            }

            public void OnDrag(PointerEventData e)
            {
                // 이동량은 위치 차이로 계산한다 (입력 모듈마다 delta 를 채우는 방식이 달라도 같게 움직이도록)
                var d = e.position - _last;
                _last = e.position;
                if (_pinching || Input.touchCount > 1) { _velocity = Vector2.zero; return; } // 두 손가락 = 확대·축소 (끌기 아님)
                Owner?.PanBy(d);
                float now = Time.unscaledTime, dt = now - _lastTime;
                _lastTime = now;
                if (dt > 1e-4f) _velocity = Vector2.Lerp(_velocity, d / dt, 0.6f); // 최근 움직임 위주 속도
            }

            public void OnEndDrag(PointerEventData e)
            {
                // 손을 떼기 직전에 멈춰 있었으면(0.1초 넘게 움직임 없음) 미끄러지지 않는다
                if (_pinching || Time.unscaledTime - _lastTime > 0.1f) { _velocity = Vector2.zero; return; }
                Owner?.StartInertia(_velocity);
                _velocity = Vector2.zero;
            }

            private void Update()
            {
                if (Owner == null || !Owner.IsShown) { _pinching = false; return; }
                if (Input.touchCount >= 2)
                {
                    var a = Input.GetTouch(0).position;
                    var b = Input.GetTouch(1).position;
                    if (_pinching) Owner.ZoomBy(PinchFactor(_pa, _pb, a, b), (a + b) * 0.5f);
                    _pa = a;
                    _pb = b;
                    _pinching = true;
                    return;
                }
                if (_pinching)
                {
                    _pinching = false;
                    if (Input.touchCount == 1) _last = Input.GetTouch(0).position; // 남은 손가락으로 끌기 이어서 (튀지 않게)
                }
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f) Owner.ZoomBy(1f + wheel * 0.1f, Input.mousePosition);
            }
        }

        /// <summary>
        /// 지도 그림 크기: 너비 = 화면 너비 × mapZoom (LobbyLayout). 세로가 긴 화면(20:9 등)에서 지도 높이가 화면보다 낮으면
        /// 비율을 지키며 키워 위아래까지 덮는다 (T-049: 지도 밖 빈 바탕이 보이지 않게). aspect = 높이 / 너비.
        /// </summary>
        public static Vector2 MapSizeFor(Vector2 viewport, float zoom, float aspect)
        {
            if (aspect <= 0f) aspect = 1f;
            float width = viewport.x * Mathf.Max(1f, zoom);
            if (width * aspect < viewport.y) width = viewport.y / aspect;
            return new Vector2(width, width * aspect);
        }

        /// <summary>로비 화면을 만든다 (한 번만).</summary>
        public void BuildUi()
        {
            if (_root != null) return;

            _root = AdUi.Stretch(RootName, transform);
            var canvas = _root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            _root.gameObject.AddComponent<GraphicRaycaster>();
            // 뒤쪽(보드 화면) 탭을 막는다. 바탕·지도는 노치·홈 바 아래까지 화면 전체를 덮는다 (T-049).
            var backdrop = AdUi.Stretch(BackdropName, _root);
            FullBleedRect.Attach(backdrop);
            CmtImage.CreateSolidImage(backdrop, layout != null ? layout.backgroundColor : new Color(0.98f, 0.94f, 0.82f)); // 지도 밖 바탕 (단색)

            _viewport = AdUi.Stretch("MapViewport", _root);
            FullBleedRect.Attach(_viewport);
            _viewport.gameObject.AddComponent<RectMask2D>();

            _mapContent = AdUi.Rect("MapContent", _viewport, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _mapContent.pivot = new Vector2(0.5f, 0.5f);
            _mapContent.sizeDelta = new Vector2(2160f, 2160f);
            _mapImage = CmtImage.CreateIconImage(AdUi.Stretch("Map", _mapContent), layout != null ? layout.mapSprite : null,
                new Color(0.95f, 0.9f, 0.7f)); // 지도: 비율 유지
            _mapImage.raycastTarget = true; // 끌기 입력을 받는다 (핀 버튼은 그대로 눌린다)
            if (layout != null && layout.mapSprite == null)
                Debug.LogWarning("[Lobby] 섬 지도 그림(LobbyLayout.mapSprite)이 비어 있음 → 단색 바탕만 보인다");
            _viewport.gameObject.AddComponent<MapDrag>().Owner = this;

            // 동료 나비 (콘텐츠 §2-3 "동료 나비가 지도를 펼치고") + 말풍선(다음 마을 이름)
            // 섬 위에 세우기 (가십하버 홈처럼 캐릭터가 장소 안에 있다): 주민 먼저, 나비는 그 위에
            bool guideOnMap = layout != null && layout.guideMapPosition.x >= 0f;
            BuildVillageArts(); // 마을 손그림은 지도 바로 위, 주민·핀 아래
            BuildResidents();
            RectTransform guide;
            if (guideOnMap)
            {
                guide = AdUi.Rect("Guide", EnsureStandeeLayer(), layout.guideMapPosition, layout.guideMapPosition);
                guide.pivot = new Vector2(0.5f, 0f); // 발 위치
                _standees.Add(new Standee { Rt = guide, VillageId = null, Phase = 0.7f, HeightScale = 1f }); // 12-02: 마을 건물과 비율을 맞춰 주민과 같은 키
            }
            else guide = AdUi.Rect("Guide", _root, new Vector2(0.02f, 0.02f), new Vector2(0.40f, 0.30f));
            bool guideAnimated = guideOnMap && layout.guideFrames != null && layout.guideFrames.Count > 0 && layout.guideFrames[0] != null;
            var guideImg = CmtImage.CreateIconImage(guide, guideAnimated ? layout.guideFrames[0] : layout != null ? layout.guideSprite : null,
                new Color(0.3f, 0.3f, 0.3f, 0.8f));
            guideImg.raycastTarget = false;
            if (guideAnimated)
            {
                guide.pivot = new Vector2(0.5f, layout.residentFootFrac);
                var st = _standees[_standees.Count - 1];
                st.Img = guideImg;
                st.Frames = layout.guideFrames;
            }
            SortDepth(); // 12-11: 오브젝트·주민·나비 앞뒤 정렬 + 그림자
            EnsureLifeLayer(); // 12-11 마을 활기 (갈매기·연기·방문객 말풍선) — 주민 위, 복구 말풍선 아래
            var nameTag = AdUi.Rect("NameTag", guide, new Vector2(0.15f, -0.02f), new Vector2(0.85f, 0.12f));
            CmtImage.CreateSolidImage(nameTag, new Color(1f, 1f, 1f, 0.9f)).raycastTarget = false; // 이름표 띠 (단색)
            AdUi.Text(AdUi.Stretch("Name", nameTag), layout != null ? layout.guideName : "나비", 40, Color.black);
            if (guideOnMap) nameTag.gameObject.SetActive(false); // 섬 위 나비는 이름표 없이 (주민들처럼 장면 안 캐릭터)

            // 말풍선은 나비(Guide, 오른쪽 끝 0.40) 오른쪽에 둔다 — 겹치지 않게 (T-049)
            if (guideOnMap)
            {
                // 섬 위 나비 머리 위 말풍선 (다음 마을 이름)
                // 말풍선 크기는 화면 기준 고정 (나비 크기는 지도 배율에 따라 달라지므로)
                _bubble = AdUi.Rect("Bubble", guide, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
                _bubble.pivot = new Vector2(0.5f, 0f);
                _bubble.anchoredPosition = new Vector2(0f, 6f);
                _bubble.sizeDelta = Loc.ExpandedLocaleLayout ? new Vector2(610f, 96f) : new Vector2(440f, 64f);
                CmtImage.CreateSolidImage(_bubble, new Color(1f, 1f, 1f, 0.95f)).raycastTarget = false; // 말풍선 (말풍선 그림 없음 → 단색)
                _bubbleText = AdUi.Text(AdUi.Stretch("Text", _bubble), "", 30, new Color(0.3f, 0.2f, 0.15f));
                _bubbleText.fontStyle = FontStyles.Bold;
                _bubbleText.margin = Vector4.one * TextFitConfig.BoldInkPadding; // 굵은 글자가 칸 끝을 넘지 않게
            }
            else
            {
                _bubble = AdUi.Rect("Bubble", _root, new Vector2(0.42f, 0.20f), new Vector2(0.98f, 0.30f));
                CmtImage.CreateSolidImage(_bubble, new Color(1f, 1f, 1f, 0.95f)).raycastTarget = false; // 말풍선 (말풍선 그림 없음 → 단색)
                _bubbleText = AdUi.Text(AdUi.Stretch("Text", _bubble), "", 48, Color.black);
            }

            // "다음 마을 준비 중" (볼륨 §3)
            _comingSoon = AdUi.Rect("ComingSoon", _root, new Vector2(0.08f, 0.44f), new Vector2(0.92f, 0.56f));
            CmtImage.CreateSolidImage(_comingSoon, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = false; // 안내 띠 덮개
            _comingSoonText = AdUi.Text(AdUi.Stretch("Text", _comingSoon), "", 64, Color.white);
            _comingSoon.gameObject.SetActive(false);

            // 카메라 이동 중에만 켜지는 전체 화면 입력 막기.
            // 12-08 피드백: 잘못 누르면 이동이 뚝 끊기고 화면이 튀었다 → 이동은 1초로 짧게 하고, 그동안 탭은 받기만 하고 무시한다.
            var skip = AdUi.Stretch("LobbySkipOverlay", _root);
            FullBleedRect.Attach(skip);
            CmtImage.CreateSolidImage(skip, new Color(0f, 0f, 0f, 0f)); // 투명 입력 막이
            _skipOverlay = skip.gameObject.AddComponent<Button>();
            _skipOverlay.transition = Selectable.Transition.None;
            skip.gameObject.SetActive(false);

            _root.gameObject.SetActive(false);
        }

        /// <summary>villages.csv 의 마을마다 핀을 만든다 (지도 배치가 있는 마을만).</summary>
        private void RebuildPins()
        {
            var db = Database;
            if (db == null) return;
            foreach (var v in db.Villages)
            {
                if (_pins.ContainsKey(v.VillageId)) continue;
                if (layout == null || layout.GetPin(v.VillageId) == null)
                {
                    Debug.LogWarning($"[CatMergeTown] 로비 지도에 마을 {v.VillageId} 핀 위치가 없다 (LobbyLayout)");
                    continue;
                }
                string id = v.VillageId;
                var pos = layout.GetPin(id).mapPosition;
                var rt = AdUi.Rect("Pin_" + id, _mapContent, pos, pos);
                rt.pivot = new Vector2(0.5f, 0.05f); // 핀 끝이 마을 위치
                rt.sizeDelta = layout.pinSize;
                var img = CmtImage.CreateIconImage(rt, layout.pinLocked, Color.gray);
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() => TapPin(id));
                // 마을 이름표: 핀 아래 간판처럼 (바탕 판 + 굵은 글자)
                var labelRt = AdUi.Rect("Label", rt, new Vector2(-0.75f, -0.42f), new Vector2(1.75f, -0.02f));
                var plate = CatMergeTown.AssetLoading.AddressableAssetStore.Find<Sprite>("ui_panel");
                var plateImg = CmtImage.CreateSlicedImage(labelRt, plate, new Color(1f, 0.96f, 0.86f, 0.95f));
                plateImg.raycastTarget = false;
                if (plate == null) _pendingSprites.Add((plateImg, "ui_panel", true));
                var label = AdUi.Text(AdUi.Stretch("Text", labelRt), VillageName(id), 34, new Color(0.35f, 0.22f, 0.12f));
                label.fontStyle = FontStyles.Bold;
                _pins[id] = new PinView { Rect = rt, Image = img, Button = btn, Label = label };
            }
        }
    }
}
