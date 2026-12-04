using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Orders;
using CatMergeTown.Restore;
using CatMergeTown.Timing;
using CatMergeTown.Villages;

namespace CatMergeTown.Playtest
{
    /// <summary>손으로 움직이는 기기 시계 (QA 자동 플레이용). 실제 초를 더하면 GameTimeService 가 배율을 곱한다.</summary>
    public sealed class QaManualClock : IRealClock
    {
        public double UtcNowSeconds { get; set; } = 1_800_000_000d;
    }

    /// <summary>
    /// 주문 고르기 방식 (T-028 레벨 §6 "어떤 순서로 주문을 끝내도").
    /// 열린 주문 중 어느 것을 먼저 만들어 납품할지 정한다. 만들 수 없는 주문(생산기 잠김)은 건너뛴다.
    /// </summary>
    public enum QaOrderPolicy
    {
        /// <summary>번호가 작은 열린 주문부터.</summary>
        LowestFirst,

        /// <summary>번호가 큰 열린 주문부터.</summary>
        HighestFirst,
    }

    /// <summary>QA 자동 플레이 설정 1회분.</summary>
    public sealed class QaPlaySettings
    {
        /// <summary>마을별 고를 증강 (화면 순서). 비었거나 없으면 증강 화면을 열지 않는다 (= 증강 없이 플레이).</summary>
        public Dictionary<string, List<string>> AugmentPicks = new Dictionary<string, List<string>>();

        public QaOrderPolicy OrderPolicy = QaOrderPolicy.LowestFirst;

        /// <summary>확률 효과(bonus_output·merge_luck) 시드.</summary>
        public int Seed = 1;

        /// <summary>광고 사용 여부. 이 자동 플레이는 광고를 쓰지 않는다 (막히면 기다린다) — 기록용.</summary>
        public bool UseAds => false;
    }

    /// <summary>증강 등장 기준을 충족한 순간의 기록.</summary>
    public sealed class QaAugmentTriggerRecord
    {
        public int ThresholdIndex;
        public string Trigger;
        public List<int> CompletedOrders = new List<int>();

        /// <summary>그 순간 남은(완료 안 된) 필수 주문 수.</summary>
        public int RemainingOrders;
    }

    /// <summary>마을 1개 자동 플레이 결과.</summary>
    public sealed class QaVillageResult
    {
        public string VillageId;
        public bool Completed;
        public string FailReason;

        /// <summary>주문 완료 순서.</summary>
        public readonly List<int> CompletionOrder = new List<int>();

        public readonly List<QaAugmentTriggerRecord> AugmentTriggers = new List<QaAugmentTriggerRecord>();
        public readonly List<string> SelectedAugments = new List<string>();

        /// <summary>섬 홈에서 고친 과제 순서 (12-04: 골드로 고치고, 해금 건물을 고치면 마을 완료).</summary>
        public readonly List<string> HomeRepairs = new List<string>();

        public int StartEnergy;
        public int EndEnergy;
        public int GoldEarned;
        public int StageGoldGranted;
        public int StageEnergyGranted;
        public string NextVillageId;

        /// <summary>자동 플레이가 센 생산기 탭 성공 횟수.</summary>
        public int SuccessfulTaps;

        /// <summary>에너지 0으로 기다린 게임 시간(초) — 시뮬레이션이 직접 잰 값.</summary>
        public double EnergyWaitGameSec;

        /// <summary>쿨타임으로 기다린 게임 시간(초).</summary>
        public double CooldownWaitGameSec;

        public float TimeScale;

        /// <summary>기다린 실제 시간(초) = 게임 대기 ÷ 배율.</summary>
        public double WaitRealSec => TimeScale > 0f ? (EnergyWaitGameSec + CooldownWaitGameSec) / TimeScale : 0d;

        /// <summary>이 마을의 테스트 로그 기록 (T-027).</summary>
        public VillageRunLog Log;

        /// <summary>테스트 로그 생산 횟수 합.</summary>
        public int LoggedProductions => Log != null ? Log.TotalProductions : 0;

        /// <summary>시작 배치 아이템을 1단계 생산 횟수로 바꾼 값 (예: 마을 1 밀 2개 = 2회).</summary>
        public int StartItemProductionEquivalent;
    }

    /// <summary>두 마을 연속 플레이 결과.</summary>
    public sealed class QaCampaignResult
    {
        public readonly List<QaVillageResult> Villages = new List<QaVillageResult>();
        public bool AllCompleted => Villages.Count > 0 && Villages.All(v => v.Completed);
        public PlaytestLogData LogData;
    }

    /// <summary>
    /// T-028 통합 플레이 테스트용 자동 플레이어 (화면 없이 실제 서비스만 사용).
    /// - 시간: GameTimeService(개발·QA 빌드, 배율 = TimeScaleConfig.devDefaultScale 기본 10배) + 손으로 움직이는 기기 시계.
    /// - 행동: 열린 주문 하나를 골라 요구 아이템을 생산기 탭·머지로 만들고 납품한다. 에너지 0·쿨타임이면 기다린다.
    /// - 광고는 쓰지 않는다. 증강은 설정한 ID 만 고르고, 설정이 없으면 증강 화면을 열지 않는다.
    /// - 마을 완료 처리(VillageCompletionService)로 스테이지 보상을 받고, 같은 에너지·골드로 다음 마을에 들어간다.
    /// - 테스트 로그(PlaytestLogger)를 붙여 생산 횟수·대기 시간·증강 선택을 기록한다.
    /// 수치는 모두 GameDatabase(데이터 테이블)·GameConfig·TimeScaleConfig 에서 읽는다.
    /// </summary>
    public sealed class QaPlaythrough
    {
        private const int MaxSteps = 50000;

        private readonly GameDatabase _db;
        private readonly TimeScaleConfig _timeConfig;

        public QaManualClock Clock { get; } = new QaManualClock();
        public GameTimeService Time { get; }
        public EnergyService Energy { get; }
        public GoldWallet Gold { get; } = new GoldWallet();
        public VillageProgressService Progress { get; }
        public PlaytestLogger Log { get; }
        public MemoryPlaytestLogStore LogStore { get; } = new MemoryPlaytestLogStore();

        public QaPlaythrough(GameDatabase db, TimeScaleConfig timeConfig)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _timeConfig = timeConfig ? timeConfig : throw new ArgumentNullException(nameof(timeConfig));
            Time = new GameTimeService(_timeConfig, true, Clock, new MemoryTimeStateStore());
            Energy = new EnergyService(_db.Config, () => Time.Now, new MemoryEnergyStateStore());
            Progress = new VillageProgressService(_db, new MemoryVillageProgressStore());
            Log = new PlaytestLogger(LogStore, () => Time.Now, () => TimeUnits.FromUnixSeconds(Clock.UtcNowSeconds));
        }

        /// <summary>데이터 순서대로 모든 마을을 끝까지 플레이한다 (프로토타입 = 마을 2개).</summary>
        public QaCampaignResult PlayAllVillages(QaPlaySettings settings)
        {
            var result = new QaCampaignResult();
            foreach (var village in _db.Villages)
            {
                var r = PlayVillage(village.VillageId, settings);
                result.Villages.Add(r);
                if (!r.Completed) break;
            }
            result.LogData = Log.Data;
            return result;
        }

        /// <summary>마을 1개를 끝까지 플레이한다. 이미 완료했거나 들어갈 수 없는 마을이면 실패로 돌려준다.</summary>
        public QaVillageResult PlayVillage(string villageId, QaPlaySettings settings)
        {
            settings = settings ?? new QaPlaySettings();
            var result = new QaVillageResult { VillageId = villageId, TimeScale = Time.Scale };
            if (!Progress.TryEnter(villageId))
            {
                result.FailReason = $"{villageId} 에 들어갈 수 없다 (잠김 또는 완료)";
                return result;
            }

            var run = new VillageRun(this, villageId, settings, result);
            try
            {
                run.Play();
            }
            finally
            {
                run.Dispose();
            }
            return result;
        }

        /// <summary>게임 시간 dt 초를 기다린다 (실제 시계를 dt ÷ 배율만큼 움직인다).</summary>
        public void WaitGameSeconds(double dt)
        {
            if (dt <= 0d) dt = 1e-3;
            float scale = Math.Max(1f, Time.Scale);
            Clock.UtcNowSeconds += dt / scale + 1e-6; // 부동소수 오차로 회복 직전에 멈추지 않게 살짝 더
            Log.Tick();
        }

        // ───────── 마을 1개 ─────────

        private sealed class VillageRun : IDisposable
        {
            private readonly QaPlaythrough _owner;
            private readonly GameDatabase _db;
            private readonly QaPlaySettings _settings;
            private readonly QaVillageResult _result;
            private readonly List<string> _picks;

            private readonly BoardModel _board;
            private readonly AugmentService _augments;
            private readonly GeneratorService _gen;
            private readonly OrderService _orders;
            private readonly RestoreService _restore;
            private readonly AugmentTriggerService _triggers;
            private readonly VillageCompletionService _completion;

            private int _triggeredSeen;
            private readonly string _villageId;
            private readonly HashSet<string> _homeDone = new HashSet<string>();
            private readonly Func<string, int> _prevSpecialCounter;

            public VillageRun(QaPlaythrough owner, string villageId, QaPlaySettings settings, QaVillageResult result)
            {
                _owner = owner;
                _db = owner._db;
                _settings = settings;
                _result = result;
                _picks = settings.AugmentPicks != null && settings.AugmentPicks.TryGetValue(villageId, out var p) && p != null
                    ? p
                    : new List<string>();

                _board = BoardSetup.CreateForVillage(_db, villageId);
                _augments = new AugmentService(_db, villageId, new MemoryAugmentStateStore());
                _board.MergeRules = new MergeRules(_db) { Modifiers = _augments, Random = new SeededRandom(settings.Seed * 31 + 1) };
                _gen = new GeneratorService(_db, _board, owner.Energy, () => owner.Time.Now, villageId,
                    new MemoryGeneratorStateStore(), _augments)
                {
                    Random = new SeededRandom(settings.Seed * 31 + 2),
                };
                _orders = new OrderService(_db, villageId, _board, owner.Energy, owner.Gold)
                {
                    RewardModifiers = _augments,
                    RequirementModifiers = _augments,
                    ReturnModifiers = _augments,
                };
                _restore = new RestoreService(_db, _orders) { StageRewardModifiers = _augments };
                _villageId = villageId;
                // 12-04: 주민 주문은 집을 고친 뒤부터, 증강 건물 수리 수는 이 자동 플레이가 센다.
                _orders.Progress.Eligible = o => HomeProgress.IsOrderEligible(_db, _villageId, o, _homeDone);
                _prevSpecialCounter = AugmentTriggerService.SpecialRepairCounter;
                AugmentTriggerService.SpecialRepairCounter = v => v == _villageId ? CountAugmentRepairs() : 0;
                _triggers = new AugmentTriggerService(_db, _orders, _augments);
                _completion = new VillageCompletionService(owner.Progress, owner.Gold, owner.Energy);
                _completion.Attach(_restore);

                _orders.OrderCompleted += OnOrderCompleted;
                _completion.Completed += c =>
                {
                    _result.StageGoldGranted = c.StageGoldGranted;
                    _result.StageEnergyGranted = c.StageEnergyGranted;
                    _result.NextVillageId = c.NextVillageId;
                };

                var log = owner.Log;
                log.BeginVillage(villageId);
                log.AttachGenerators(_gen);
                log.AttachEnergy(owner.Energy);
                log.AttachAugments(_triggers);
                log.AttachRestore(_restore);
                _result.Log = log.Current;

                var village = _db.GetVillage(villageId);
                if (village != null)
                    _result.StartItemProductionEquivalent = village.StartItems.Sum(s => (1 << (s.Item.Tier - 1)) * s.Count);
            }

            public void Dispose()
            {
                _orders.OrderCompleted -= OnOrderCompleted;
                AugmentTriggerService.SpecialRepairCounter = _prevSpecialCounter;
                _owner.Log.DetachAll();
                _completion.Dispose();
                _triggers.Dispose();
                _restore.Dispose();
                _gen.Dispose();
            }

            public void Play()
            {
                _result.StartEnergy = _owner.Energy.Current;
                int goldStart = _owner.Gold.Amount;

                _orders.StartVillage();
                _triggers.EnterVillage();
                RecordNewTriggers();

                for (int step = 0; step < MaxSteps; step++)
                {
                    HandleAugments();
                    if (TryRepairHome())
                    {
                        if (_result.Completed) break;
                        continue;
                    }

                    int focus = PickFocusOrder();
                    if (focus <= 0)
                    {
                        _result.FailReason = "만들 수 있는 열린 주문이 없다 (생산기 잠김)";
                        break;
                    }
                    if (_orders.CanDeliver(focus))
                    {
                        if (_orders.TryDeliver(focus) != DeliverResult.Delivered)
                        {
                            _result.FailReason = $"주문 {focus} 납품 실패";
                            break;
                        }
                        continue;
                    }
                    if (!StepToward(focus))
                    {
                        _result.FailReason = $"주문 {focus} 를 만들 행동이 없다 (보드 가득 등)";
                        break;
                    }
                }
                if (!_result.Completed && _result.FailReason == null) _result.FailReason = "단계 한도 초과";
                // 로비로 나가며 마을 데이터를 지운 것으로 표시 (이 자동 플레이는 서비스를 통째로 버린다).
                if (_result.Completed) _owner.Progress.MarkCleanupDone(_augments.VillageId);

                _result.EndEnergy = _owner.Energy.Current;
                _result.GoldEarned = _owner.Gold.Amount - goldStart;
                _result.SelectedAugments.AddRange(_augments.SelectedIds);
            }

            // ───── 증강 ─────

            private void OnOrderCompleted(OrderCompletedEvent e)
            {
                _result.CompletionOrder.Add(e.OrderNo);
                if (e.HasUnlock) _gen.OnOrderCompleted(e.OrderNo);
                RecordNewTriggers();
            }

            private void RecordNewTriggers()
            {
                var triggered = _augments.TriggeredThresholds;
                for (; _triggeredSeen < triggered.Count; _triggeredSeen++)
                {
                    int index = triggered[_triggeredSeen];
                    var th = _triggers.Thresholds[index];
                    var completed = _orders.Progress.CompletedOrderNos;
                    _result.AugmentTriggers.Add(new QaAugmentTriggerRecord
                    {
                        ThresholdIndex = index,
                        Trigger = PlaytestLogger.FormatTrigger(th),
                        CompletedOrders = completed,
                        RemainingOrders = _orders.Progress.Orders.Count - completed.Count,
                    });
                }
            }

            /// <summary>
            /// 설정한 증강만 고른다. 고를 ID 가 후보에 나오는 추첨 시드를 찾아 화면을 열고(테스트 로그에 후보가 남는다) 그 카드를 고른다.
            /// 고를 ID 가 없으면 화면을 열지 않는다 (증강 없이 플레이).
            /// </summary>
            private void HandleAugments()
            {
                int guard = 0;
                while (_triggers.HasPendingRequest && guard++ < 10)
                {
                    if (!_triggers.TryGetCurrent(out var request)) return;
                    int index = request.Sequence - 1;
                    if (index >= _picks.Count || string.IsNullOrEmpty(_picks[index])) return;
                    string pick = _picks[index];

                    var remaining = AugmentDraw.RemainingOrderNos(_db, _augments.VillageId, _orders.Progress);
                    int count = _db.Config != null ? Math.Max(1, _db.Config.augmentCandidateCount) : 3;
                    int seed = -1;
                    for (int s = 0; s < 500 && seed < 0; s++)
                        if (AugmentDraw.Draw(_db, _augments, remaining, new SeededRandom(s), count).Any(a => a.AugId == pick))
                            seed = s;
                    if (seed < 0)
                        throw new InvalidOperationException($"{_augments.VillageId} 증강 화면 #{request.Sequence}: {pick} 이 후보에 나올 수 없다");

                    var shown = _triggers.OpenCurrent(new SeededRandom(seed));
                    if (shown.All(a => a.AugId != pick))
                        throw new InvalidOperationException($"{pick} 이 후보에 없다: {string.Join(",", shown.Select(a => a.AugId))}");
                    var r = _triggers.Choose(pick);
                    if (r != AugmentSelectResult.Selected)
                        throw new InvalidOperationException($"{pick} 선택 실패: {r}");
                }
            }

            // ───── 섬 홈 (12-04) ─────

            private int CountAugmentRepairs() =>
                _db.Homes == null ? 0 : _db.Homes.GetVillage(_villageId).Count(r => r.Role == HomeTaskRole.Augment && _homeDone.Contains(r.TaskId));

            /// <summary>
            /// 골드가 되면 지금 열린 섬 홈 과제 중 가장 싼 것을 고친다 (해금 건물은 가장 비싸 마지막에).
            /// 집 → 생산기·주민 주문, 증강 건물 → 증강 3택1 따라잡기, 해금 건물 → 마을 완료. 고쳤으면 true.
            /// </summary>
            private bool TryRepairHome()
            {
                if (_db.Homes == null) return false;
                var row = _db.Homes.GetVillage(_villageId)
                    .Where(r => !_homeDone.Contains(r.TaskId) && _db.Homes.IsAvailable(r, _homeDone))
                    .OrderBy(r => r.Cost).ThenBy(r => r.Line)
                    .FirstOrDefault();
                if (row == null || !_owner.Gold.TrySpend(row.Cost)) return false;
                _homeDone.Add(row.TaskId);
                _result.HomeRepairs.Add(row.TaskId);
                if (!string.IsNullOrEmpty(row.GenId)) _gen.Unlock(row.GenId);
                _orders.Progress.Refill();
                if (row.Role == HomeTaskRole.Augment)
                {
                    _triggers.EnterVillage(); // 보드 입장 때처럼 special:n 을 따라잡는다
                    RecordNewTriggers();
                }
                if (row.Role == HomeTaskRole.Unlock && _restore.CompleteVillage()) _result.Completed = true;
                return true;
            }

            // ───── 주문 ─────

            private int PickFocusOrder()
            {
                var open = _orders.Progress.OpenOrderNos;
                IEnumerable<int> ordered = _settings.OrderPolicy == QaOrderPolicy.HighestFirst
                    ? open.OrderByDescending(n => n)
                    : open.OrderBy(n => n);
                foreach (int no in ordered)
                    if (CanMake(no)) return no;
                return 0;
            }

            /// <summary>요구 아이템이 이미 보드에 있거나, 그 체인을 내는 생산기가 해금돼 있다.</summary>
            private bool CanMake(int orderNo)
            {
                var order = _orders.Progress.GetOrder(orderNo);
                foreach (var req in _orders.GetRequirements(order))
                {
                    if (_orders.HasOnBoard(req)) continue;
                    if (FindGenerator(req.Item.ChainId) == null) return false;
                }
                return true;
            }

            private string FindGenerator(string chain) =>
                _gen.GeneratorIds.FirstOrDefault(g => _gen.IsUnlocked(g) && _db.GetGenerator(g)?.ChainId == chain);

            private bool StepToward(int orderNo)
            {
                var order = _orders.Progress.GetOrder(orderNo);
                var demand = new Dictionary<ItemRef, int>();
                foreach (var r in _orders.GetRequirements(order))
                    demand[r.Item] = (demand.TryGetValue(r.Item, out var n) ? n : 0) + r.Count;
                foreach (var pair in demand)
                {
                    if (_orders.CountOnBoard(pair.Key) >= pair.Value) continue;
                    return Make(pair.Key, demand);
                }
                return false;
            }

            private bool Make(ItemRef item, Dictionary<ItemRef, int> demand)
            {
                if (item.Tier <= GeneratorService.OutputTier) return TapFor(item.ChainId);
                var lower = new ItemRef(item.ChainId, item.Tier - 1);
                int free = _orders.CountOnBoard(lower) - (demand.TryGetValue(lower, out var n) ? n : 0);
                if (free >= 2)
                {
                    var cells = _board.Pieces()
                        .Where(p => p.Value.IsItem && p.Value.Item.Equals(lower))
                        .Select(p => p.Key)
                        .Take(2)
                        .ToList();
                    var moved = _board.Drop(cells[0], cells[1]);
                    return moved == BoardMoveResult.Merged;
                }
                return Make(lower, demand);
            }

            private bool TapFor(string chain)
            {
                string genId = FindGenerator(chain);
                if (genId == null) return false;
                switch (_gen.Tap(genId))
                {
                    case ProduceResult.Produced:
                        _result.SuccessfulTaps++;
                        return true;
                    case ProduceResult.Cooldown:
                    {
                        double dt = _gen.GetCooldownRemainingSec(genId);
                        _result.CooldownWaitGameSec += Math.Max(0d, dt);
                        _owner.WaitGameSeconds(dt);
                        return true;
                    }
                    case ProduceResult.NoEnergy:
                    {
                        double dt = _owner.Energy.SecondsUntilNextRegen;
                        _result.EnergyWaitGameSec += Math.Max(0d, dt);
                        _owner.WaitGameSeconds(dt);
                        return true;
                    }
                    default:
                        return false;
                }
            }
        }
    }
}
