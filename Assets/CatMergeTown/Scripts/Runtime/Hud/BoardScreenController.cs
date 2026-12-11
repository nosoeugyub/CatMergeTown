using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Extras;
using CatMergeTown.Generators;
using CatMergeTown.Inventory;
using CatMergeTown.Orders;
using CatMergeTown.Playtest;
using CatMergeTown.Restore;
using CatMergeTown.Tutorial;
using CatMergeTown.Villages;
using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 연결 (T-020). 보드에 마을이 연결될 때마다(BoardView.ModelBound):
    /// - 주문(OrderService)·복구(RestoreService)를 만들고 마을을 시작한다.
    /// - 에너지는 생산기 컨트롤러와 같은 인스턴스를 쓴다 (HUD 에너지 바·생산·주문 보상이 한 값을 본다).
    /// - 상단 HUD(골드·복구율), 주문 패널, 대표 장소 복구 연출, 주민 대사를 연결한다.
    /// - 주문 완료 → 생산기 해금(M3 unlock_gen).
    /// 골드는 화면이 살아 있는 동안 하나의 지갑을 쓴다 (기기 저장 복원은 GameSaveBootstrap 이 SetGold 로 넣는다, T-019).
    /// </summary>
    [DisallowMultipleComponent]
    public class BoardScreenController : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField] private TopHudView hud;
        [SerializeField] private OrderPanelView orderPanel;
        [SerializeField] private RestoreSceneView restoreView;

        [Tooltip("선택: 주문 요청·감사 대사 (T-024). 있으면 주문 카드의 주민 이름도 여기서 읽는다")]
        [SerializeField] private NpcDialogueView dialogue;

        [Tooltip("확률 판정(증강 bonus_output·extra_recipe·merge_luck) 난수 시드. 0 이면 고정하지 않는다 (재현·QA 용)")]
        [SerializeField] private int randomSeed;

        [Tooltip("증강 선택 요청이 대기 중이면 보드 입력을 막는다 (M7 입장 증강: 보드 조작 전에 선택). " +
                 "AugmentSelectionRequested 를 받는 선택 화면이 있을 때만 막는다")]
        [SerializeField] private bool blockBoardWhileAugmentPending = true;

        private BoardGeneratorController _generators;
        private MergeRules _mergeRules;
        private bool _subscribed;
        private CanvasGroup _boardGroup;

        /// <summary>증강 상태 저장소. null 이면 기기 저장 (PlayerPrefs). 테스트는 메모리 저장소를 넣는다. 다음 마을 연결부터 적용.</summary>
        public IAugmentStateStore AugmentStore { get; set; }

        /// <summary>
        /// 주문 진행 저장소 (T-019). 있으면 마을 연결 때 저장된 진행으로 복원하고, 주문 완료마다 저장한다.
        /// null 이면 저장하지 않는다 (매번 마을 처음 상태). 다음 마을 연결부터 적용.
        /// </summary>
        public IOrderProgressStore OrderStore { get; set; }

        /// <summary>생산기 상태 저장소 (T-019). 앱 재시작 후 삭제 대기 마을 정리에 쓴다. null 이면 플레이 중 PlayerPrefs.</summary>
        public IGeneratorStateStore GeneratorStore { get; set; }

        /// <summary>하우징으로 이사한 생산기 저장소 (12-08 A안). 비우면 플레이 중엔 기기 저장, 에디터·테스트에선 메모리.</summary>
        public IGeneratorHousingStore HousingStore { get; set; }

        /// <summary>마지막으로 마을에 들어갈 때 생산기를 정리한 결과 (테스트·QA 확인용).</summary>
        public GeneratorHousingResult LastHousingResult { get; private set; }

        /// <summary>미션 진행·소멸형 생산기 드롭 수 저장소 (12-03). null 이면 플레이 중 PlayerPrefs, 편집 모드는 메모리.</summary>
        public ILevelExtrasStateStore ExtrasStore { get; set; }

        /// <summary>미션·버블·소멸형 생산기 (12-03 레벨 부가 요소). 마을마다 새로 만든다.</summary>
        public LevelExtrasService Extras { get; private set; }

        private LevelExtrasView _extrasView;

        private ILevelExtrasStateStore ResolveExtrasStore() =>
            ExtrasStore ?? (Application.isPlaying ? new PlayerPrefsLevelExtrasStateStore() : (ExtrasStore = new MemoryLevelExtrasStateStore()));

        /// <summary>
        /// 골드 지갑을 바꾼다 (T-019 저장 복원). 마을이 연결되기 전에 부른다 — 이미 연결된 HUD 는 다음 마을 연결부터 새 지갑을 본다.
        /// </summary>
        public void SetGold(GoldWallet gold)
        {
            if (gold != null) Gold = gold;
        }

        /// <summary>증강 등장 시점 트리거·선택 요청 큐 (M7, T-015).</summary>
        public AugmentTriggerService AugmentTriggers { get; private set; }

        /// <summary>
        /// 증강 선택 화면을 열어야 한다 (요청이 큐 맨 앞이 됨). 받는 쪽은 AugmentTriggers.OpenCurrent 로 후보를 받고 Choose 로 고른다.
        /// 마을 연결 중(입장 증강·저장 복원)에도 보내므로, 늦게 붙는 화면은 AugmentTriggers.TryGetCurrent 로 대기 요청을 확인한다.
        /// </summary>
        public event System.Action<AugmentRequest> AugmentSelectionRequested;

        /// <summary>지금 증강 선택 때문에 보드 입력이 막혀 있다.</summary>
        public bool IsBoardBlockedByAugment { get; private set; }

        /// <summary>
        /// 증강 선택 화면 열기를 잠시 미룬다 (T-025 튜토리얼: 납품 → 복구율 연출 → 첫 증강 화면 순서).
        /// 미루는 동안에도 요청은 큐에 남고 보드 입력은 막힌다. 새 마을이 연결되면 풀린다.
        /// </summary>
        public bool IsAugmentScreenHeld { get; private set; }

        /// <summary>증강 화면 열기를 미루거나 푼다. 풀 때 대기 중인 요청이 있으면 AugmentSelectionRequested 를 바로 보낸다.</summary>
        public void SetAugmentScreenHold(bool hold)
        {
            if (IsAugmentScreenHeld == hold) return;
            IsAugmentScreenHeld = hold;
            UpdateBoardBlock();
            if (!hold && AugmentTriggers != null && AugmentTriggers.TryGetCurrent(out var pending))
                AugmentSelectionRequested?.Invoke(pending);
        }

        /// <summary>
        /// 마을 연결이 끝났다 (주문 시작·저장 복원·입장 증강 요청 뒤, 보드 조작 전). 튜토리얼 안내(T-025)가 이 마을 서비스에 붙는다.
        /// </summary>
        public event System.Action<BoardScreenController> VillageStarted;

        /// <summary>튜토리얼 진행 단계 저장소 (T-025 기기 저장 파일). null 이면 안내 화면이 정한다 (플레이 중 PlayerPrefs).</summary>
        public ITutorialProgressStore TutorialStore { get; set; }

        /// <summary>난수 시드 (0 = 고정 안 함). 다음 마을 연결부터 적용된다.</summary>
        public int RandomSeed
        {
            get => randomSeed;
            set => randomSeed = value;
        }

        private PlaytestLogger _playtestLog;
        private bool _playtestLogSet;

        /// <summary>
        /// 테스트 로그 (T-027). 정하지 않으면 PlaytestLogger.Shared (개발·QA 빌드 플레이 중에만 있음). null 을 넣으면 기록하지 않는다.
        /// 다음 마을 연결부터 적용.
        /// </summary>
        public PlaytestLogger PlaytestLog
        {
            get => _playtestLogSet ? _playtestLog : PlaytestLogger.Shared;
            set
            {
                _playtestLog = value;
                _playtestLogSet = true;
            }
        }

        private PlaytestLogger _activeLog;

        [Tooltip("마을 완료 후 복구 완료 연출이 끝나면 마을 데이터를 자동으로 지운다 (M6 처리 순서 2→4). " +
                 "끄면 로비 흐름이 LeaveCompletedVillage 를 부른다")]
        [SerializeField] private bool autoLeaveAfterCompletion = true;

        [Tooltip("선택: 마을 인벤토리 패널. 비우면 씬에서 찾는다 (마을 완료 시 내용물 삭제)")]
        [SerializeField] private VillageInventoryPanel inventoryPanel;

        private VillageProgressService _villageProgress;

        /// <summary>
        /// 마을 해금·완료 기록 (T-018). 정하지 않으면 플레이 중에는 기기 저장(PlayerPrefs), 에디터(테스트)에서는 메모리 저장소로 만든다.
        /// 다음 마을 연결부터 적용.
        /// </summary>
        public VillageProgressService VillageProgress
        {
            get => _villageProgress;
            set => _villageProgress = value;
        }

        /// <summary>마을 완료 처리기 (보상·완료 기록·다음 마을 해금).</summary>
        public VillageCompletionService Completion { get; private set; }

        /// <summary>마을 완료 처리(보상·기록·해금 저장)가 끝났다. 완료 화면·로비 연출 연결용.</summary>
        public event System.Action<VillageCompletionResult> VillageCompletionRecorded;

        /// <summary>마을 데이터를 지우고 마을을 떠났다 (인자 = 떠난 마을 ID). 로비 이동 연결용.</summary>
        public event System.Action<string> VillageLeft;

        /// <summary>완료 처리는 끝났지만 아직 마을 데이터를 지우지 않았다.</summary>
        public bool IsAwaitingLeave => _completedVillageId != null;

        private string _completedVillageId;
        private bool _leaveNextFrame;

        public VillageInventoryPanel InventoryPanel
        {
            get => inventoryPanel;
            set => inventoryPanel = value;
        }

        public bool AutoLeaveAfterCompletion
        {
            get => autoLeaveAfterCompletion;
            set => autoLeaveAfterCompletion = value;
        }

        public GoldWallet Gold { get; private set; }
        public OrderService Orders { get; private set; }
        public RestoreService Restore { get; private set; }

        /// <summary>이번 마을의 증강 상태·효과 (M7).</summary>
        public AugmentService Augments { get; private set; }

        public BoardView Board
        {
            get => board;
            set => board = value;
        }

        public TopHudView Hud
        {
            get => hud;
            set => hud = value;
        }

        public OrderPanelView OrderPanel
        {
            get => orderPanel;
            set => orderPanel = value;
        }

        public RestoreSceneView RestoreView
        {
            get => restoreView;
            set => restoreView = value;
        }

        public NpcDialogueView Dialogue
        {
            get => EnsureDialogue();
            set => dialogue = value;
        }

        private EnergyService _energy;

        /// <summary>
        /// 에너지 서비스. 생산기 컨트롤러가 있으면 그것과 같은 인스턴스다.
        /// 넣으면(T-019 저장 복원) 생산기 컨트롤러에 에너지가 아직 없을 때 그 값으로 쓴다. 다음 마을 연결부터 적용.
        /// </summary>
        public EnergyService Energy
        {
            get => _generators != null && _generators.Energy != null ? _generators.Energy : _energy;
            set => _energy = value;
        }

        private void Awake()
        {
            EnsureGold();
            EnsureDialogue();
        }

        /// <summary>
        /// 씬에 대사 창 연결이 빠져 있으면(T-087 확인: CatMergeTown_Main 의 dialogue 가 비어 주문 카드·안내에 "N01" 이 보였다)
        /// 같은 씬의 NpcDialogueView 를 찾아 쓴다.
        /// </summary>
        private NpcDialogueView EnsureDialogue()
        {
            if (dialogue == null && Application.isPlaying) dialogue = FindObjectOfType<NpcDialogueView>(true);
            return dialogue;
        }

        private void OnEnable() => Connect();

        private void OnDisable()
        {
            if (_subscribed && board != null)
            {
                board.ModelBound -= OnModelBound;
                board.PieceTapped -= OnPieceTappedReward;
            }
            _subscribed = false;
        }

        private void OnDestroy() => Teardown();

        private void EnsureGold()
        {
            if (Gold == null) Gold = new GoldWallet();
        }

        /// <summary>보드 이벤트에 연결한다. 이미 모델이 있으면 바로 화면을 맞춘다 (EditMode 테스트에서 직접 부른다).</summary>
        public void Connect()
        {
            EnsureGold();
            // 12-11 상자 속 에너지 상자: 보드 가운데에서 가장 가까운 빈칸에 놓는다 (없으면 바로 에너지)
            CatMergeTown.Economy.TreasureChests.PlaceOnBoard = PlaceChestReward;
            CatMergeTown.Economy.TreasureChests.GrantEnergy = GrantChestEnergy;
            if (board == null)
            {
                Debug.LogError("[CatMergeTown] BoardScreenController 에 BoardView 가 연결되지 않았다");
                return;
            }
            _generators = board.GetComponent<BoardGeneratorController>();
            if (!_subscribed)
            {
                board.ModelBound += OnModelBound;
                board.PieceTapped += OnPieceTappedReward;
                _subscribed = true;
            }
            if (board.Model != null && Orders == null) OnModelBound(null, board.Model);
        }

        private void OnModelBound(BoardModel previous, BoardModel model)
        {
            Teardown();
            // 완료한 마을을 떠나기 전에 다른 보드가 연결됨 → 남은 저장본은 FinishPendingCleanup 이 지운다.
            _completedVillageId = null;
            _leaveNextFrame = false;
            var db = board.Database;
            if (model == null || db == null) return;
            if (db.Config == null)
            {
                Debug.LogError("[CatMergeTown] GameConfig 가 없어 주문을 시작할 수 없다");
                return;
            }

            // 생산기 컨트롤러가 먼저 만들었으면 그것을, 아니면 여기서 만들어 넘긴다 (같은 인스턴스).
            if (_energy == null && (_generators == null || _generators.Energy == null)) _energy = EnergyService.CreateDefault(db.Config);
            if (_generators != null && _generators.Energy == null) _generators.Energy = _energy;
            var energy = _generators != null ? _generators.Energy : _energy;

            // 마을 진행 (T-018): 앱이 연출 중 꺼졌던 마을 데이터를 마저 지우고, 완료한 마을은 다시 시작하지 않는다.
            if (_villageProgress == null)
                _villageProgress = new VillageProgressService(db, Application.isPlaying
                    ? new PlayerPrefsVillageProgressStore()
                    : new MemoryVillageProgressStore());
            FinishPendingCleanup();
            if (_villageProgress.IsCompleted(board.VillageId))
            {
                Debug.LogWarning($"[CatMergeTown] 완료한 마을 {board.VillageId} 에는 다시 들어갈 수 없다 (컨셉 §4)");
                var gs = _generators != null ? _generators.Service : null;
                VillageDataCleaner.Clear(new VillageDataRefs
                {
                    VillageId = board.VillageId,
                    Board = model,
                    Generators = gs != null && gs.VillageId == board.VillageId ? gs : null,
                });
                if (_generators != null) _generators.ReleaseService();
                return;
            }
            if (!_villageProgress.TryEnter(board.VillageId))
                Debug.LogWarning($"[CatMergeTown] 해금되지 않은 마을 {board.VillageId} 을 직접 시작했다 (디버그·테스트용)");
            ApplyGeneratorHousing(db, model);
            BoardZones.SyncWithHomes(db, model, HomeProgress.DoneForBoard); // 12-10: 이미 고친 건물의 보드 구역을 연다
            Completion = new VillageCompletionService(_villageProgress, Gold, energy);

            // 증강(M7): 마을마다 새로 만든다. 선택 화면(AugmentSelectionView, T-016)은 AugmentSelectionRequested 로 연결된다.
            Augments = new AugmentService(db, board.VillageId, AugmentStore ?? new PlayerPrefsAugmentStateStore());
            if (_generators != null) _generators.Modifiers = Augments; // 속도 + 출력(bonus_output·extra_recipe)
            if (model.MergeRules == null) model.MergeRules = new MergeRules(db);
            _mergeRules = model.MergeRules;
            _mergeRules.Modifiers = Augments; // merge_luck
            if (randomSeed != 0)
            {
                _mergeRules.Random = new SeededRandom(randomSeed);
                if (_generators != null && _generators.Service != null)
                    _generators.Service.Random = new SeededRandom(unchecked(randomSeed + 1));
            }

            Orders = new OrderService(db, board.VillageId, model, energy, Gold)
            {
                RewardModifiers = Augments,
                RequirementModifiers = Augments, // order_discount
                ReturnModifiers = Augments, // return_on_deliver
            };
            Restore = new RestoreService(db, Orders) { StageRewardModifiers = Augments };
            // 12-04 T-107: 주민 주문은 그 주민의 집을 섬 홈에서 고친 뒤부터 나온다 (집이 없는 주민은 처음부터).
            string homeVillage = board.VillageId;
            Orders.Progress.Eligible = o => HomeProgress.IsOrderEligible(db, homeVillage, o, HomeProgress.DoneForBoard(homeVillage));
            // 12-06 4단계: 이야기 주문 뒤 빈자리는 주민 풀 랜덤 주문 (주민별 좋아하는 체인·연속 금지·앞 마을 손님)
            if (db.NpcOrders != null)
                Orders.Progress.RandomOrders = new RandomOrderMaker(db, homeVillage)
                {
                    Random = randomSeed != 0 ? new SeededRandom(unchecked(randomSeed + 3)) : new SeededRandom(),
                    IsNpcHere = npc => db.Homes == null || db.Homes.IsResidentActive(homeVillage, npc, HomeProgress.DoneForBoard(homeVillage)),
                    AvailableChains = () => HomeProgress.AvailableChains(db, homeVillage, HomeProgress.DoneForBoard(homeVillage)),
                };
            Orders.OrderCompleted += OnOrderCompleted;
            Completion.Attach(Restore); // 마지막 납품 → 스테이지 보상·완료 기록·다음 마을 해금 (M6 순서 1)
            Completion.Completed += OnCompletionRecorded;
            if (restoreView != null) restoreView.TransitionFinished += OnRestoreTransitionFinished;

            if (EnsureDialogue() != null) dialogue.Bind(Orders); // StartVillage 전 (요청 대사)
            // 저장된 주문 진행이 있으면 그대로 복원한다 (T-019). 빈자리는 지금 열 수 있는 주문으로 채운다 (12-04 주문 계속).
            if (OrderStore != null && OrderStore.TryLoad(board.VillageId, out var savedCompleted, out var savedOpen))
            {
                if (OrderStore is IRandomOrderStore randomStore && randomStore.TryLoadRandom(board.VillageId, out var savedRandom))
                    Orders.Progress.RestoreRandom(savedRandom);
                Orders.Progress.Restore(savedCompleted, savedOpen);
                Orders.Progress.Refill();
            }
            else
                Orders.StartVillage();
            SaveOrders();

            if (restoreView != null) restoreView.Bind(Restore, db.Config);
            if (hud != null) hud.Bind(Gold, Orders, Restore);
            if (orderPanel != null)
            {
                orderPanel.Bind(Orders, model, db, NpcName);
                orderPanel.SetPortraitProvider(NpcPortrait);
                orderPanel.RewardFlyRequested -= OnRewardFlyRequested;
                orderPanel.RewardFlyRequested += OnRewardFlyRequested;
            }

            // 증강 등장 시점 (T-015): 주문 완료·복구율 기준은 OrderCompleted 에서, 입장 증강은 여기서 (보드 조작 전).
            AugmentTriggers = new AugmentTriggerService(db, Orders, Augments);
            AugmentTriggers.RequestOpened += OnAugmentRequestOpened;
            AugmentTriggers.RequestResolved += OnAugmentRequestResolved;

            // 테스트 로그 (T-027): 입장 증강 화면도 남기도록 EnterVillage 전에 연결한다.
            _activeLog = PlaytestLog;
            if (_activeLog != null)
            {
                _activeLog.BeginVillage(board.VillageId);
                _activeLog.AttachGenerators(_generators != null ? _generators.Service : null);
                _activeLog.AttachEnergy(energy);
                _activeLog.AttachAugments(AugmentTriggers);
                _activeLog.AttachRestore(Restore);
            }

            // 레벨 부가 요소 (12-03): 미션·버블·소멸형 생산기. 테이블이 없으면 아무것도 하지 않는다.
            Extras = new LevelExtrasService(db, board.VillageId, model, Orders, Gold, energy, () => Timing.GameTime.Now, ResolveExtrasStore());
            if (randomSeed != 0) Extras.Random = new SeededRandom(unchecked(randomSeed + 2));
            if (_extrasView == null) _extrasView = GetComponent<LevelExtrasView>();
            if (_extrasView == null) _extrasView = gameObject.AddComponent<LevelExtrasView>();
            _extrasView.Bind(Extras, board, _generators);

            AugmentTriggers.EnterVillage();
            UpdateBoardBlock();
            VillageStarted?.Invoke(this);

            // 옛 저장본·연출 중 종료: 해금 건물을 이미 고쳤는데 마을 완료가 안 됐으면 지금 끝낸다.
            var unlock = db.Homes != null ? db.Homes.UnlockTask(board.VillageId) : null;
            if (unlock != null && HomeProgress.DoneForBoard(board.VillageId).Contains(unlock.TaskId))
                CompleteVillageFromHome(board.VillageId);
        }

        /// <summary>
        /// 섬 홈에서 과제를 고쳤다 (로비가 부른다, 12-04). 지금 보드 마을이면:
        /// 집 건물 → 생산기를 보드에 놓고 새 주민 주문으로 빈자리를 채운다. 해금 건물은 <see cref="CompleteVillageFromHome"/>.
        /// </summary>
        public void OnHomeTaskRestored(string villageId, string taskId)
        {
            var db = board != null ? board.Database : null;
            if (db?.Homes == null || Orders == null || villageId != Orders.VillageId) return;
            var row = db.Homes.Get(villageId, taskId);
            if (row == null) return;
            if (row.Role == HomeTaskRole.Augment) // 4차: 증강 건물 수리 → 나무 상자
                CatMergeTown.Economy.TreasureChests.Grant(CatMergeTown.Economy.ChestGrade.Wood, CatMergeTown.Economy.TreasureChests.SourceAugmentHome);
            var gs = _generators != null ? _generators.Service : null;
            if (!string.IsNullOrEmpty(row.GenId) && gs != null && gs.VillageId == villageId) gs.Unlock(row.GenId);
            if (!string.IsNullOrEmpty(row.Zone) && board.Model != null) board.UnlockZoneDeferred(row.Zone); // 12-10: 고치면 보드가 넓어진다 (보드로 돌아올 때 걷히는 연출)
            if (Orders.Progress.Refill() > 0) SaveOrders();
        }

        /// <summary>
        /// 해금 건물(마을에서 가장 비싼 건물)을 고쳤다 → 마을 완료 (12-04 T-105: 복구율 대신).
        /// 스테이지 보상·완료 기록·다음 마을 해금 후 다음 프레임에 마을 데이터를 지우고 VillageLeft 를 보낸다 (로비가 완료 화면·다음 마을로).
        /// </summary>
        public bool CompleteVillageFromHome(string villageId)
        {
            if (Restore == null || villageId != Restore.VillageId) return false;
            if (!Restore.CompleteVillage()) return false;
            var cfg = board != null && board.Database != null ? board.Database.Config : null;
            CatMergeTown.Economy.Diamonds.Add(cfg != null ? cfg.diamondPerVillage : 10); // 12-04 T-109: 마을 해금 다이아
            CatMergeTown.Economy.TreasureChests.Grant(CatMergeTown.Economy.ChestGrade.Silver, CatMergeTown.Economy.TreasureChests.SourceVillageComplete); // 4차 (금 상자는 출석 7일째·이벤트용으로 아낀다)
            if (autoLeaveAfterCompletion && IsAwaitingLeave) _leaveNextFrame = true;
            return true;
        }

        private void OnAugmentRequestOpened(AugmentRequest request)
        {
            UpdateBoardBlock();
            if (IsAugmentScreenHeld) return; // SetAugmentScreenHold(false) 에서 연다
            if (AugmentSelectionRequested == null)
                Debug.Log($"[CatMergeTown] {request} — 증강 선택 화면이 연결되지 않았다");
            AugmentSelectionRequested?.Invoke(request);
        }

        private void OnAugmentRequestResolved(AugmentRequest request, string augId) => UpdateBoardBlock();

        /// <summary>
        /// 증강 선택 화면이 늦게 연결됐을 때(AugmentSelectionRequested 구독 직후) 보드 입력 막기를 다시 맞춘다 (T-016 AugmentSelectionView).
        /// </summary>
        public void RefreshAugmentBoardBlock() => UpdateBoardBlock();

        private void UpdateBoardBlock()
        {
            bool block = blockBoardWhileAugmentPending && AugmentSelectionRequested != null &&
                         AugmentTriggers != null && AugmentTriggers.HasPendingRequest;
            SetBoardBlocked(block);
        }

        private void SetBoardBlocked(bool block)
        {
            IsBoardBlockedByAugment = block;
            if (board == null) return;
            if (_boardGroup == null)
            {
                if (!block) return;
                _boardGroup = board.GetComponent<CanvasGroup>();
                if (_boardGroup == null) _boardGroup = board.gameObject.AddComponent<CanvasGroup>();
            }
            _boardGroup.blocksRaycasts = !block;
            _boardGroup.interactable = !block;
        }

        /// <summary>납품 보상: 카드 위치에서 골드 칸으로 코인이 날아간다 (T-087).</summary>
        private void OnRewardFlyRequested(Vector3 fromWorld, int gold, int energy)
        {
            if (hud != null) hud.PlayGoldFly(fromWorld, gold);
        }

        /// <summary>손님 초상 (T-088): 대사 창과 같은 DialogueDataSource 의 스탠딩 그림.</summary>
        private Sprite NpcPortrait(string npcId, bool smile)
        {
            var source = EnsureDialogue() != null ? dialogue.DataSource : null;
            return source != null ? source.GetPortrait(npcId, smile ? NpcExpression.Smile : NpcExpression.Normal) : null;
        }

        private string NpcName(string npcId)
        {
            var dialogueDb = EnsureDialogue() != null ? dialogue.Database : null;
            return dialogueDb != null ? dialogueDb.GetDisplayName(npcId) : npcId;
        }

        private void SaveOrders()
        {
            if (OrderStore == null || Orders == null) return;
            OrderStore.Save(Orders.VillageId, Orders.Progress.CompletedOrderNos, Orders.Progress.OpenOrderNos);
            if (OrderStore is IRandomOrderStore randomStore) randomStore.SaveRandom(Orders.VillageId, Orders.Progress.ExportRandom());
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            SaveOrders();
            GrantOrderChest(e);
            if (!e.HasUnlock) return;
            var service = _generators != null ? _generators.Service : null;
            if (service != null) service.OnOrderCompleted(e.OrderNo);
        }

        /// <summary>4차 보물상자: 랜덤 주문 5번마다 나무 상자, 마을의 마지막 이야기 주문이면 나무 상자.</summary>
        private void GrantOrderChest(OrderCompletedEvent e)
        {
            if (e.Order == null) return;
            if (e.Order.IsRandom)
            {
                CatMergeTown.Economy.TreasureChests.OnRandomOrderCompleted();
                return;
            }
            var db = board != null ? board.Database : null;
            if (db == null) return;
            int last = 0;
            foreach (var o in db.GetOrders(e.VillageId))
                if (!o.IsRandom && o.OrderNo > last) last = o.OrderNo;
            if (e.OrderNo == last)
                CatMergeTown.Economy.TreasureChests.Grant(CatMergeTown.Economy.ChestGrade.Wood, CatMergeTown.Economy.TreasureChests.SourceStoryEnd);
        }

        // M6 순서 1 이 끝남 → 2 복구 완료 연출 (RestoreSceneView 가 StageChanged 로 이미 재생) → 3 로비 → 4 데이터 삭제.
        // 로비·완료 화면은 마을 흐름 작업에서 VillageCompletionRecorded·VillageLeft 에 연결한다.
        private void OnCompletionRecorded(VillageCompletionResult r)
        {
            Debug.Log($"[CatMergeTown] 마을 완료: {r.VillageId} (스테이지 골드 {r.StageGoldGranted}, 에너지 {r.StageEnergyGranted}, " +
                      $"다음 마을 {(r.HasNextVillage ? r.NextVillageId : "준비 중")})");
            _completedVillageId = r.VillageId;
            VillageCompletionRecorded?.Invoke(r);
            // 복구 완료 연출이 없으면 다음 프레임에 떠난다 (납품 처리 중간 — 반환 아이템 배치 등 — 에 지우지 않도록).
            if (autoLeaveAfterCompletion && restoreView == null) _leaveNextFrame = true;
        }

        private void OnRestoreTransitionFinished(RestoreTransition t)
        {
            // 연출 콜백 안에서 연출을 해제하지 않도록 다음 프레임에 떠난다.
            if (t != null && t.IsFinal && autoLeaveAfterCompletion && IsAwaitingLeave) _leaveNextFrame = true;
        }

        /// <summary>
        /// 완료한 마을을 떠난다 (M6 순서 4): 보드·주문·생산기 상태·마을 인벤토리 내용물·증강·남은 리롤 삭제.
        /// 에너지·골드·구매 슬롯 수는 유지한다. 완료 처리 전이면 아무것도 하지 않고 false.
        /// </summary>
        public bool LeaveCompletedVillage()
        {
            _leaveNextFrame = false;
            if (!IsAwaitingLeave) return false;
            string villageId = _completedVillageId;
            _completedVillageId = null;

            var inventory = inventoryPanel != null ? inventoryPanel : FindObjectOfType<VillageInventoryPanel>();
            var genService = _generators != null ? _generators.Service : null;
            VillageDataCleaner.Clear(new VillageDataRefs
            {
                VillageId = villageId,
                Board = board != null ? board.Model : null,
                Inventory = inventory != null ? inventory.Inventory : null,
                Generators = genService != null && genService.VillageId == villageId ? genService : null,
                Augments = Augments,
                ExtrasStore = ResolveExtrasStore(),
            });
            if (_generators != null) _generators.ReleaseService();
            OrderStore?.Clear(villageId);
            Teardown(); // 주문 진행·증강 서비스 참조를 버린다
            _villageProgress?.MarkCleanupDone(villageId);
            VillageLeft?.Invoke(villageId);
            return true;
        }

        /// <summary>
        /// A안 (12-08): 이 마을 board_gens 에 없는 생산기는 하우징으로 보내고, 하우징에 있던 이 마을 생산기는 보드로 돌려놓는다.
        /// 하우징 화면이 오기 전까지는 안내 토스트만 띄운다.
        /// </summary>
        private void ApplyGeneratorHousing(GameDatabase db, BoardModel model)
        {
            if (HousingStore == null)
                HousingStore = Application.isPlaying ? new PlayerPrefsGeneratorHousingStore() : (IGeneratorHousingStore)new MemoryGeneratorHousingStore();
            if (!HousingStore.TryLoad(out var state) || state == null) state = new GeneratorHousingState();
            var result = GeneratorHousing.Apply(model, db, board.VillageId, state);
            LastHousingResult = result;
            int released = VillageFog.ReleaseBound(model, db, board.VillageId, state); // 12-10 첫 마을의 묶인 재료 + 12-11 앞 마을 회색 칸은 다음 마을부터 풀린다
            if (released > 0) Debug.Log($"[CatMergeTown] 앞 마을 묶인 칸 {released}칸 풀림");
            bool fogNew = VillageFog.NeedsApply(db, board.VillageId, state);
            int fog = VillageFog.Apply(model, db, board.VillageId, state, out int preview); // 12-09 마을 10 짙은 안개 + 12-10 다음 마을 예고 (처음 들어갈 때 한 번)
            if (fogNew) Debug.Log($"[CatMergeTown] 마을 {board.VillageId} 짙은 안개 {fog}칸, 다음 마을 예고 {preview}칸");
            string featureNotice = TakeFeatureNotice(db, board.VillageId, state); // 12-10 3-2: 이 마을에서 처음 열린 기능 안내 (한 번)
            if (featureNotice != null)
            {
                LastFeatureNotice = featureNotice;
                if (_generators != null) _generators.ShowNotice(featureNotice);
            }
            if (!result.Changed && !fogNew && featureNotice == null && released == 0) return;
            HousingStore.Save(state);
            if (!result.Changed) return;
            string message = GeneratorHousing.MovedMessage(db, result.MovedToHousing);
            if (message != null && _generators != null) _generators.ShowNotice(message);
            Debug.Log($"[CatMergeTown] 마을 {board.VillageId} 생산기 정리: 하우징으로 [{string.Join(",", result.MovedToHousing)}], 보드로 [{string.Join(",", result.ReturnedToBoard)}]");
        }

        /// <summary>코인·에너지 수집 조각을 탭해 받은 횟수 (12-10, 테스트용).</summary>
        public int RewardsCollected { get; private set; }

        /// <summary>보상 조각 탭 → 받고 보드에서 지운다. 받은 자리에서 "+n" 이 떠오른다.</summary>
        private void OnPieceTappedReward(BoardPiece piece) => CollectReward(piece);

        /// <summary>상자에서 나온 보상 조각을 보드 가운데에서 가장 가까운 빈칸에 놓는다 (12-11). 못 놓으면 false.</summary>
        public bool PlaceChestReward(BoardPiece piece)
        {
            var model = board != null ? board.Model : null;
            if (model == null || piece == null) return false;
            var center = new Vector2Int(model.Width / 2, model.Height / 2);
            return model.TryFindNearestEmpty(center, out var cell) && model.TryPlace(piece, cell);
        }

        private void GrantChestEnergy(int amount) => Energy?.Grant(amount);

        public bool CollectReward(BoardPiece piece)
        {
            var model = board != null ? board.Model : null;
            if (model == null || !BoardRewards.IsReward(piece) || !model.TryFind(piece, out var cell)) return false;
            Vector3 at = board.PieceViews.TryGetValue(piece.Id, out var view) && view != null ? view.transform.position : board.transform.position;
            if (!BoardRewards.Collect(model, cell, Energy, Gold, out var reward)) return false;
            RewardsCollected++;
            var icon = BoardRewards.IsEnergy(reward) ? TopHudView.EnergySprite() : TopHudView.CoinSprite();
            CatMergeTown.UI.FloatingReward.Spawn(board.transform, at, icon, BoardRewards.Value(reward));
            CatMergeTown.UI.Haptics.Light();
            return true;
        }

        /// <summary>마지막으로 띄운 "새 기능" 안내 (테스트용).</summary>
        public string LastFeatureNotice { get; private set; }

        /// <summary>
        /// 이 마을에서 처음 열리는 기능 안내를 한 번만 꺼낸다 (기능 해금 표, 12-10 3-2). 이미 띄운 마을이거나 안내가 없으면 null.
        /// </summary>
        public static string TakeFeatureNotice(GameDatabase db, string villageId, GeneratorHousingState state)
        {
            var notices = db?.Features?.NoticesFor(villageId);
            if (notices == null || notices.Count == 0 || state == null) return null;
            if (state.featureNoticeVillages == null) state.featureNoticeVillages = new System.Collections.Generic.List<string>();
            if (state.featureNoticeVillages.Contains(villageId)) return null;
            state.featureNoticeVillages.Add(villageId);
            return string.Join(" / ", System.Linq.Enumerable.Select(notices, n => n.Notice));
        }

        /// <summary>지난 실행에서 완료 기록 후 데이터 삭제 전에 꺼진 마을의 저장본을 지운다 (M6 "다시 켰을 때 로비로, 보상은 다시 주지 않는다").</summary>
        private void FinishPendingCleanup()
        {
            if (_villageProgress == null || !_villageProgress.HasPendingCleanup) return;
            string id = _villageProgress.PendingCleanupVillageId;
            VillageDataCleaner.Clear(new VillageDataRefs
            {
                VillageId = id,
                GeneratorStore = GeneratorStore ?? (Application.isPlaying ? new PlayerPrefsGeneratorStateStore() : null),
                AugmentStore = AugmentStore ?? (Application.isPlaying ? new PlayerPrefsAugmentStateStore() : null),
                ExtrasStore = ResolveExtrasStore(),
            });
            OrderStore?.Clear(id);
            _villageProgress.MarkCleanupDone(id);
        }

        private void Update()
        {
            if (_leaveNextFrame) LeaveCompletedVillage();
            if (_activeLog == null) return;
            // 생산기 서비스가 이 컨트롤러보다 늦게 만들어진 경우에도 붙는다 (같은 인스턴스면 무시).
            _activeLog.AttachGenerators(_generators != null ? _generators.Service : null);
            _activeLog.Tick();
        }

        private void Teardown()
        {
            if (CatMergeTown.Economy.TreasureChests.PlaceOnBoard == (System.Func<BoardPiece, bool>)PlaceChestReward) CatMergeTown.Economy.TreasureChests.PlaceOnBoard = null;
            if (CatMergeTown.Economy.TreasureChests.GrantEnergy == (System.Action<int>)GrantChestEnergy) CatMergeTown.Economy.TreasureChests.GrantEnergy = null;
            if (_activeLog != null)
            {
                _activeLog.DetachAll();
                _activeLog = null;
            }
            if (hud != null) hud.Unbind(keepGold: true);
            if (orderPanel != null) orderPanel.Unbind();
            if (restoreView != null) restoreView.Unbind();
            if (dialogue != null) dialogue.Unbind();
            if (_extrasView != null) _extrasView.Unbind();
            if (Extras != null)
            {
                Extras.Dispose();
                Extras = null;
            }
            if (AugmentTriggers != null)
            {
                AugmentTriggers.RequestOpened -= OnAugmentRequestOpened;
                AugmentTriggers.RequestResolved -= OnAugmentRequestResolved;
                AugmentTriggers.Dispose();
                AugmentTriggers = null;
            }
            IsAugmentScreenHeld = false;
            SetBoardBlocked(false);
            if (restoreView != null) restoreView.TransitionFinished -= OnRestoreTransitionFinished;
            if (Completion != null)
            {
                Completion.Completed -= OnCompletionRecorded;
                Completion.Dispose();
                Completion = null;
            }
            if (Restore != null) Restore.Dispose();
            if (Orders != null) Orders.OrderCompleted -= OnOrderCompleted;
            if (_mergeRules != null && ReferenceEquals(_mergeRules.Modifiers, Augments)) _mergeRules.Modifiers = null;
            _mergeRules = null;
            Restore = null;
            Orders = null;
            Augments = null;
        }
    }
}
