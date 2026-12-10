using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using UnityEngine;

namespace CatMergeTown.Generators
{
    /// <summary>생산기 탭 결과 (M3).</summary>
    public enum ProduceResult
    {
        /// <summary>에너지 1·생산량 1 을 쓰고 가장 가까운 빈칸에 1단계 아이템 1개를 냈다.</summary>
        Produced,

        /// <summary>보드에 빈칸이 없다. 에너지·생산량 차감 없음 → "보드가 가득 찼어요".</summary>
        BoardFull,

        /// <summary>에너지가 모자란다. 생산량 차감 없음.</summary>
        NoEnergy,

        /// <summary>쿨타임 중. 남은 시간과 광고 버튼(M8)을 보여준다.</summary>
        Cooldown,

        /// <summary>아직 해금되지 않은 생산기 (orders.csv unlock_gen 주문 미완료).</summary>
        Locked,

        /// <summary>생산기가 아니거나 데이터에 없는 생산기.</summary>
        Invalid,
    }

    /// <summary>쿨타임 중 탭 정보 — UI 가 남은 시간과 광고 버튼을 띄운다.</summary>
    public readonly struct GeneratorCooldownInfo
    {
        public readonly string GenId;

        /// <summary>쿨타임 남은 시간 (게임 초 = GameTime 기준).</summary>
        public readonly double RemainingSec;

        /// <summary>광고(쿨타임 초기화) 버튼을 보여줄지 (항상 true). 하루 횟수 제한(M8)에 따른 비활성은 BoardGeneratorController.CooldownAdAvailable 이 정한다.</summary>
        public readonly bool ShowAdButton;

        public GeneratorCooldownInfo(string genId, double remainingSec, bool showAdButton)
        {
            GenId = genId;
            RemainingSec = remainingSec;
            ShowAdButton = showAdButton;
        }
    }

    /// <summary>
    /// 생산기 충전량·쿨타임 보정 (M7 속도 증강 capacity_up·cooldown_down). 증강 서비스가 구현한다.
    /// </summary>
    public interface IGeneratorModifiers
    {
        /// <summary>보정한 충전량. baseCapacity = generators.csv capacity.</summary>
        int ModifyCapacity(string genId, int baseCapacity);

        /// <summary>보정한 쿨타임(게임 초). baseSec = generators.csv cooldown_sec.</summary>
        double ModifyCooldownSec(string genId, double baseSec);
    }

    /// <summary>
    /// 생산 결과 보정 (M7 효율 증강 bonus_output·extra_recipe). 증강 서비스가 구현한다.
    /// GeneratorService.Modifiers 가 이 인터페이스도 구현하면 자동으로 쓴다.
    /// </summary>
    public interface IGeneratorOutputModifiers
    {
        /// <summary>한 단계 높은 아이템(2단계)이 나올 확률(%) — 생산기별 합, 상한 적용 후.</summary>
        float GetBonusOutputPct(string genId);

        /// <summary>보조 레시피 체인 (생산기 자기 체인 제외, 상한 cap_extra_recipe 이하).</summary>
        IReadOnlyList<string> GetExtraRecipeChains(string genId);
    }

    /// <summary>
    /// 메커닉 M3 생산기 (마을 1개 범위).
    /// - 탭: 에너지 1 을 쓰고 생산기에서 가장 가까운 빈칸에 해당 체인 1단계 아이템 1개 (출력 1단계 100%).
    /// - 빈칸 없음: 생산하지 않고 에너지·생산량 차감 없음, BoardFull 이벤트("보드가 가득 찼어요").
    /// - 에너지 부족: 생산하지 않고 생산량 차감 없음.
    /// - 생산량(capacity)을 다 쓰면 쿨타임(cooldown_sec). 쿨타임이 끝나면 생산량이 capacity 로 다시 찬다.
    /// - 쿨타임 중 탭: CooldownTapped 이벤트(남은 시간·광고 버튼 노출).
    /// - 해금: orders.csv unlock_gen 생산기는 그 주문이 완료(OnOrderCompleted)되기 전까지 사용 불가이며 보드에 놓지 않는다.
    ///   해금되면 보드 가운데에서 가장 가까운 빈칸에 놓는다 (BoardSetup 의 좌표 없는 생산기 규칙). 빈칸이 없으면 칸이 날 때 놓는다.
    /// capacity·cooldown_sec 는 GameDatabase(generators.csv, 비면 GameConfig)에서 필요할 때마다 읽는다.
    /// 시각은 게임 시계(GameTime.Now)라 시간 배율과 앱 종료 중 경과가 반영된다.
    /// </summary>
    public sealed class GeneratorService
    {
        /// <summary>탭 1회당 에너지 (컨셉 재화 표 "생산기를 1회 누를 때마다 1개", M3 고정 규칙).</summary>
        public const int EnergyPerProduction = 1;

        /// <summary>출력 단계 (M3 "출력 확률 1단계 100%". 확률 상위 출력은 증강으로만 생긴다).</summary>
        public const int OutputTier = 1;

        /// <summary>빈칸이 없을 때 안내 문구 (M3).</summary>
        public const string BoardFullMessage = "보드가 가득 찼어요";

        private readonly GameDatabase _db;
        private readonly BoardModel _board;
        private readonly EnergyService _energy;
        private readonly Func<double> _now;
        private readonly IGeneratorStateStore _store;
        private readonly Dictionary<string, GeneratorState> _states = new Dictionary<string, GeneratorState>(StringComparer.Ordinal);
        private readonly List<string> _order = new List<string>(); // 저장 순서 고정용
        private bool _placing;

        /// <summary>지금 들어가 있는 마을 (12-06: 생산기는 게임 전체 보드 것이라 마을과 상관없이 이어진다).</summary>
        public string VillageId { get; }

        /// <summary>생산기 상태 저장 키 (12-06: 보드가 게임 전체 1개라 마을별로 나누지 않는다).</summary>
        public const string StoreKey = "board";

        /// <summary>
        /// 증강 보정 (M7). null 이면 데이터 값 그대로.
        /// 충전량은 다음에 다시 찰 때(쿨타임 종료·광고·해금)부터, 쿨타임은 다음에 들어가는 쿨타임부터 적용된다.
        /// </summary>
        public IGeneratorModifiers Modifiers { get; set; }

        /// <summary>생산 결과 보정 (bonus_output·extra_recipe). 따로 정하지 않으면 Modifiers 가 구현한 경우 그것을 쓴다.</summary>
        public IGeneratorOutputModifiers OutputModifiers
        {
            get => _outputModifiers ?? Modifiers as IGeneratorOutputModifiers;
            set => _outputModifiers = value;
        }

        private IGeneratorOutputModifiers _outputModifiers;

        /// <summary>확률 판정 난수. 테스트에서는 시드를 고정한 SeededRandom 을 넣는다.</summary>
        public IRandomSource Random { get; set; } = new SeededRandom();

        /// <summary>생산 성공 (gen_id, 놓은 칸, 아이템).</summary>
        public event Action<string, Vector2Int, ItemRef> Produced;

        /// <summary>빈칸이 없어 생산하지 않았다. 인자 = 안내 문구 ("보드가 가득 찼어요").</summary>
        public event Action<string> BoardFull;

        /// <summary>에너지가 모자라 생산하지 않았다 (에너지 0 팝업·광고는 M8 작업에서 연결).</summary>
        public event Action<string> EnergyShortage;

        /// <summary>쿨타임 중 탭 → 남은 시간·광고 버튼 노출.</summary>
        public event Action<GeneratorCooldownInfo> CooldownTapped;

        /// <summary>생산량을 다 써서 쿨타임에 들어갔다 (gen_id, 종료 게임 시각).</summary>
        public event Action<string, double> CooldownStarted;

        /// <summary>생산량이 다시 찼다 (쿨타임 종료 또는 광고 초기화).</summary>
        public event Action<string> Refilled;

        /// <summary>생산기가 해금됐다 (gen_id).</summary>
        public event Action<string> Unlocked;

        /// <summary>잠긴 생산기를 눌렀다 (12-05: "목공소를 복구하세요" 안내).</summary>
        public event Action<string> LockedTapped;

        /// <summary>머지 업그레이드로 레벨이 올랐다 (gen_id, 새 레벨).</summary>
        public event Action<string, int> Upgraded;

        /// <summary>상태(남은 생산량·쿨타임·해금)가 바뀌었다.</summary>
        public event Action<string> StateChanged;

        public GeneratorService(GameDatabase db, BoardModel board, EnergyService energy, Func<double> now,
            string villageId, IGeneratorStateStore store = null, IGeneratorModifiers modifiers = null)
        {
            Modifiers = modifiers;
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _energy = energy ?? throw new ArgumentNullException(nameof(energy));
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _store = store ?? new MemoryGeneratorStateStore();
            VillageId = villageId;

            BuildInitialStates();
            if (_store.TryLoad(StoreKey, out var saved)) ApplySaved(saved);
            // 12-04: 이미 고친 집의 생산기 (로비에서 고친 뒤 앱을 다시 켰거나, 옛 저장본). 12-06: 모든 마을의 건물.
            if (_db.Homes != null)
                foreach (var vid in _db.Villages.Select(v => v.VillageId).Distinct())
                    foreach (var g in _db.Homes.HouseGenerators(vid, HomeProgress.DoneForBoard(vid)))
                        if (_states.TryGetValue(g, out var hs) && !hs.unlocked)
                        {
                            hs.unlocked = true;
                            hs.remaining = GetCapacity(g);
                            hs.cooldownEndGameSeconds = 0d;
                            _states[g] = hs;
                        }
            Persist();

            _board.Changed += OnBoardChanged;
            PlaceUnlockedGenerators();
        }

        /// <summary>보드 이벤트 구독을 푼다 (마을을 떠날 때).</summary>
        public void Dispose()
        {
            _board.Changed -= OnBoardChanged;
        }

        // ───────── 조회 ─────────

        /// <summary>이 마을에서 관리하는 생산기 (시작 배치 + 주문 해금).</summary>
        public IReadOnlyList<string> GeneratorIds => _order;

        public bool Has(string genId) => genId != null && _states.ContainsKey(genId);

        public bool IsUnlocked(string genId) => Has(genId) && _states[genId].unlocked;

        /// <summary>남은 생산량 (쿨타임 종료를 반영한다). 모르는 생산기면 0.</summary>
        public int GetRemaining(string genId) => TryRefresh(genId, out var s) ? s.remaining : 0;

        public bool IsCoolingDown(string genId) => TryRefresh(genId, out var s) && s.IsCoolingDown;

        /// <summary>쿨타임 남은 게임 초. 쿨타임이 아니면 0.</summary>
        public double GetCooldownRemainingSec(string genId)
        {
            if (!TryRefresh(genId, out var s) || !s.IsCoolingDown) return 0d;
            return Math.Max(0d, s.cooldownEndGameSeconds - _now());
        }

        /// <summary>충전량 (증강 capacity_up + 업그레이드 레벨 반영). 모르는 생산기면 0.</summary>
        public int GetCapacity(string genId)
        {
            var row = _db.GetGenerator(genId);
            if (row == null) return 0;
            int baseCapacity = _db.GetCapacity(row) + GeneratorLevels.CapacityBonus(GetLevel(genId));
            return Modifiers != null ? Math.Max(0, Modifiers.ModifyCapacity(genId, baseCapacity)) : baseCapacity;
        }

        /// <summary>
        /// 쿨타임 길이(게임 초, 증강 cooldown_down + 업그레이드 레벨 반영). 모르는 생산기면 0.
        /// 증강과 레벨을 합친 감소는 cap_cooldown_down(GameConfig, 기본 40%)을 넘지 않는다.
        /// </summary>
        public double GetCooldownSec(string genId)
        {
            var row = _db.GetGenerator(genId);
            if (row == null) return 0d;
            double baseSec = Math.Max(0, _db.GetCooldownSec(row));
            double sec = Modifiers != null ? Math.Max(0d, Modifiers.ModifyCooldownSec(genId, baseSec)) : baseSec;
            float levelPct = GeneratorLevels.CooldownDownPct(GetLevel(genId));
            if (levelPct <= 0f) return sec;
            sec *= (100d - levelPct) / 100d;
            double floor = _db.Config != null ? baseSec * (100d - _db.Config.capCooldownDownPct) / 100d : 0d;
            return Math.Max(Math.Min(floor, baseSec), sec);
        }

        // ───────── 머지 업그레이드 (4차) ─────────

        /// <summary>생산기 조각을 꺼낼 재료 보관함. null 이면 게임 재료 보관함(Materials.Store). 자동 플레이 봇은 따로 넣는다.</summary>
        public IMaterialStore PieceStore { get; set; }

        private IMaterialStore Pieces => PieceStore ?? Materials.Store;

        /// <summary>업그레이드 레벨 (1~5). 모르는 생산기면 1.</summary>
        public int GetLevel(string genId) =>
            genId != null && _states.TryGetValue(genId, out var s) ? s.Level : GeneratorLevels.MinLevel;

        /// <summary>다음 레벨에 필요한 생산기 조각 수. 최고 레벨이거나 모르는 생산기면 0.</summary>
        public int GetPiecesToNext(string genId) => Has(genId) ? GeneratorLevels.PiecesToNext(GetLevel(genId)) : 0;

        /// <summary>지금 조각으로 레벨을 올릴 수 있는가 (해금됐고, 최고 레벨이 아니고, 조각이 충분).</summary>
        public bool CanUpgrade(string genId)
        {
            int need = GetPiecesToNext(genId);
            return need > 0 && IsUnlocked(genId) && Materials.Count(Pieces, GeneratorLevels.PieceMaterialId) >= need;
        }

        /// <summary>
        /// 재료 보관함의 생산기 조각을 써서 레벨을 1 올린다 (같은 레벨 사본과 머지한 것으로 친다).
        /// 늘어난 충전량은 쿨타임이 아니면 바로 남은 생산량에 더한다. 못 올리면 false (조각을 쓰지 않는다).
        /// </summary>
        public bool TryUpgrade(string genId)
        {
            if (!CanUpgrade(genId) || !TryRefresh(genId, out var s)) return false;
            int before = GetCapacity(genId);
            int cost = GetPiecesToNext(genId);
            if (PieceStore != null ? !Materials.TrySpend(PieceStore, GeneratorLevels.PieceMaterialId, cost)
                                   : !Materials.TrySpend(GeneratorLevels.PieceMaterialId, cost)) return false;
            s.level = s.Level + 1;
            _states[genId] = s;
            if (!s.IsCoolingDown)
            {
                s.remaining += Math.Max(0, GetCapacity(genId) - before);
                _states[genId] = s;
            }
            Persist();
            Upgraded?.Invoke(genId, s.Level);
            StateChanged?.Invoke(genId);
            return true;
        }

        /// <summary>상태 사본 (저장·표시용, 쿨타임 종료 반영 후).</summary>
        public GeneratorState GetState(string genId)
        {
            TryRefresh(genId, out var s);
            return s;
        }

        /// <summary>이 생산기를 지금 탭하면 생산되는가 (보드·에너지 조건 포함).</summary>
        public bool CanProduce(string genId)
        {
            if (!TryRefresh(genId, out var s) || !s.unlocked || s.IsCoolingDown || s.remaining <= 0) return false;
            return FindGeneratorCell(genId, out _) && _board.HasEmptyCell && _energy.Current >= EnergyPerProduction;
        }

        // ───────── 탭 ─────────

        /// <summary>보드 조각 탭. 생산기가 아니면 Invalid.</summary>
        public ProduceResult Tap(BoardPiece piece)
        {
            if (piece == null || !piece.IsGenerator || piece.IsFragment) return ProduceResult.Invalid; // 12-10 조각은 생산하지 않는다
            if (!_board.TryFind(piece, out var cell)) return ProduceResult.Invalid;
            return TapAt(piece.GenId, cell);
        }

        /// <summary>보드 위 생산기를 gen_id 로 탭한다 (같은 생산기가 여러 개면 첫 칸).</summary>
        public ProduceResult Tap(string genId)
        {
            if (!FindGeneratorCell(genId, out var cell)) return ProduceResult.Invalid;
            return TapAt(genId, cell);
        }

        private ProduceResult TapAt(string genId, Vector2Int genCell)
        {
            var row = _db.GetGenerator(genId);
            if (row == null || !TryRefresh(genId, out var s)) return ProduceResult.Invalid;
            if (!s.unlocked)
            {
                LockedTapped?.Invoke(genId);
                return ProduceResult.Locked;
            }

            if (s.IsCoolingDown || s.remaining <= 0)
            {
                CooldownTapped?.Invoke(new GeneratorCooldownInfo(genId, GetCooldownRemainingSec(genId), true));
                return ProduceResult.Cooldown;
            }

            if (!_board.TryFindNearestEmpty(genCell, out var target))
            {
                BoardFull?.Invoke(BoardFullMessage);
                return ProduceResult.BoardFull;
            }

            var item = RollOutput(genId);
            if (!_db.HasItem(item))
            {
                Debug.LogWarning($"[CatMergeTown] 생산기 '{genId}' 의 출력 '{item}' 가 items.csv 에 없다");
                return ProduceResult.Invalid;
            }

            if (!_energy.TrySpend(EnergyPerProduction))
            {
                EnergyShortage?.Invoke(genId);
                return ProduceResult.NoEnergy;
            }

            s.remaining--;
            if (s.remaining <= 0)
            {
                s.remaining = 0;
                s.cooldownEndGameSeconds = _now() + GetCooldownSec(genId);
            }
            _states[genId] = s;
            Persist();

            _board.TryPlace(BoardPiece.CreateItem(item), target);
            Produced?.Invoke(genId, target, item);
            StateChanged?.Invoke(genId);
            if (s.IsCoolingDown) CooldownStarted?.Invoke(genId, s.cooldownEndGameSeconds);
            return ProduceResult.Produced;
        }

        // ───────── 생산 결과 (M7 효율 증강) ─────────

        /// <summary>
        /// 이 생산기가 낼 수 있는 체인: [자기 체인, 보조 레시피...]. 보조 레시피는 items.csv 에 1단계가 있는 체인만.
        /// </summary>
        public List<string> GetRecipeChains(string genId)
        {
            var result = new List<string>();
            var row = _db.GetGenerator(genId);
            if (row == null) return result;
            result.Add(row.ChainId);
            var extras = OutputModifiers?.GetExtraRecipeChains(genId);
            if (extras == null) return result;
            foreach (var chain in extras)
            {
                if (string.IsNullOrEmpty(chain) || result.Contains(chain)) continue;
                if (!_db.HasItem(new ItemRef(chain, OutputTier))) continue;
                result.Add(chain);
            }
            return result;
        }

        /// <summary>
        /// 한 번 생산할 때 나올 아이템을 정한다 (TapAt 이 쓰는 판정 그대로 — 시뮬레이션·테스트용으로 공개).
        /// 1) 레시피 체인(자기 + 보조) 중 하나를 같은 확률로 고른다.
        /// 2) bonus_output 확률로 한 단계 높은 아이템(2단계)이 된다 (그 체인에 2단계가 있을 때).
        /// 증강이 없으면 난수를 쓰지 않고 자기 체인 1단계.
        /// </summary>
        public ItemRef RollOutput(string genId)
        {
            var chains = GetRecipeChains(genId);
            if (chains.Count == 0) return default;
            string chain = chains.Count > 1 ? chains[Random.Next(chains.Count)] : chains[0];
            var item = new ItemRef(chain, OutputTier);

            float bonus = GetBonusOutputPct(genId);
            if (bonus > 0f)
            {
                var upper = new ItemRef(chain, OutputTier + 1);
                if (_db.HasItem(upper) && Random.RollPercent(bonus)) item = upper;
            }
            return item;
        }

        /// <summary>2단계가 나올 확률(%) = 증강 bonus_output + 업그레이드 레벨, cap_bonus_output(기본 50%)에서 자름.</summary>
        public float GetBonusOutputPct(string genId)
        {
            float aug = OutputModifiers?.GetBonusOutputPct(genId) ?? 0f;
            float level = GeneratorLevels.BonusOutputPct(GetLevel(genId));
            if (level <= 0f) return aug;
            float total = aug + level;
            return _db.Config != null ? Math.Min(total, Math.Max(aug, _db.Config.capBonusOutputPct)) : total;
        }

        // ───────── 광고 (M8 쿨타임 초기화) ─────────

        /// <summary>
        /// 쿨타임 초기화 광고 보상: 그 생산기 생산량 즉시 충전 (M8).
        /// 광고 시청 완료 확인·하루 횟수 제한은 광고 작업에서 이 앞에 붙인다. 쿨타임이 아니면 false.
        /// </summary>
        public bool RefillNow(string genId)
        {
            if (!TryRefresh(genId, out var s) || !s.IsCoolingDown) return false;
            Refill(genId, ref s);
            return true;
        }

        // ───────── 해금 ─────────

        /// <summary>
        /// 주문 완료 알림 (주문 시스템 M5 가 부른다). 그 주문의 unlock_gen 생산기를 해금하고 보드에 놓는다.
        /// 해금된 생산기가 있으면 gen_id, 없으면 null.
        /// </summary>
        public string OnOrderCompleted(int orderNo)
        {
            var order = _db.GetOrder(VillageId, orderNo);
            if (order == null || string.IsNullOrEmpty(order.UnlockGen)) return null;
            return Unlock(order.UnlockGen) ? order.UnlockGen : null;
        }

        /// <summary>
        /// 잠긴 생산기를 해금하고 보드에 놓는다 (주문 unlock_gen, 12-04 섬 홈 집 건물 gen_id). 이미 해금됐거나 없으면 false.
        /// </summary>
        public bool Unlock(string genId)
        {
            if (genId == null || !_states.TryGetValue(genId, out var s) || s.unlocked) return false;

            s.unlocked = true;
            s.remaining = GetCapacity(genId);
            s.cooldownEndGameSeconds = 0d;
            _states[genId] = s;
            Persist();
            PlaceUnlockedGenerators();
            Unlocked?.Invoke(genId);
            StateChanged?.Invoke(genId);
            return true;
        }

        /// <summary>저장 상태를 지운다 (마을을 떠날 때 — M6 마을 데이터 삭제).</summary>
        public void ClearSaved() => _store.Clear(StoreKey);

        // ───────── 내부 ─────────

        private void BuildInitialStates()
        {
            // 12-06: 보드는 게임 전체 1개. 처음부터 풀린 생산기(start_board board_layout) 말고는 전부 잠긴 채 시작한다
            // — 잠긴 채 보드에 놓이는 생산기(locked_gen_layout), 모든 마을 섬 홈 건물 gen_id, 주문 unlock_gen.
            var start = _db.StartBoard;
            var locked = new HashSet<string>(StringComparer.Ordinal);
            foreach (var o in _db.Orders) if (!string.IsNullOrEmpty(o.UnlockGen)) locked.Add(o.UnlockGen);
            foreach (var p in start.LockedGenLayout) locked.Add(p.GenId);
            if (_db.Homes != null)
                foreach (var r in _db.Homes.Rows) if (!string.IsNullOrEmpty(r.GenId)) locked.Add(r.GenId);

            var ids = new List<string>();
            ids.AddRange(start.StartGenerators);
            ids.AddRange(start.LockedGenLayout.Select(p => p.GenId));
            ids.AddRange(locked);

            foreach (var id in ids)
            {
                if (string.IsNullOrEmpty(id) || _states.ContainsKey(id) || _db.GetGenerator(id) == null) continue;
                _states[id] = new GeneratorState
                {
                    genId = id,
                    remaining = GetCapacity(id),
                    cooldownEndGameSeconds = 0d,
                    unlocked = !locked.Contains(id),
                };
                _order.Add(id);
            }
            _shownLocked = new HashSet<string>(start.LockedGenLayout.Select(p => p.GenId), StringComparer.Ordinal);
        }

        /// <summary>잠긴 채로도 보드에 놓는 생산기 (start_board locked_gen_layout). 나머지 잠긴 생산기는 풀릴 때 놓인다.</summary>
        private HashSet<string> _shownLocked = new HashSet<string>(StringComparer.Ordinal);

        private void ApplySaved(List<GeneratorState> saved)
        {
            if (saved == null) return;
            foreach (var s in saved)
            {
                if (s.genId == null || !_states.ContainsKey(s.genId)) continue;
                var v = s;
                if (v.remaining < 0) v.remaining = 0;
                if (!v.IsCoolingDown && v.remaining <= 0) v.remaining = GetCapacity(v.genId);
                _states[v.genId] = v;
            }
        }

        /// <summary>쿨타임이 끝났으면 생산량을 다시 채운다.</summary>
        private bool TryRefresh(string genId, out GeneratorState s)
        {
            if (genId == null || !_states.TryGetValue(genId, out s))
            {
                s = default;
                return false;
            }
            if (s.IsCoolingDown && _now() >= s.cooldownEndGameSeconds) Refill(genId, ref s);
            return true;
        }

        private void Refill(string genId, ref GeneratorState s)
        {
            s.remaining = GetCapacity(genId);
            s.cooldownEndGameSeconds = 0d;
            _states[genId] = s;
            Persist();
            Refilled?.Invoke(genId);
            StateChanged?.Invoke(genId);
        }

        private bool FindGeneratorCell(string genId, out Vector2Int cell)
        {
            foreach (var pair in _board.Pieces())
            {
                if (pair.Value.IsGenerator && !pair.Value.IsFragment && pair.Value.GenId == genId)
                {
                    cell = pair.Key;
                    return true;
                }
            }
            cell = default;
            return false;
        }

        /// <summary>보드에 이 생산기의 조각이 있다 (12-10, 아직 조립 전).</summary>
        public bool HasFragment(string genId)
        {
            foreach (var pair in _board.Pieces())
                if (pair.Value.IsFragment && pair.Value.GenId == genId) return true;
            return false;
        }

        private void OnBoardChanged()
        {
            if (_placing) return;
            PlaceUnlockedGenerators();
        }

        /// <summary>
        /// 보드에 없는 생산기를 놓는다. 12-05: locked_gen_layout 잠긴 생산기는 처음부터 보드에 놓는다 (섬 홈에서 건물을 고치면 잠금이 풀린다).
        /// 12-06: 그 밖의 잠긴 생산기(다음 마을 건물 생산기)는 풀린 뒤 gen_spots 자리(차 있으면 가장 가까운 빈칸)에 놓는다.
        /// </summary>
        private void PlaceUnlockedGenerators()
        {
            if (_placing) return;
            _placing = true;
            try
            {
                foreach (var id in _order)
                {
                    if (!_states[id].unlocked && !_shownLocked.Contains(id)) continue; // 12-06: 다른 마을 생산기는 건물을 고쳐야 보드에 생긴다
                    if (FindGeneratorCell(id, out _) || HasFragment(id)) continue; // 12-10: 조각이 있으면 조립을 기다린다
                    BoardSetup.TryPlaceGenerator(_board, id, out _, BoardSetup.LayoutCell(_db, id));
                }
            }
            finally
            {
                _placing = false;
            }
        }

        private void Persist()
        {
            var list = new List<GeneratorState>(_order.Count);
            foreach (var id in _order) list.Add(_states[id]);
            _store.Save(StoreKey, list);
        }
    }
}
