using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Inventory;
using CatMergeTown.Orders;
using CatMergeTown.Tutorial;
using CatMergeTown.Villages;
using UnityEngine;

namespace CatMergeTown.Save
{
    /// <summary>
    /// 기기 로컬 저장 (메커닉 §저장, §4 저장 값). 저장 파일 1개(SaveData)를 메모리에 들고,
    /// 각 시스템의 저장소 인터페이스(에너지·마을 진행·광고·생산기·증강·주문)를 이 파일의 칸으로 연결한다.
    /// 보드·골드·마을 인벤토리는 Bind* 로 연결하면 바뀔 때마다 칸을 갱신한다.
    ///
    /// 저장 시점: 상태가 바뀌면(생산·머지·이동·납품·증강 선택·리롤·광고 보상·마을 완료 등) 칸을 갱신하고 IsDirty 를 켠다.
    /// 실제 파일 쓰기는 Flush — GameSaveBootstrap 이 매 프레임 끝(LateUpdate)·앱 일시정지·종료 때 부른다.
    /// 한 번의 조작(예: 마지막 납품 → 주문 보상·스테이지 보상·완료 기록·다음 마을 해금)이 같은 프레임에 끝나므로
    /// 그 결과가 파일 1번 쓰기로 "한 번에" 저장된다 (M6 처리 순서 1).
    /// </summary>
    public sealed class GameSaveService
    {
        public const string DefaultFolderName = "CatMergeTown";
        public const string DefaultFileName = "save.json";

        private readonly ISaveStorage _storage;

        public SaveData Data { get; private set; }

        /// <summary>파일에 쓰지 않은 변경이 있다.</summary>
        public bool IsDirty { get; private set; }

        /// <summary>시작할 때 저장본을 읽었다 (false = 처음 실행 또는 저장본이 모두 깨짐).</summary>
        public bool LoadedFromStorage { get; private set; }

        /// <summary>파일 쓰기에 성공했다.</summary>
        public event Action Saved;

        public IEnergyStateStore EnergyStore { get; }
        public IVillageProgressStore ProgressStore { get; }
        public IAdDailyStore AdStore { get; }
        public IGeneratorStateStore GeneratorStore { get; }
        public IAugmentStateStore AugmentStore { get; }
        public IOrderProgressStore OrderStore { get; }

        /// <summary>튜토리얼 진행 단계 (T-025) — SaveData.tutorialStep 칸.</summary>
        public ITutorialProgressStore TutorialStore { get; }

        /// <summary>섬 홈 튜토리얼 진행 단계 (T-097) — SaveData.islandTutorialStep 칸.</summary>
        public ITutorialProgressStore IslandTutorialStore { get; }

        public GameSaveService(ISaveStorage storage)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            EnergyStore = new EnergyAdapter(this);
            ProgressStore = new ProgressAdapter(this);
            AdStore = new AdAdapter(this);
            GeneratorStore = new GeneratorAdapter(this);
            AugmentStore = new AugmentAdapter(this);
            OrderStore = new OrderAdapter(this);
            TutorialStore = new TutorialAdapter(this);
            IslandTutorialStore = new IslandTutorialAdapter(this);
            Reload();
        }

        /// <summary>기기 저장 경로: Application.persistentDataPath/CatMergeTown/save.json</summary>
        public static string DefaultPath =>
            System.IO.Path.Combine(Application.persistentDataPath, DefaultFolderName, DefaultFileName);

        public static GameSaveService CreateDefault() => new GameSaveService(new AtomicFileSaveStorage(DefaultPath));

        // ───────── 읽기·쓰기 ─────────

        /// <summary>저장본을 다시 읽는다 (쓰지 않은 변경은 버린다).</summary>
        public void Reload()
        {
            SaveData loaded = null;
            LoadedFromStorage = _storage.TryRead(text => TryParse(text, out loaded), out _);
            Data = LoadedFromStorage ? loaded : new SaveData();
            Normalize(Data);
            IsDirty = false;
        }

        /// <summary>저장 파일 내용 확인: JSON 이 온전하고 이 게임의 저장본이면 true.</summary>
        public static bool TryParse(string text, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            try
            {
                data = JsonUtility.FromJson<SaveData>(text);
            }
            catch (Exception) // JSON 이 깨짐 (쓰다 만 파일 등)
            {
                data = null;
            }
            if (data == null || data.magic != SaveData.MagicValue || data.version < 1) return false;
            return true;
        }

        /// <summary>
        /// 파일에 쓴다 (임시 파일 → 바꿔치기). 실패하면 IsDirty 를 유지하고 false (다음 Flush 에서 다시 쓴다).
        /// </summary>
        public bool Flush()
        {
            Data.saveSeq++;
            string json = JsonUtility.ToJson(Data);
            try
            {
                _storage.Write(json);
            }
            catch (Exception e)
            {
                Data.saveSeq--;
                IsDirty = true;
                Debug.LogError($"[CatMergeTown] 저장 실패 (이전 저장본 유지): {e.Message}");
                return false;
            }
            IsDirty = false;
            Saved?.Invoke();
            return true;
        }

        public bool FlushIfDirty() => !IsDirty || Flush();

        public void MarkDirty() => IsDirty = true;

        /// <summary>오프닝을 봤다고 기록한다 (T-023 첫 실행 기록). 이미 기록돼 있으면 false.</summary>
        public bool MarkOpeningSeen()
        {
            if (Data.openingSeen) return false;
            Data.openingSeen = true;
            IsDirty = true;
            return true;
        }

        /// <summary>저장본을 모두 지우고 새 게임 상태로 돌린다 (디버그 메뉴).</summary>
        public void DeleteAll()
        {
            _storage.Delete();
            Data = new SaveData();
            Normalize(Data);
            IsDirty = false;
        }

        private static void Normalize(SaveData d)
        {
            if (d.energy == null) d.energy = new EnergySave();
            if (d.progress == null) d.progress = new VillageProgressState();
            if (d.ads == null) d.ads = new AdDailyState();
            if (d.village == null) d.village = new VillageSaveData();
            NormalizeVillage(d.village);
            d.gold = Math.Max(0, d.gold);
            d.purchasedSlots = Math.Max(0, d.purchasedSlots);
        }

        private static void NormalizeVillage(VillageSaveData v)
        {
            if (v.villageId == null) v.villageId = "";
            if (v.cells == null) v.cells = new List<BoardCellSave>();
            if (v.generators == null) v.generators = new List<GeneratorState>();
            if (v.completedOrders == null) v.completedOrders = new List<int>();
            if (v.openOrders == null) v.openOrders = new List<int>();
            if (v.augments == null) v.augments = new VillageAugmentState();
            if (v.inventory == null) v.inventory = new List<ItemSave>();
        }

        // ───────── 마을 칸 ─────────

        /// <summary>
        /// 이 마을의 상태 칸. 다른 마을 칸이면 마을 것(주문·증강)만 새로 하고
        /// 보드·잠긴 칸·생산기·인벤토리는 그대로 이어 간다 (12-06: 보드는 게임 전체 1개).
        /// </summary>
        public VillageSaveData EnsureVillage(string villageId)
        {
            if (Data.village.villageId != villageId)
            {
                var old = Data.village;
                Data.village = new VillageSaveData
                {
                    villageId = villageId ?? "",
                    hasBoard = old.hasBoard,
                    boardWidth = old.boardWidth,
                    boardHeight = old.boardHeight,
                    cells = old.cells,
                    hasLocks = old.hasLocks,
                    lockedCells = old.lockedCells,
                    lockKeys = old.lockKeys,
                    hasZones = old.hasZones, // 12-10 구역 잠금도 보드와 함께 이어 간다
                    zoneCells = old.zoneCells,
                    hasGenerators = old.hasGenerators,
                    generators = old.generators,
                    hasInventory = old.hasInventory,
                    inventory = old.inventory,
                };
                IsDirty = true;
            }
            return Data.village;
        }

        /// <summary>게임 전체 보드 저장본이 있다 (12-06: 마을과 상관없이 이어진다).</summary>
        public bool HasBoard => Data.village != null && Data.village.hasBoard;

        /// <summary>이 마을의 저장 칸 (없으면 null).</summary>
        public VillageSaveData GetVillage(string villageId) =>
            !string.IsNullOrEmpty(villageId) && Data.village.villageId == villageId ? Data.village : null;

        /// <summary>
        /// 마을 데이터 삭제 (M6 처리 순서 4): 주문·복구율·증강·리롤·후보.
        /// 12-06: 보드·잠긴 칸·생산기·인벤토리는 게임 전체 것이라 지우지 않는다 (다음 마을로 이어진다).
        /// </summary>
        public void ClearVillage(string villageId)
        {
            if (!Data.HasVillage || Data.village.villageId != villageId) return;
            EnsureVillage("");
            IsDirty = true;
        }

        /// <summary>복구율 기록 (M6). 값이 바뀌었을 때만 변경으로 친다.</summary>
        public void SetRestorePct(string villageId, int pct)
        {
            var v = GetVillage(villageId);
            if (v == null || v.restorePct == pct) return;
            v.restorePct = pct;
            IsDirty = true;
        }

        // ───────── 보드 ─────────

        public static List<BoardCellSave> CaptureBoard(BoardModel board)
        {
            var list = new List<BoardCellSave>();
            if (board == null) return list;
            foreach (var pair in board.Pieces())
            {
                var p = pair.Value;
                list.Add(new BoardCellSave
                {
                    x = pair.Key.x,
                    y = pair.Key.y,
                    isGenerator = p.IsGenerator,
                    isFragment = p.IsFragment,
                    genId = p.IsGenerator ? p.GenId : "",
                    chainId = p.IsItem ? p.Item.ChainId : "",
                    tier = p.IsItem ? p.Item.Tier : 0,
                    usesLeft = p.IsTempGenerator ? p.UsesLeft : 0,
                    bubbleExpireAt = p.IsBubble ? p.BubbleExpireAt : 0d,
                });
            }
            return list;
        }

        public void SaveBoard(string villageId, BoardModel board)
        {
            if (board == null || string.IsNullOrEmpty(villageId)) return;
            var v = EnsureVillage(villageId);
            v.hasBoard = true;
            v.boardWidth = board.Width;
            v.boardHeight = board.Height;
            v.cells = CaptureBoard(board);
            v.hasLocks = true;
            v.lockedCells = new List<int>();
            foreach (var c in board.LockedCells()) v.lockedCells.Add(c.y * board.Width + c.x);
            v.lockKeys = new List<string>();
            foreach (var kv in board.SealedCells()) v.lockKeys.Add($"{kv.Key.y * board.Width + kv.Key.x}={kv.Value.ChainId}:{kv.Value.Tier}");
            v.thickFogCells = new List<int>();
            foreach (var c in board.ThickFogCells()) v.thickFogCells.Add(c.y * board.Width + c.x);
            v.hasZones = true;
            v.zoneCells = new List<string>();
            foreach (var kv in board.ZoneCells()) v.zoneCells.Add($"{kv.Key.y * board.Width + kv.Key.x}={kv.Value}");
            v.fogItems = new List<string>();
            foreach (var h in board.HiddenCells())
                v.fogItems.Add($"{h.cell.y * board.Width + h.cell.x}={h.item.ChainId}:{h.item.Tier}{(h.sealedOnReveal ? "*" : "")}");
            IsDirty = true;
        }

        /// <summary>
        /// 저장된 보드로 모델을 만든다. 저장본이 없으면 null.
        /// 크기는 지금 GameConfig(board_w × board_h) 를 따른다 — 데이터에 없는 조각·겹친 칸은 건너뛴다.
        /// 보드가 줄어 보드 밖이 된 조각은 가장 가까운 빈칸에 놓는다 (빈칸이 없으면 건너뛴다).
        /// </summary>
        public BoardModel RestoreBoard(GameDatabase db, string villageId = null, List<DataIssue> issues = null)
        {
            var v = Data.village; // 12-06: 보드는 게임 전체 1개 — 어느 마을에서 저장했든 이어 쓴다
            if (db == null || v == null || !v.hasBoard) return null;
            var size = db.BoardSize;
            if (size.x <= 0 || size.y <= 0) return null;
            var board = new BoardModel(size) { MergeRules = new MergeRules(db) };
            var outside = new List<(Vector2Int cell, BoardPiece piece)>();
            foreach (var c in v.cells)
            {
                var cell = new Vector2Int(c.x, c.y);
                BoardPiece piece = null;
                if (c.isGenerator)
                {
                    if (db.GetGenerator(c.genId) != null)
                        piece = c.isFragment ? BoardPiece.CreateGeneratorFragment(c.genId) : BoardPiece.CreateGenerator(c.genId);
                    else if (c.usesLeft > 0 && (EnergyChests.Is(c.genId) || db.Extras?.GetTempGenerator(c.genId) != null))
                        piece = BoardPiece.CreateTempGenerator(c.genId, c.usesLeft); // 12-03 소멸형 생산기
                }
                else
                {
                    var item = new ItemRef(c.chainId, c.tier);
                    if (db.HasItem(item) || BoardRewards.IsReward(item)) // 12-10 코인·에너지 수집 조각
                        piece = c.bubbleExpireAt > 0d ? BoardPiece.CreateBubble(item, c.bubbleExpireAt) : BoardPiece.CreateItem(item);
                }
                if (piece != null && !board.InBounds(cell))
                {
                    // 보드 크기가 줄어든 저장본 (예: 예전 7×9 → 7×7): 버리지 않고 밖으로 나간 칸은 뒤에서 가장 가까운 빈칸에 놓는다.
                    outside.Add((cell, piece));
                    continue;
                }
                if (piece == null || !board.TryPlace(piece, cell))
                    Report(issues, $"저장된 보드 칸 ({c.x},{c.y}) {(c.isGenerator ? c.genId : c.chainId + ":" + c.tier)} 를 복원하지 못해 건너뛴다");
            }
            foreach (var (cell, piece) in outside)
            {
                var near = new Vector2Int(Mathf.Clamp(cell.x, 0, size.x - 1), Mathf.Clamp(cell.y, 0, size.y - 1));
                if (!board.TryFindNearestEmpty(near, out var empty) || !board.TryPlace(piece, empty))
                    Report(issues, $"저장된 보드 칸 ({cell.x},{cell.y}) 이 지금 보드({size.x}×{size.y}) 밖이고 빈칸이 없어 건너뛴다");
            }
            if (v.hasLocks && v.lockedCells != null && v.boardWidth == size.x && v.boardHeight == size.y)
            {
                foreach (int i in v.lockedCells)
                    board.Lock(new Vector2Int(i % size.x, i / size.x)); // 조각이 있는 칸은 잠그지 않는다
                if (v.lockKeys != null)
                    foreach (var s in v.lockKeys)
                    {
                        int eq = s != null ? s.IndexOf('=') : -1;
                        if (eq <= 0 || !int.TryParse(s.Substring(0, eq), out int i) || !ItemRef.TryParse(s.Substring(eq + 1), out var key)) continue;
                        var cell = new Vector2Int(i % size.x, i / size.x);
                        if (board.IsLocked(cell) && db.HasItem(key)) board.Seal(cell, key);
                    }
                if (v.fogItems != null)
                    foreach (var s in v.fogItems)
                    {
                        int eq = s != null ? s.IndexOf('=') : -1;
                        if (eq <= 0 || !int.TryParse(s.Substring(0, eq), out int i)) continue;
                        string body = s.Substring(eq + 1);
                        bool sealedOnReveal = body.EndsWith("*");
                        if (sealedOnReveal) body = body.Substring(0, body.Length - 1);
                        if (!ItemRef.TryParse(body, out var item) || !(db.HasItem(item) || BoardRewards.IsReward(item))) continue;
                        var cell = new Vector2Int(i % size.x, i / size.x);
                        if (board.IsLocked(cell)) board.Hide(cell, item, sealedOnReveal);
                    }
                if (v.thickFogCells != null)
                    foreach (int i in v.thickFogCells)
                    {
                        var cell = new Vector2Int(i % size.x, i / size.x);
                        if (board.IsLocked(cell)) board.LockThick(cell);
                    }
                // 12-10 구역 잠금: 저장된 구역 칸, 구역이 생기기 전 저장본이면 아직 잠긴 구석 안개 칸을 구역으로 바꾼다
                if (v.hasZones && v.zoneCells != null)
                {
                    foreach (var s in v.zoneCells)
                    {
                        int eq = s != null ? s.IndexOf('=') : -1;
                        if (eq <= 0 || !int.TryParse(s.Substring(0, eq), out int i)) continue;
                        var cell = new Vector2Int(i % size.x, i / size.x);
                        if (board.IsLocked(cell)) board.LockZone(cell, s.Substring(eq + 1));
                    }
                }
                else BoardZones.MigrateLegacyFog(db, board);
            }
            return board;
        }

        private BoardModel _boundBoard;
        private string _boundBoardVillage;

        /// <summary>
        /// 보드가 바뀔 때마다(생산·머지·이동·납품·인벤토리 이동) 보드 칸을 저장한다.
        /// 12-06: 보드는 게임 전체 1개라 완료한 마을에서도 저장한다 (skipVillage 는 옛 호출 호환용, 쓰지 않는다).
        /// </summary>
        public void BindBoard(BoardModel board, string villageId, Func<string, bool> skipVillage = null)
        {
            UnbindBoard();
            if (board == null || string.IsNullOrEmpty(villageId)) return;
            _boundBoard = board;
            _boundBoardVillage = villageId;
            _boundBoard.Changed += OnBoundBoardChanged;
            OnBoundBoardChanged();
        }

        public void UnbindBoard()
        {
            if (_boundBoard != null) _boundBoard.Changed -= OnBoundBoardChanged;
            _boundBoard = null;
            _boundBoardVillage = null;
        }

        private void OnBoundBoardChanged()
        {
            if (_boundBoard == null) return;
            SaveBoard(_boundBoardVillage, _boundBoard); // 12-06: 완료한 마을에서도 보드는 저장한다 (다음 마을로 이어진다)
        }

        // ───────── 골드 ─────────

        private GoldWallet _boundGold;

        /// <summary>저장된 골드로 지갑을 만들고, 바뀔 때마다 저장한다.</summary>
        public GoldWallet CreateGoldWallet()
        {
            var wallet = new GoldWallet(Data.gold);
            BindGold(wallet);
            return wallet;
        }

        public void BindGold(GoldWallet wallet)
        {
            if (_boundGold != null) _boundGold.Changed -= OnGoldChanged;
            _boundGold = wallet;
            if (_boundGold != null) _boundGold.Changed += OnGoldChanged;
        }

        private void OnGoldChanged(int amount)
        {
            Data.gold = Math.Max(0, amount);
            IsDirty = true;
        }

        // ───────── 마을 인벤토리 ─────────

        private VillageInventory _boundInventory;
        private string _boundInventoryVillage;

        /// <summary>
        /// 저장된 구매 슬롯 수와 (이 마을의) 내용물을 인벤토리에 넣고, 바뀔 때마다 저장한다.
        /// 인벤토리는 비어 있어야 한다 (새 마을 연결 직후).
        /// </summary>
        public void BindInventory(VillageInventory inventory, string villageId, GameDatabase db)
        {
            UnbindInventory();
            if (inventory == null || string.IsNullOrEmpty(villageId)) return;
            inventory.SetPurchasedSlots(Data.purchasedSlots);
            var v = Data.village; // 12-06: 인벤토리는 게임 전체 것 (마을과 상관없이 이어진다)
            if (v != null && v.hasInventory && inventory.Count == 0)
            {
                foreach (var it in v.inventory)
                {
                    var item = new ItemRef(it.chainId, it.tier);
                    if (db != null && !db.HasItem(item) && !BoardRewards.IsReward(item)) continue;
                    if (inventory.TryAdd(BoardPiece.CreateItem(item)) != InventoryAddResult.Added) break;
                }
            }
            _boundInventory = inventory;
            _boundInventoryVillage = villageId;
            _boundInventory.Changed += OnInventoryChanged;
            OnInventoryChanged();
        }

        public void UnbindInventory()
        {
            if (_boundInventory != null) _boundInventory.Changed -= OnInventoryChanged;
            _boundInventory = null;
            _boundInventoryVillage = null;
        }

        private void OnInventoryChanged()
        {
            if (_boundInventory == null) return;
            Data.purchasedSlots = _boundInventory.PurchasedSlots;
            var v = EnsureVillage(_boundInventoryVillage);
            v.hasInventory = true;
            v.inventory = _boundInventory.Items
                .Where(p => p != null && p.IsItem)
                .Select(p => new ItemSave { chainId = p.Item.ChainId, tier = p.Item.Tier })
                .ToList();
            IsDirty = true;
        }

        private static void Report(List<DataIssue> issues, string message)
        {
            if (issues != null) issues.Add(new DataIssue(IssueSeverity.Warning, "save", 0, "board", message));
            else Debug.LogWarning("[CatMergeTown] " + message);
        }

        // ───────── 저장소 어댑터 (기존 시스템 → 저장 파일 칸) ─────────

        private sealed class TutorialAdapter : ITutorialProgressStore
        {
            private readonly GameSaveService _s;
            public TutorialAdapter(GameSaveService s) => _s = s;

            public int LoadStep() => _s.Data.tutorialStep;

            public void SaveStep(int step)
            {
                if (_s.Data.tutorialStep == step) return;
                _s.Data.tutorialStep = step;
                _s.IsDirty = true;
            }
        }

        private sealed class IslandTutorialAdapter : ITutorialProgressStore
        {
            private readonly GameSaveService _s;
            public IslandTutorialAdapter(GameSaveService s) => _s = s;

            public int LoadStep() => _s.Data.islandTutorialStep;

            public void SaveStep(int step)
            {
                if (_s.Data.islandTutorialStep == step) return;
                _s.Data.islandTutorialStep = step;
                _s.IsDirty = true;
            }
        }

        private sealed class EnergyAdapter : IEnergyStateStore
        {
            private readonly GameSaveService _s;
            public EnergyAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(out EnergyState state)
            {
                state = default;
                if (!_s.Data.hasEnergy) return false;
                state.energy = _s.Data.energy.energy;
                state.regenProgressSec = _s.Data.energy.regenProgressSec;
                state.lastUpdateGameSeconds = _s.Data.energy.lastUpdateGameSeconds;
                return true;
            }

            public void Save(EnergyState state)
            {
                _s.Data.hasEnergy = true;
                _s.Data.energy = new EnergySave
                {
                    energy = state.energy,
                    regenProgressSec = state.regenProgressSec,
                    lastUpdateGameSeconds = state.lastUpdateGameSeconds,
                };
                _s.IsDirty = true;
            }

            public void Clear()
            {
                _s.Data.hasEnergy = false;
                _s.Data.energy = new EnergySave();
                _s.IsDirty = true;
            }
        }

        private sealed class ProgressAdapter : IVillageProgressStore
        {
            private readonly GameSaveService _s;
            public ProgressAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(out VillageProgressState state)
            {
                state = _s.Data.hasProgress ? _s.Data.progress.Clone() : null;
                return state != null;
            }

            public void Save(VillageProgressState state)
            {
                if (state == null) return;
                _s.Data.hasProgress = true;
                _s.Data.progress = state.Clone();
                _s.IsDirty = true;
            }

            public void Clear()
            {
                _s.Data.hasProgress = false;
                _s.Data.progress = new VillageProgressState();
                _s.IsDirty = true;
            }
        }

        private sealed class AdAdapter : IAdDailyStore
        {
            private readonly GameSaveService _s;
            public AdAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(out AdDailyState state)
            {
                state = null;
                if (!_s.Data.hasAds) return false;
                var a = _s.Data.ads;
                state = new AdDailyState
                {
                    date = a.date ?? "",
                    energyRefill = a.energyRefill,
                    cooldownReset = a.cooldownReset,
                    doubleReward = a.doubleReward,
                };
                return true;
            }

            public void Save(AdDailyState state)
            {
                if (state == null) return;
                _s.Data.hasAds = true;
                _s.Data.ads = new AdDailyState
                {
                    date = state.date ?? "",
                    energyRefill = state.energyRefill,
                    cooldownReset = state.cooldownReset,
                    doubleReward = state.doubleReward,
                };
                _s.IsDirty = true;
            }

            public void Clear()
            {
                _s.Data.hasAds = false;
                _s.Data.ads = new AdDailyState();
                _s.IsDirty = true;
            }
        }

        private sealed class GeneratorAdapter : IGeneratorStateStore
        {
            private readonly GameSaveService _s;
            public GeneratorAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(string villageId, out List<GeneratorState> states)
            {
                states = null;
                var v = _s.Data.village; // 12-06: 생산기는 게임 전체 보드 것
                if (v == null || !v.hasGenerators) return false;
                states = new List<GeneratorState>(v.generators);
                return true;
            }

            public void Save(string villageId, List<GeneratorState> states)
            {
                var v = _s.Data.village;
                v.hasGenerators = true;
                v.generators = new List<GeneratorState>(states ?? new List<GeneratorState>());
                _s.IsDirty = true;
            }

            public void Clear(string villageId)
            {
                var v = _s.Data.village;
                if (v == null) return;
                v.hasGenerators = false;
                v.generators = new List<GeneratorState>();
                _s.IsDirty = true;
            }
        }

        private sealed class AugmentAdapter : IAugmentStateStore
        {
            private readonly GameSaveService _s;
            public AugmentAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(string villageId, out VillageAugmentState state)
            {
                state = null;
                if (villageId == AugmentService.CollectionKey)
                {
                    if (!_s.Data.hasAugmentCollection || _s.Data.augmentCollection == null) return false;
                    state = _s.Data.augmentCollection.Clone();
                    return true;
                }
                var v = _s.GetVillage(villageId);
                if (v == null || !v.hasAugments) return false;
                state = v.augments.Clone();
                return true;
            }

            public void Save(VillageAugmentState state)
            {
                if (state == null || string.IsNullOrEmpty(state.villageId)) return;
                if (state.villageId == AugmentService.CollectionKey)
                {
                    _s.Data.hasAugmentCollection = true;
                    _s.Data.augmentCollection = state.Clone();
                    _s.IsDirty = true;
                    return;
                }
                var v = _s.EnsureVillage(state.villageId);
                v.hasAugments = true;
                v.augments = state.Clone();
                _s.IsDirty = true;
            }

            public void Clear(string villageId)
            {
                if (villageId == AugmentService.CollectionKey)
                {
                    _s.Data.hasAugmentCollection = false;
                    _s.Data.augmentCollection = new VillageAugmentState();
                    _s.IsDirty = true;
                    return;
                }
                var v = _s.GetVillage(villageId);
                if (v == null) return;
                v.hasAugments = false;
                v.augments = new VillageAugmentState();
                _s.IsDirty = true;
            }
        }

        private sealed class OrderAdapter : IOrderProgressStore, IRandomOrderStore
        {
            public bool TryLoadRandom(string villageId, out RandomOrderSave save)
            {
                save = null;
                var v = _s.GetVillage(villageId);
                if (v == null || !v.hasOrders || v.randomOrders == null) return false;
                save = JsonUtility.FromJson<RandomOrderSave>(JsonUtility.ToJson(v.randomOrders));
                return true;
            }

            public void SaveRandom(string villageId, RandomOrderSave save)
            {
                if (string.IsNullOrEmpty(villageId)) return;
                var v = _s.EnsureVillage(villageId);
                v.randomOrders = JsonUtility.FromJson<RandomOrderSave>(JsonUtility.ToJson(save ?? new RandomOrderSave()));
                _s.IsDirty = true;
            }

            private readonly GameSaveService _s;
            public OrderAdapter(GameSaveService s) => _s = s;

            public bool TryLoad(string villageId, out List<int> completed, out List<int> open)
            {
                completed = null;
                open = null;
                var v = _s.GetVillage(villageId);
                if (v == null || !v.hasOrders) return false;
                completed = new List<int>(v.completedOrders);
                open = new List<int>(v.openOrders);
                return true;
            }

            public void Save(string villageId, List<int> completed, List<int> open)
            {
                if (string.IsNullOrEmpty(villageId)) return;
                var v = _s.EnsureVillage(villageId);
                v.hasOrders = true;
                v.completedOrders = new List<int>(completed ?? new List<int>());
                v.openOrders = new List<int>(open ?? new List<int>());
                _s.IsDirty = true;
            }

            public void Clear(string villageId)
            {
                var v = _s.GetVillage(villageId);
                if (v == null) return;
                v.hasOrders = false;
                v.completedOrders = new List<int>();
                v.openOrders = new List<int>();
                v.randomOrders = new RandomOrderSave();
                _s.IsDirty = true;
            }
        }
    }
}
