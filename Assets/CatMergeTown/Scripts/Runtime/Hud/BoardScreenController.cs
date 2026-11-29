using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Orders;
using CatMergeTown.Playtest;
using CatMergeTown.Restore;
using UnityEngine;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 머지 보드 화면 연결 (T-020). 보드에 마을이 연결될 때마다(BoardView.ModelBound):
    /// - 주문(OrderService)·복구(RestoreService)를 만들고 마을을 시작한다.
    /// - 에너지는 생산기 컨트롤러와 같은 인스턴스를 쓴다 (HUD 에너지 바·생산·주문 보상이 한 값을 본다).
    /// - 상단 HUD(골드·복구율), 주문 패널, 대표 장소 복구 연출, 주민 대사를 연결한다.
    /// - 주문 완료 → 생산기 해금(M3 unlock_gen).
    /// 골드는 화면이 살아 있는 동안 하나의 지갑을 쓴다 (저장은 저장 작업에서 연결 — GoldWallet 참고).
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

        /// <summary>증강 등장 시점 트리거·선택 요청 큐 (M7, T-015).</summary>
        public AugmentTriggerService AugmentTriggers { get; private set; }

        /// <summary>
        /// 증강 선택 화면을 열어야 한다 (요청이 큐 맨 앞이 됨). 받는 쪽은 AugmentTriggers.OpenCurrent 로 후보를 받고 Choose 로 고른다.
        /// 마을 연결 중(입장 증강·저장 복원)에도 보내므로, 늦게 붙는 화면은 AugmentTriggers.TryGetCurrent 로 대기 요청을 확인한다.
        /// </summary>
        public event System.Action<AugmentRequest> AugmentSelectionRequested;

        /// <summary>지금 증강 선택 때문에 보드 입력이 막혀 있다.</summary>
        public bool IsBoardBlockedByAugment { get; private set; }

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
            get => dialogue;
            set => dialogue = value;
        }

        public EnergyService Energy => _generators != null ? _generators.Energy : null;

        private void Awake() => EnsureGold();

        private void OnEnable() => Connect();

        private void OnDisable()
        {
            if (_subscribed && board != null) board.ModelBound -= OnModelBound;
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
            if (board == null)
            {
                Debug.LogError("[CatMergeTown] BoardScreenController 에 BoardView 가 연결되지 않았다");
                return;
            }
            _generators = board.GetComponent<BoardGeneratorController>();
            if (!_subscribed)
            {
                board.ModelBound += OnModelBound;
                _subscribed = true;
            }
            if (board.Model != null && Orders == null) OnModelBound(null, board.Model);
        }

        private void OnModelBound(BoardModel previous, BoardModel model)
        {
            Teardown();
            var db = board.Database;
            if (model == null || db == null) return;
            if (db.Config == null)
            {
                Debug.LogError("[CatMergeTown] GameConfig 가 없어 주문을 시작할 수 없다");
                return;
            }

            // 생산기 컨트롤러가 먼저 만들었으면 그것을, 아니면 여기서 만들어 넘긴다 (같은 인스턴스).
            if (_generators != null && _generators.Energy == null) _generators.Energy = EnergyService.CreateDefault(db.Config);
            var energy = _generators != null ? _generators.Energy : EnergyService.CreateDefault(db.Config);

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
            Orders.OrderCompleted += OnOrderCompleted;
            Restore.VillageCompleted += OnVillageCompleted;

            if (dialogue != null) dialogue.Bind(Orders); // StartVillage 전 (요청 대사)
            Orders.StartVillage();
            Restore.SyncSilently();

            if (restoreView != null) restoreView.Bind(Restore, db.Config);
            if (hud != null) hud.Bind(Gold, Orders, Restore);
            if (orderPanel != null) orderPanel.Bind(Orders, model, db, NpcName);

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

            AugmentTriggers.EnterVillage();
            UpdateBoardBlock();
        }

        private void OnAugmentRequestOpened(AugmentRequest request)
        {
            UpdateBoardBlock();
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

        private string NpcName(string npcId)
        {
            var dialogueDb = dialogue != null ? dialogue.Database : null;
            return dialogueDb != null ? dialogueDb.GetDisplayName(npcId) : npcId;
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            if (!e.HasUnlock) return;
            var service = _generators != null ? _generators.Service : null;
            if (service != null) service.OnOrderCompleted(e.OrderNo);
        }

        // 마을 완료 화면·로비 이동은 마을 흐름 작업에서 이 이벤트에 연결한다.
        private void OnVillageCompleted(VillageCompletedEvent e) =>
            Debug.Log($"[CatMergeTown] 마을 완료: {e.VillageId} (스테이지 골드 {e.StageGold}, 에너지 {e.StageEnergy})");

        private void Update()
        {
            if (_activeLog == null) return;
            // 생산기 서비스가 이 컨트롤러보다 늦게 만들어진 경우에도 붙는다 (같은 인스턴스면 무시).
            _activeLog.AttachGenerators(_generators != null ? _generators.Service : null);
            _activeLog.Tick();
        }

        private void Teardown()
        {
            if (_activeLog != null)
            {
                _activeLog.DetachAll();
                _activeLog = null;
            }
            if (hud != null) hud.Unbind();
            if (orderPanel != null) orderPanel.Unbind();
            if (restoreView != null) restoreView.Unbind();
            if (dialogue != null) dialogue.Unbind();
            if (AugmentTriggers != null)
            {
                AugmentTriggers.RequestOpened -= OnAugmentRequestOpened;
                AugmentTriggers.RequestResolved -= OnAugmentRequestResolved;
                AugmentTriggers.Dispose();
                AugmentTriggers = null;
            }
            SetBoardBlocked(false);
            if (Restore != null)
            {
                Restore.VillageCompleted -= OnVillageCompleted;
                Restore.Dispose();
            }
            if (Orders != null) Orders.OrderCompleted -= OnOrderCompleted;
            if (_mergeRules != null && ReferenceEquals(_mergeRules.Modifiers, Augments)) _mergeRules.Modifiers = null;
            _mergeRules = null;
            Restore = null;
            Orders = null;
            Augments = null;
        }
    }
}
