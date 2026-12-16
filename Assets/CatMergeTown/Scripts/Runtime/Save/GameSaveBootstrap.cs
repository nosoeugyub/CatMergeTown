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
    /// 연결하는 것: 에너지·생산기·주문·마을 진행·광고 일일 횟수 저장소, 골드 지갑, 보드 칸, 마을 인벤토리.
    /// 저장 시점: 상태가 바뀐 프레임의 끝(LateUpdate)에 한 번 파일에 쓴다 + 앱 일시정지·종료 때.
    ///   → 생산·머지·납품·광고 보상·마을 완료가 모두 그 프레임 안에서 저장된다.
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

        /// <summary>7일 출석 (12-08). Boot 에서 만든다. 마을 1을 끝낸 뒤부터 로비가 열릴 때 오늘 보상 팝업을 띄운다.</summary>
        public CatMergeTown.Economy.DailyRewardService DailyReward { get; private set; }

        public CatMergeTown.Economy.DailyRewardView DailyRewardView { get; private set; }

        /// <summary>출석 저장소 (비우면 플레이 중엔 기기 저장, 에디터·테스트에선 메모리).</summary>
        public CatMergeTown.Economy.IDailyRewardStore DailyRewardStore { get; set; }

        /// <summary>출석 날짜 (비우면 기기 현지 시각).</summary>
        public Func<DateTime> DailyRewardClock { get; set; }

        private CatMergeTown.Lobby.LobbyScreenView _dailyLobby;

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
            CatMergeTown.Cloud.CloudRunner.Attach(Save, adPopups);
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
                screen.OrderStore = save.OrderStore;
                screen.GeneratorStore = save.GeneratorStore;
                screen.TutorialStore = save.TutorialStore;
                screen.SetGold(save.CreateGoldWallet());
                screen.VillageLeft += OnVillageLeft;
            }
            if (adPopups != null) adPopups.DailyStore = save.AdStore;
            if (adPopups != null && screen != null) adPopups.Gold = screen.Gold; // 에너지 0 팝업의 [골드로 충전]
            if (adPopups != null) adPopups.CurrentVillage = () => board != null && board.Database != null ? board.Database.GetVillage(board.VillageId) : null; // 충전 가격도 마을 골드 크기대로

            board.ModelBound += OnBoardModelBound;
            SetupDailyReward();
            SetupShop();
            SetupGeneratorUpgrade(generators);

            Plan = SaveStartup.Prepare(save, Progress);
            Open(Plan);
            save.Flush();
        }

        private void SetupDailyReward()
        {
            var store = DailyRewardStore ?? (Application.isPlaying
                ? new CatMergeTown.Economy.PlayerPrefsDailyRewardStore()
                : (CatMergeTown.Economy.IDailyRewardStore)new CatMergeTown.Economy.MemoryDailyRewardStore());
            DailyReward = new CatMergeTown.Economy.DailyRewardService(DailyRewardClock ?? (() => DateTime.Now), store);
            if (adPopups != null)
            {
                DailyRewardView = adPopups.GetComponent<CatMergeTown.Economy.DailyRewardView>();
                if (DailyRewardView == null) DailyRewardView = adPopups.gameObject.AddComponent<CatMergeTown.Economy.DailyRewardView>();
                DailyRewardView.Service = DailyReward;
                DailyRewardView.Energy = Energy;
                DailyRewardView.Gold = screen != null ? screen.Gold : null;
            }
            _dailyLobby = FindObjectOfType<CatMergeTown.Lobby.LobbyScreenView>();
            if (_dailyLobby != null) _dailyLobby.Shown += OnLobbyShownForDailyReward;
        }

        // ───────── 상점 (12-08, 3차: 테스트 결제) ─────────
        public CatMergeTown.Economy.ShopService Shop { get; private set; }
        public CatMergeTown.Economy.ShopView ShopView { get; private set; }
        private CatMergeTown.Hud.TopHudView _shopHud;

        private void SetupShop()
        {
            Shop?.Offers?.Stop();
            Shop = CatMergeTown.Economy.ShopService.ForGame(Energy, CatMergeTown.Timing.BuildFlavor.IsDevOrQa);
            if (Application.isPlaying && CatMergeTown.Economy.ShopService.GameIapEnabled && !Shop.FakePayments && CatMergeTown.Economy.Payments.Store != null)
            {
                Shop.Payments = CatMergeTown.Economy.Payments.Store;
                Shop.PaidDelivered += _ => { Save.Flush(); CatMergeTown.Cloud.CloudRunner.UploadNow(); };
            }
            if (Application.isPlaying)
                Shop.Offers = CatMergeTown.Economy.DevOffers.Start(Energy, () => board != null ? board.VillageId : null, Shop.FakePayments);
            Shop.Daily = () => adPopups != null && adPopups.EnsureRewards() ? adPopups.Rewards.Limits : null; // 팝업 충전과 같은 하루 횟수
            Shop.Ads = () => adPopups != null && adPopups.EnsureRewards() ? adPopups.Rewards : null; // 12-15 상점 하루 선물의 광고 칸
            // 12-11 5-8 스타터 번들: 해금 마을(features.csv starter_bundle)에 처음 들어간 때부터 48시간
            Shop.Starter = new CatMergeTown.Economy.StarterBundle(Application.isPlaying
                ? new CatMergeTown.Economy.PlayerPrefsStarterBundleStore()
                : (CatMergeTown.Economy.IStarterBundleStore)new CatMergeTown.Economy.MemoryStarterBundleStore());
            if (adPopups != null)
            {
                ShopView = adPopups.GetComponent<CatMergeTown.Economy.ShopView>();
                if (ShopView == null) ShopView = adPopups.gameObject.AddComponent<CatMergeTown.Economy.ShopView>();
                ShopView.Service = Shop;
            }
            Shop.Payments?.SetDelivery(Shop.DeliverPaid); // 스타터 번들까지 준비된 뒤. 지난번에 못 받은 결제도 이때 들어온다
            _shopHud = FindObjectOfType<CatMergeTown.Hud.TopHudView>();
            if (_shopHud != null) _shopHud.ShopRequested += OpenShop;
        }

        public void OpenShop()
        {
            // 12-10 3-2 기능 해금 표: 상점은 마을 2부터 (12-15 V03→V02). 그 전엔 안내만.
            var db = board != null ? board.Database : null;
            string village = board != null ? board.VillageId : null;
            if (db?.Features != null && !db.Features.IsUnlocked(CatMergeTown.Data.FeatureTable.Shop, village))
            {
                LastShopLockedMessage = db.Features.LockedMessage(CatMergeTown.Data.FeatureTable.Shop);
                var gens = board.GetComponent<BoardGeneratorController>();
                if (gens != null) gens.ShowNotice(LastShopLockedMessage);
                return;
            }
            if (ShopView != null) ShopView.Open();
        }

        /// <summary>상점이 잠겨 있을 때 띄운 안내 (테스트용).</summary>
        public string LastShopLockedMessage { get; private set; }

        // ───────── 생산기 업그레이드 (12-08, 4차) ─────────
        public CatMergeTown.Hud.GeneratorUpgradePopup UpgradePopup { get; private set; }
        private CatMergeTown.Hud.GeneratorStatusOverlay _upgradeOverlay;
        private BoardGeneratorController _upgradeGenerators;

        private void SetupGeneratorUpgrade(BoardGeneratorController generators)
        {
            _upgradeGenerators = generators;
            if (adPopups != null)
            {
                UpgradePopup = adPopups.GetComponent<CatMergeTown.Hud.GeneratorUpgradePopup>();
                if (UpgradePopup == null) UpgradePopup = adPopups.gameObject.AddComponent<CatMergeTown.Hud.GeneratorUpgradePopup>();
                UpgradePopup.IconOf = id => board != null ? board.Database?.Icons?.GetGeneratorIcon(id) : null;
                UpgradePopup.NameOf = id => board != null && board.Database != null ? board.Database.GetGenerator(id)?.Name : null;
            }
            _upgradeOverlay = board != null ? board.GetComponent<CatMergeTown.Hud.GeneratorStatusOverlay>() : null;
            if (_upgradeOverlay != null) _upgradeOverlay.LevelChipClicked += OpenGeneratorUpgrade;
            CatMergeTown.Economy.TreasureChests.Opened += OnChestOpened;
            if (adPopups != null)
            {
                RecipePopup = adPopups.GetComponent<CatMergeTown.Hud.RecipeDiscoveryPopup>();
                if (RecipePopup == null) RecipePopup = adPopups.gameObject.AddComponent<CatMergeTown.Hud.RecipeDiscoveryPopup>();
            }
            CatMergeTown.Board.RecipeDiscovery.Discovered += OnRecipeDiscovered;
        }

        /// <summary>"새 레시피 발견!" 팝업 (12-09 이종머지).</summary>
        public CatMergeTown.Hud.RecipeDiscoveryPopup RecipePopup { get; private set; }

        private void OnRecipeDiscovered(CatMergeTown.Data.RecipeRow r)
        {
            if (RecipePopup != null) RecipePopup.Open(board != null ? board.Database : null, r);
        }

        /// <summary>보물상자가 열리면 보드 안내 문구로 내용물을 보여 준다 (연출은 그림이 생기면).</summary>
        private void OnChestOpened(CatMergeTown.Economy.ChestReward r)
        {
            if (_upgradeGenerators != null) _upgradeGenerators.ShowNotice(r.Message);
        }

        public void OpenGeneratorUpgrade(string genId)
        {
            var service = _upgradeGenerators != null ? _upgradeGenerators.Service : null;
            if (UpgradePopup != null && service != null) UpgradePopup.Open(service, genId);
        }

        /// <summary>마을 1을 끝낸 뒤(튜토리얼과 겹치지 않게) 로비가 열리면 오늘 출석 보상을 띄운다.</summary>
        public bool TryShowDailyReward()
        {
            if (DailyRewardView == null || Progress == null || Progress.CompletedVillageIds.Count == 0) return false;
            return DailyRewardView.OpenIfClaimable();
        }

        private void OnLobbyShownForDailyReward() => TryShowDailyReward();

        private void Open(StartPlan plan)
        {
            if (plan.Location == StartLocation.Village)
            {
                OpenBoard(plan.VillageId);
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
                OpenBoard(plan.VillageId);
            }
        }

        /// <summary>로비에서 마을로 들어간다 (로비 화면 작업이 부른다). 해금되지 않았거나 완료한 마을이면 false.</summary>
        public bool EnterVillage(string villageId)
        {
            if (!IsBooted || !Progress.CanEnter(villageId)) return false;
            // T-089 (로비 → 마을): 지금 열려 있는 마을이면 보드를 그대로 둔다 (로비만 닫으면 됨)
            if (board.Model != null && board.VillageId == villageId) return true;
            OpenBoard(villageId);
            return true;
        }

        /// <summary>
        /// 마을 보드 화면을 연다 (12-06: 보드는 게임 전체 1개). 열린 보드가 있으면 그대로, 없으면 저장본, 그것도 없으면 처음 시작 보드.
        /// </summary>
        private void OpenBoard(string villageId)
        {
            if (board.Model == null)
            {
                var model = Save.RestoreBoard(Database);
                if (model != null)
                {
                    board.VillageId = villageId;
                    board.Bind(Database, model);
                    return;
                }
            }
            board.StartVillage(Database, villageId);
        }

        private bool IsCompletedVillage(string villageId) => Progress != null && Progress.IsCompleted(villageId);

        private void OnBoardModelBound(BoardModel previous, BoardModel model)
        {
            if (model == null)
            {
                Save.UnbindBoard();
                Save.UnbindInventory();
                return;
            }
            Save.BindBoard(model, board.VillageId, IsCompletedVillage);
            var inventory = inventoryPanel != null ? inventoryPanel.Inventory : null;
            if (inventory != null) Save.BindInventory(inventory, board.VillageId, Database);
            if (CatMergeTown.Economy.ShopService.GameIapEnabled && Shop?.Starter != null && Shop.Starter.Reach(Database, board.VillageId))
                Debug.Log($"[CatMergeTown] 스타터 번들 열림 ({board.VillageId}, 48시간)");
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
            Shop?.Offers?.Stop();
            Shop?.Payments?.SetDelivery(null); // 화면이 없는 동안 온 결제는 다음에 지급
            FlushNow();
            if (board != null) board.ModelBound -= OnBoardModelBound;
            if (screen != null) screen.VillageLeft -= OnVillageLeft;
            if (_dailyLobby != null) _dailyLobby.Shown -= OnLobbyShownForDailyReward;
            if (_shopHud != null) _shopHud.ShopRequested -= OpenShop;
            if (_upgradeOverlay != null) _upgradeOverlay.LevelChipClicked -= OpenGeneratorUpgrade;
            CatMergeTown.Economy.TreasureChests.Opened -= OnChestOpened;
            CatMergeTown.Board.RecipeDiscovery.Discovered -= OnRecipeDiscovered;
            Save?.UnbindBoard();
            Save?.UnbindInventory();
        }
    }
}
