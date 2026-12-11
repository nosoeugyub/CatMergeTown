using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using UnityEngine;

namespace CatMergeTown.Extras
{
    /// <summary>마을별 미션 진행·소멸형 생산기 드롭 수 (12-03). 버블·소멸형 생산기 조각 자체는 보드 저장에 들어간다.</summary>
    [Serializable]
    public sealed class LevelExtrasState
    {
        /// <summary>다음(또는 진행 중) 미션 순번 (0부터, missions 의 mission_no 순).</summary>
        public int missionIndex;

        public int missionProgress;
        public List<string> dropIds = new List<string>();
        public List<int> dropCounts = new List<int>();

        public int GetDrops(string id)
        {
            int i = dropIds.IndexOf(id);
            return i >= 0 && i < dropCounts.Count ? dropCounts[i] : 0;
        }

        public void AddDrop(string id)
        {
            int i = dropIds.IndexOf(id);
            if (i < 0) { dropIds.Add(id); dropCounts.Add(1); }
            else dropCounts[i]++;
        }
    }

    public interface ILevelExtrasStateStore
    {
        bool TryLoad(string villageId, out LevelExtrasState state);
        void Save(string villageId, LevelExtrasState state);
        void Clear(string villageId);
    }

    public sealed class MemoryLevelExtrasStateStore : ILevelExtrasStateStore
    {
        private readonly Dictionary<string, string> _json = new Dictionary<string, string>();

        public bool TryLoad(string villageId, out LevelExtrasState state)
        {
            state = null;
            if (villageId == null || !_json.TryGetValue(villageId, out var json)) return false;
            state = JsonUtility.FromJson<LevelExtrasState>(json);
            return state != null;
        }

        public void Save(string villageId, LevelExtrasState state)
        {
            if (villageId != null && state != null) _json[villageId] = JsonUtility.ToJson(state);
        }

        public void Clear(string villageId)
        {
            if (villageId != null) _json.Remove(villageId);
        }
    }

    public sealed class PlayerPrefsLevelExtrasStateStore : ILevelExtrasStateStore
    {
        public static string Key(string villageId) => "cmt.extras." + villageId;

        public bool TryLoad(string villageId, out LevelExtrasState state)
        {
            state = null;
            if (string.IsNullOrEmpty(villageId) || !PlayerPrefs.HasKey(Key(villageId))) return false;
            try { state = JsonUtility.FromJson<LevelExtrasState>(PlayerPrefs.GetString(Key(villageId))); }
            catch (Exception e) { Debug.LogWarning($"[CatMergeTown] 미션 저장본을 읽지 못했다: {e.Message}"); }
            return state != null;
        }

        public void Save(string villageId, LevelExtrasState state)
        {
            if (string.IsNullOrEmpty(villageId) || state == null) return;
            PlayerPrefs.SetString(Key(villageId), JsonUtility.ToJson(state));
        }

        public void Clear(string villageId)
        {
            if (!string.IsNullOrEmpty(villageId)) PlayerPrefs.DeleteKey(Key(villageId));
        }
    }

    /// <summary>
    /// 레벨 부가 요소의 보드 동작 (12-03, 기획서 §레벨 부가 요소). 순수 C# — EditMode 테스트로 확인한다.
    /// - 미션: 한 번에 하나, mission_no 순. after_order 주문을 납품했으면(0 = 입장) 열린다.
    ///   produce = 그 생산기 생산 수, make = 그 아이템이 생산·머지로 생긴 수, merge = 그 체인 머지 수. 달성하면 골드·에너지 즉시 지급.
    /// - 버블: 머지 결과가 기준 단계 이상이면 확률로 같은 아이템이 버블로 하나 더 생긴다 (가까운 빈칸, 없으면 안 생김).
    ///   골드(pop_gold)로 터뜨리면 일반 아이템, life_sec 이 지나면 사라지고 expire_gold 를 준다. 버블은 머지·납품·인벤토리 불가.
    /// - 소멸형 생산기: drop_from 아이템이 머지로 생길 때 확률로 가까운 빈칸에 생긴다 (마을당 max_per_village 개).
    ///   누르면 에너지 없이 output_tier 아이템 1개, summons 번 누르면 사라진다.
    /// 기준 주문은 "그 번호 주문을 납품했는가"로 본다 (0 = 처음부터).
    /// </summary>
    public sealed class LevelExtrasService : IDisposable
    {
        public const string BoardFullMessage = "보드가 가득 찼어요";

        private readonly GameDatabase _db;
        private readonly LevelExtras _x;
        private readonly BoardModel _board;
        private readonly OrderService _orders;
        private readonly GoldWallet _gold;
        private readonly EnergyService _energy;
        private readonly Func<double> _now;
        private readonly ILevelExtrasStateStore _store;
        private readonly List<MissionRow> _missions;
        private readonly LevelExtrasState _state;

        public string VillageId { get; }

        public IRandomSource Random { get; set; } = new SeededRandom();

        /// <summary>테이블이 연결돼 있고 이 마을에 뭔가 있다.</summary>
        public bool HasContent => _x != null && (_missions.Count > 0 || _x.GetBubbleRules(VillageId).Any() || _x.GetTempGenerators(VillageId).Count > 0);

        public event Action MissionChanged;
        public event Action<MissionRow> MissionCompleted;
        public event Action<Vector2Int, BoardPiece> BubbleSpawned;
        /// <summary>방울이 시간이 다 돼 터졌다 (칸, 아이템, 받은 골드).</summary>
        public event Action<Vector2Int, ItemRef, int> BubbleExpired;
        public event Action<Vector2Int, BoardPiece> BubblePopped;
        public event Action<Vector2Int, BoardPiece, TempGeneratorRow> TempGeneratorDropped;
        public event Action<string> BoardFull;

        public LevelExtrasService(GameDatabase db, string villageId, BoardModel board, OrderService orders, GoldWallet gold,
            EnergyService energy, Func<double> now, ILevelExtrasStateStore store = null)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _orders = orders;
            _gold = gold;
            _energy = energy;
            _now = now ?? (() => 0d);
            _store = store ?? new MemoryLevelExtrasStateStore();
            VillageId = villageId;
            _x = db.Extras;
            if (db.Config != null) Diamonds.StartAmount = db.Config.diamondStart;
            _missions = _x != null ? _x.GetMissions(villageId) : new List<MissionRow>();
            _state = _store.TryLoad(villageId, out var saved) && saved != null ? saved : new LevelExtrasState();
            if (_state.dropIds == null) _state.dropIds = new List<string>();
            if (_state.dropCounts == null) _state.dropCounts = new List<int>();

            _board.Merged += OnMerged;
            if (_orders != null) _orders.OrderCompleted += OnOrderCompleted;
        }

        public void Dispose()
        {
            _board.Merged -= OnMerged;
            if (_orders != null) _orders.OrderCompleted -= OnOrderCompleted;
        }

        public void ClearSaved() => _store.Clear(VillageId);

        private bool Reached(int orderNo) =>
            orderNo <= 0 || (_orders != null && _orders.Progress.CompletedOrderNos.Contains(orderNo));

        private void Save() => _store.Save(VillageId, _state);

        // ───────── 미션 ─────────

        public IReadOnlyList<MissionRow> Missions => _missions;

        /// <summary>지금 진행 중인 미션 (아직 안 열렸거나 다 끝났으면 null).</summary>
        public MissionRow CurrentMission =>
            _state.missionIndex < _missions.Count && Reached(_missions[_state.missionIndex].AfterOrder) ? _missions[_state.missionIndex] : null;

        public int MissionProgress => CurrentMission != null ? Math.Min(_state.missionProgress, CurrentMission.Count) : 0;

        public int CompletedMissionCount => Math.Min(_state.missionIndex, _missions.Count);

        public bool AllMissionsDone => _state.missionIndex >= _missions.Count;

        private void OnOrderCompleted(OrderCompletedEvent e) => MissionChanged?.Invoke(); // 다음 미션이 열렸을 수 있다

        private void AddMissionProgress(MissionGoal goal, Func<MissionRow, bool> matches, int amount = 1)
        {
            var m = CurrentMission;
            if (m == null || m.Goal != goal || !matches(m)) return;
            _state.missionProgress += amount;
            if (_state.missionProgress >= m.Count)
            {
                if (m.RewardGold > 0) _gold?.Add(m.RewardGold);
                if (m.RewardEnergy > 0) _energy?.Grant(m.RewardEnergy);
                Diamonds.Add(MissionDiamonds);
                _state.missionIndex++;
                _state.missionProgress = 0;
                Save();
                MissionCompleted?.Invoke(m);
            }
            else Save();
            MissionChanged?.Invoke();
        }

        /// <summary>생산기가 아이템을 냈다 (GeneratorService.Produced 에서 부른다).</summary>
        public void OnProduced(string genId, ItemRef item)
        {
            AddMissionProgress(MissionGoal.Produce, m => m.Target == genId);
            CountMade(item);
        }

        private void CountMade(ItemRef item) =>
            AddMissionProgress(MissionGoal.Make, m => ItemRef.TryParse(m.Target, out var t) && t.Equals(item));

        // ───────── 머지 → 버블·소멸형 생산기 ─────────

        private void OnMerged(MergeEvent e)
        {
            if (e.IsAssembly) return; // 12-10 생산기 조각 조립은 아이템 머지가 아니다
            if (CatMergeTown.Board.BoardRewards.IsReward(e.Result.Item)) return; // 12-11 코인·에너지 조각 머지는 미션·버블에 안 센다
            var result = e.Result.Item;
            AddMissionProgress(MissionGoal.Merge, m => m.Target == e.Source.ChainId);
            CountMade(result);
            if (e.IsCross) return; // 이종머지 특제품은 버블·소멸형 생산기를 부르지 않는다 (12-09)
            TrySpawnBubble(e.Cell, result);
            TryDropTempGenerator(e.Cell, result);
        }

        /// <summary>지금 쓰는 버블 규칙 (납품한 주문 중 from_order 가 가장 큰 줄). 없으면 null.</summary>
        public BubbleRuleRow CurrentBubbleRule =>
            _x?.GetBubbleRules(VillageId).Where(b => Reached(b.FromOrder)).OrderByDescending(b => b.FromOrder).FirstOrDefault();

        private void TrySpawnBubble(Vector2Int near, ItemRef item)
        {
            var rule = CurrentBubbleRule;
            if (rule == null || item.Tier < rule.MinTier) return;
            if (!Random.RollPercent(rule.ChancePct)) return;
            if (!_board.TryFindNearestEmpty(near, out var cell)) return; // 빈칸이 없으면 버블도 없다
            var bubble = BoardPiece.CreateBubble(item, _now() + Math.Max(1, rule.LifeSec));
            if (_board.TryPlace(bubble, cell)) BubbleSpawned?.Invoke(cell, bubble);
        }

        private void TryDropTempGenerator(Vector2Int near, ItemRef item)
        {
            if (_x == null) return;
            foreach (var t in _x.GetTempGenerators(VillageId))
            {
                if (!t.DropFrom.Equals(item) || !Reached(t.FromOrder) || _state.GetDrops(t.TempGenId) >= t.MaxPerVillage) continue;
                if (!Random.RollPercent(t.DropChancePct)) continue;
                if (!_board.TryFindNearestEmpty(near, out var cell)) { BoardFull?.Invoke(BoardFullMessage); return; }
                var piece = BoardPiece.CreateTempGenerator(t.TempGenId, Math.Max(1, t.Summons));
                if (!_board.TryPlace(piece, cell)) continue;
                _state.AddDrop(t.TempGenId);
                Save();
                TempGeneratorDropped?.Invoke(cell, piece, t);
                return; // 머지 1번에 1개만
            }
        }

        public int GetTempGeneratorDrops(string tempGenId) => _state.GetDrops(tempGenId);

        // ───────── 버블 ─────────

        /// <summary>미션 1개 완료 다이아 (GameConfig.diamondPerMission).</summary>
        public int MissionDiamonds => _db.Config != null ? _db.Config.diamondPerMission : 1;

        /// <summary>
        /// 방울을 바로 꺼내는 다이아 (12-04 T-109): 3단계 이하 3 · 4단계 5 · 5단계 이상 8 (GameConfig).
        /// 가십하버도 아이템마다 값이 다르다 (예: 4·8 보석).
        /// </summary>
        public int BubbleDiamondCost(BoardPiece bubble)
        {
            if (bubble == null || !bubble.IsBubble) return 0;
            var c = _db.Config;
            int tier = bubble.Item.Tier;
            if (tier <= 3) return c != null ? c.bubbleDiamondTier3 : 3;
            if (tier == 4) return c != null ? c.bubbleDiamondTier4 : 5;
            return c != null ? c.bubbleDiamondTier5 : 8;
        }

        /// <summary>방울이 아직 보드에 있다 (터지거나 꺼내지 않았다).</summary>
        public bool IsBubbleOnBoard(BoardPiece bubble) => bubble != null && bubble.IsBubble && _board.TryFind(bubble, out _);

        /// <summary>다이아로 방울을 꺼낸다 → 같은 칸에 일반 아이템. 다이아가 모자라면 아무것도 쓰지 않고 false.</summary>
        public bool TryPopBubble(BoardPiece bubble)
        {
            if (!IsBubbleOnBoard(bubble)) return false;
            if (!Diamonds.TrySpend(BubbleDiamondCost(bubble))) return false;
            return Unwrap(bubble);
        }

        /// <summary>광고를 끝까지 본 보상으로 방울을 꺼낸다 (다이아 없음).</summary>
        public bool PopBubbleFree(BoardPiece bubble) => IsBubbleOnBoard(bubble) && Unwrap(bubble);

        private bool Unwrap(BoardPiece bubble)
        {
            if (!_board.TryFind(bubble, out var cell)) return false;
            var item = BoardPiece.CreateItem(bubble.Item);
            _board.Remove(cell);
            _board.TryPlace(item, cell);
            BubblePopped?.Invoke(cell, item);
            return true;
        }

        /// <summary>시간이 지난 버블을 지우고 골드를 준다. 매 프레임(또는 자주) 부른다. 지운 수.</summary>
        public int Tick()
        {
            double now = _now();
            var expired = _board.Pieces().Where(p => p.Value.IsBubble && p.Value.BubbleExpireAt <= now).ToList();
            if (expired.Count == 0) return 0;
            int gold = CurrentBubbleRule?.ExpireGold ?? 0;
            foreach (var pair in expired)
            {
                _board.Remove(pair.Key);
                if (gold > 0) _gold?.Add(gold);
                BubbleExpired?.Invoke(pair.Key, pair.Value.Item, gold);
            }
            return expired.Count;
        }

        // ───────── 소멸형 생산기 ─────────

        public TempGeneratorRow GetTempGenerator(BoardPiece piece) =>
            piece != null && piece.IsTempGenerator ? (EnergyChests.Get(piece.GenId) ?? _x?.GetTempGenerator(piece.GenId)) : null;

        /// <summary>소멸형 생산기를 눌렀다 → 아이템 1개 (에너지 없음). 마지막 1번이면 생산기가 사라진다.</summary>
        public bool TapTempGenerator(BoardPiece piece)
        {
            var row = GetTempGenerator(piece);
            if (row == null || !_board.TryFind(piece, out var genCell)) return false;
            if (!_board.TryFindNearestEmpty(genCell, out var cell)) { BoardFull?.Invoke(BoardFullMessage); return false; }
            var item = new ItemRef(row.ChainId, row.OutputTier);
            piece.UsesLeft--;
            if (piece.UsesLeft <= 0) _board.Remove(genCell);
            _board.TryPlace(BoardPiece.CreateItem(item), cell);
            CountMade(item);
            return true;
        }
    }
}
