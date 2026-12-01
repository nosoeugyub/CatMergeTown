using System;
using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Timing;
using CatMergeTown.Villages;
using UnityEngine;

namespace CatMergeTown.Save
{
    /// <summary>
    /// 앱 시작 시 기기 저장본을 읽어 화면에 연결하고(복원), 상태가 바뀌면 저장한다 (T-019, 메커닉 §저장).
    /// 다른 컴포넌트의 Start 보다 먼저 실행돼(DefaultExecutionOrder) BoardView 가 새 마을을 만들기 전에 보드를 연결한다.
    ///
    /// 연결하는 것: 에너지·생산기·증강·주문·마을 진행·광고 일일 횟수 저장소, 골드 지갑, 보드 칸, 마을 인벤토리.
    /// 저장 시점: 상태가 바뀐 프레임의 끝(LateUpdate)에 한 번 파일에 쓴다 + 앱 일시정지·종료 때.
    ///   → 생산·머지·납품·증강 선택·리롤·광고 보상·마을 완료가 모두 그 프레임 안에서 저장된다.
    /// 시작 위치: SaveStartup.Prepare 규칙. 로비 화면이 아직 없어서 LobbyRequested 를 받는 쪽이 없으면
    ///   (startNextVillageWithoutLobby) 다음 마을을 바로 시작한다.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public class GameSaveBootstrap : MonoBehaviour
    {
        [SerializeField] private BoardView board;
        [SerializeField] private BoardScreenController screen;

        [Tooltip("선택: 비우면 씬에서 찾는다")]
        [SerializeField] private VillageInventoryPanel inventoryPanel;

        [Tooltip("선택: 비우면 씬에서 찾는다")]
        [SerializeField] private AdPopupController adPopups;

        [Tooltip("로비 화면(LobbyRequested 구독)이 없을 때 로비 대신 다음 마을을 바로 시작한다 (로비 작업 전 임시)")]
        [SerializeField] private bool startNextVillageWithoutLobby = true;

        public GameSaveService Save { get; private set; }
        public GameDatabase Database { get; private set; }
        public VillageProgressService Progress { get; private set; }
        public EnergyService Energy { get; private set; }
        public StartPlan Plan { get; private set; }
        public bool IsBooted => Save != null;

        /// <summary>로비에서 시작해야 한다 (인자 = 다음 마을 ID, 모두 완료했으면 빈 문자열). 로비 화면 작업이 구독한다.</summary>
        public event Action<string> LobbyRequested;

        public BoardView Board
        {
            get => board;
            set => board = value;
        }

        public BoardScreenController Screen
        {
            get => screen;
            set => screen = value;
        }

        public VillageInventoryPanel InventoryPanel
        {
            get => inventoryPanel;
            set => inventoryPanel = value;
        }

        public AdPopupController AdPopups
        {
            get => adPopups;
            set => adPopups = value;
        }

        public bool StartNextVillageWithoutLobby
        {
            get => startNextVillageWithoutLobby;
            set => startNextVillageWithoutLobby = value;
        }

        private void Start()
        {
            if (IsBooted) return;
            if (board == null) board = FindObjectOfType<BoardView>();
            if (board == null || board.DataSource == null)
            {
                Debug.LogError("[CatMergeTown] GameSaveBootstrap: BoardView/GameDataSource 가 없어 저장을 연결하지 못했다");
                return;
            }
            var db = GameDatabase.Load(board.DataSource);
            foreach (var issue in db.LoadIssues) Debug.LogWarning(issue.ToString());
            Boot(GameSaveService.CreateDefault(), db, () => GameTime.Now);
            Debug.Log($"[CatMergeTown] 저장 연결: {GameSaveService.DefaultPath} ({(Save.LoadedFromStorage ? "저장본 읽음" : "새 저장")}) → {Plan}");
        }

        /// <summary>
        /// 저장을 연결하고 시작 계획대로 화면을 연다 (EditMode 테스트는 메모리 저장소로 직접 부른다).
        /// 보드에 마을이 연결되기 전에 불러야 한다.
        /// </summary>
        public void Boot(GameSaveService save, GameDatabase db, Func<double> now)
        {
            if (IsBooted) throw new InvalidOperationException("이미 저장을 연결했다");
            Save = save ?? throw new ArgumentNullException(nameof(save));
            Database = db ?? throw new ArgumentNullException(nameof(db));
            if (db.Config == null) throw new ArgumentException("GameConfig 가 없다", nameof(db));
            if (board == null) throw new InvalidOperationException("BoardView 가 연결되지 않았다");
            if (screen == null) screen = FindObjectOfType<BoardScreenController>();
            if (inventoryPanel == null) inventoryPanel = FindObjectOfType<VillageInventoryPanel>();
            if (adPopups == null) adPopups = FindObjectOfType<AdPopupController>();

            // 마을 밖에서도 남는 값
            Energy = new EnergyService(db.Config, now ?? (() => GameTime.Now), save.EnergyStore);
            Progress = new VillageProgressService(db, save.ProgressStore);

            var generators = board.GetComponent<BoardGeneratorController>();
            if (generators != null)
            {
                generators.Energy = Energy;
                generators.StateStore = save.GeneratorStore;
            }
            if (screen != null)
            {
                screen.Energy = Energy;
                screen.VillageProgress = Progress;
                screen.AugmentStore = save.AugmentStore;
                screen.OrderStore = save.OrderStore;
                screen.GeneratorStore = save.GeneratorStore;
                screen.TutorialStore = save.TutorialStore;
                screen.SetGold(save.CreateGoldWallet());
                screen.VillageLeft += OnVillageLeft;
            }
            if (adPopups != null) adPopups.DailyStore = save.AdStore;
            if (adPopups != null && screen != null) adPopups.Gold = screen.Gold; // 에너지 0 팝업의 [골드로 충전]

            board.ModelBound += OnBoardModelBound;

            Plan = SaveStartup.Prepare(save, Progress);
            Open(Plan);
            save.Flush();
        }

        private void Open(StartPlan plan)
        {
            if (plan.Location == StartLocation.Village)
            {
                if (plan.RestoreSavedVillage)
                {
                    var model = Save.RestoreBoard(Database, plan.VillageId);
                    if (model != null)
                    {
                        board.VillageId = plan.VillageId;
                        board.Bind(Database, model);
                        return;
                    }
                }
                board.StartVillage(Database, plan.VillageId);
                return;
            }

            if (LobbyRequested != null)
            {
                LobbyRequested.Invoke(plan.VillageId);
                return;
            }
            if (startNextVillageWithoutLobby && !string.IsNullOrEmpty(plan.VillageId))
            {
                Debug.Log($"[CatMergeTown] 로비 화면이 없어 다음 마을 {plan.VillageId} 을 바로 시작한다");
                board.StartVillage(Database, plan.VillageId);
            }
        }

        /// <summary>로비에서 마을로 들어간다 (로비 화면 작업이 부른다). 해금되지 않았거나 완료한 마을이면 false.</summary>
        public bool EnterVillage(string villageId)
        {
            if (!IsBooted || !Progress.CanEnter(villageId)) return false;
            // T-089 (로비 → 마을): 지금 열려 있는 마을이면 보드를 그대로 둔다 (로비만 닫으면 됨)
            if (board.Model != null && board.VillageId == villageId) return true;
            // 저장본이 있으면 이어서, 없으면 시작 배치 (앱 시작 복원 Open() 과 같은 순서)
            var model = Save.RestoreBoard(Database, villageId);
            if (model != null)
            {
                board.VillageId = villageId;
                board.Bind(Database, model);
                return true;
            }
            board.StartVillage(Database, villageId);
            return true;
        }

        private bool IsCompletedVillage(string villageId) => Progress != null && Progress.IsCompleted(villageId);

        private void OnBoardModelBound(BoardModel previous, BoardModel model)
        {
            if (model == null || IsCompletedVillage(board.VillageId))
            {
                Save.UnbindBoard();
                Save.UnbindInventory();
                return;
            }
            Save.BindBoard(model, board.VillageId, IsCompletedVillage);
            var inventory = inventoryPanel != null ? inventoryPanel.Inventory : null;
            if (inventory != null) Save.BindInventory(inventory, board.VillageId, Database);
        }

        private void OnVillageLeft(string villageId)
        {
            Save.ClearVillage(villageId);
            Save.FlushIfDirty();
        }

        /// <summary>바뀐 상태를 지금 파일에 쓴다 (테스트·수동 저장).</summary>
        public bool FlushNow()
        {
            if (!IsBooted) return false;
            if (screen != null && screen.Orders != null)
                Save.SetRestorePct(screen.Orders.VillageId, screen.Orders.Progress.RestorePct);
            return Save.FlushIfDirty();
        }

        private void LateUpdate() => FlushNow();

        private void OnApplicationPause(bool paused)
        {
            if (paused) FlushNow();
        }

        private void OnApplicationQuit() => FlushNow();

        private void OnDestroy()
        {
            FlushNow();
            if (board != null) board.ModelBound -= OnBoardModelBound;
            if (screen != null) screen.VillageLeft -= OnVillageLeft;
            Save?.UnbindBoard();
            Save?.UnbindInventory();
        }
    }
}
