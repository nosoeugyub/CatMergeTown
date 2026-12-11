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

    /// <summary>
    /// 12-05 봇 실력 (balance-sim·game-balance-audit 의 "수준별 봇" 방식).
    /// 초보: 주문을 아무거나 고르고 필요 없는 생산도 가끔 한다. 보통: 지금까지의 자동 플레이. 고수: 가장 빨리 끝나는 주문부터, 회색 아이템 칸도 연다.
    /// </summary>
    public enum QaSkill
    {
        Beginner,
        Normal,
        Expert,
    }

    /// <summary>QA 자동 플레이 설정 1회분.</summary>
    public sealed class QaPlaySettings
    {
        /// <summary>봇 실력. 기본 = 보통 (기존 자동 플레이와 같다).</summary>
        public QaSkill Skill = QaSkill.Normal;

        /// <summary>행동 1번(탭·머지·납품·수리)에 드는 게임 시간(초). 0 이면 시간이 흐르지 않는다 (기존 자동 플레이).</summary>
        public double ActionGameSec;

        /// <summary>초보가 필요 없는 생산을 할 확률 (빈칸이 넉넉할 때만).</summary>
        public double WastedTapChance = 0.25;

        /// <summary>실력별 기본 설정: 초보 6초·보통 2.5초·고수 1.5초에 한 번 행동한다 (12-06: 초보는 화면을 읽고 머지 짝을 찾는 시간이 길다, 낭비 탭 35%).</summary>
        public static QaPlaySettings ForSkill(QaSkill skill, int seed = 1) => new QaPlaySettings
        {
            Skill = skill,
            Seed = seed,
            ActionGameSec = skill == QaSkill.Beginner ? 6d : skill == QaSkill.Expert ? 1.5d : 2.5d,
            WastedTapChance = skill == QaSkill.Beginner ? 0.35 : 0.25,
        };

        /// <summary>마을별 고를 증강 (화면 순서). 비었거나 없으면 증강 화면을 열지 않는다 (= 증강 없이 플레이).</summary>
        public Dictionary<string, List<string>> AugmentPicks = new Dictionary<string, List<string>>();

        /// <summary>
        /// 12-06 5단계: 증강 화면마다 후보 중 가장 좋아 보이는 증강을 고른다 (<see cref="QaGreedyAugments.Score"/>).
        /// 얻은 증강은 다음 마을로 이어지고, 장착 칸이 차면 가장 약한 장착 증강과 바꾼다. AugmentPicks 보다 먼저.
        /// </summary>
        public bool GreedyAugments;

        public QaOrderPolicy OrderPolicy = QaOrderPolicy.LowestFirst;

        /// <summary>4차: 보물상자 조각을 받아 생산기를 올린다 (게임과 같다). 끄면 업그레이드 이전 균형을 잰다.</summary>
        public bool UpgradeGenerators = true;

        /// <summary>확률 효과(bonus_output·merge_luck) 시드.</summary>
        public int Seed = 1;

        /// <summary>
        /// 12-10 접속 세션: 0 보다 크면 한 번 앉아서 이만큼(게임 초) 하고 나간다. 에너지가 0 이 되면 기다리지 않고 바로 나간다.
        /// 나가 있는 동안(<see cref="SessionGapGameSec"/>) 에너지·쿨타임이 돌고, 다시 들어와 이어 한다. 0 이면 끝까지 앉아 기다린다 (기존).
        /// </summary>
        public double SessionPlayGameSec;

        /// <summary>12-10 접속 세션: 나갔다가 다시 들어오기까지의 게임 시간(초). 기본 4시간 (에너지 상한 30 은 45분이면 다 찬다).</summary>
        public double SessionGapGameSec = 4 * 3600d;

        /// <summary>12-10 실험: 첫 마을에 들어갈 때 쓸 시작 보드를 만든다 (null 이면 start_board.csv 그대로). 가십하버식 시작 보드 비교용.</summary>
        public Func<GameDatabase, BoardModel> StartBoardFactory;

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

        /// <summary>주문과 상관없는 생산 (초보 실수) 횟수 — SuccessfulTaps 에 포함.</summary>
        public int WastedTaps;

        /// <summary>같은 아이템을 머지해 연 회색 아이템 칸 수 (고수).</summary>
        public int SealedOpened;

        /// <summary>12-10: 주운 코인·에너지 수집 조각 수.</summary>
        public int RewardsCollected;

        /// <summary>12-11: 줍기 전에 합친 보상 조각 머지 수.</summary>
        public int RewardsMerged;

        /// <summary>행동(탭·머지·납품·수리)에 쓴 게임 시간(초).</summary>
        public double ActionGameSec;

        /// <summary>마을 1개를 끝내는 데 든 게임 시간(초) = 행동 + 에너지 대기 + 쿨타임 대기.</summary>
        public double TotalGameSec => ActionGameSec + EnergyWaitGameSec + CooldownWaitGameSec;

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

        /// <summary>보드가 가득 차서 안 쓰는 아이템끼리 머지한 횟수 / 버린 아이템 수.</summary>
        public int FreedByMerge;
        public int Discarded;

        /// <summary>4차: 이 마을에서 보물상자로 받은 생산기 조각 수.</summary>
        public int ChestPieces;
        /// <summary>12-11 상자 속 에너지 조각으로 받은 에너지.</summary>
        public int ChestEnergy;

        /// <summary>4차: 이 마을에서 올린 생산기 업그레이드 (예: "wheat_basket→2").</summary>
        public readonly List<string> Upgrades = new List<string>();

        /// <summary>이종머지로 특제품을 만든 횟수 (12-09).</summary>
        public int CrossMerges;

        /// <summary>마을에 들어갈 때 깐 짙은 안개 칸 수와, 마을을 끝낼 때까지 그중 열린 칸 수 (12-09 마을 10 기믹).</summary>
        public int ThickFogPlaced;
        public int ThickFogOpened;

        /// <summary>12-10 4-8: 마을에 들어갈 때 안개 칸 속에 숨긴 다음 마을 체인 예고 수.</summary>
        public int PreviewFogPlaced;

        /// <summary>12-10 접속 세션: 이 마을을 하는 동안 나갔다 들어온 횟수, 마을을 끝낸 때의 누적 접속 번호(1부터).</summary>
        public int SessionBreaks;
        public int SessionAtEnd;

        /// <summary>12-10 접속 세션: 에너지가 0 이라 나간 횟수 (나머지는 앉는 시간이 다 돼서 나감).</summary>
        public int SessionBreaksByEnergy;

        /// <summary>12-10: 첫 주문을 납품한 때의 마을 시간(초)과 그때까지의 탭 수. 아직 없으면 -1.</summary>
        public double FirstDeliveryGameSec = -1d;
        public int FirstDeliveryTaps = -1;

        /// <summary>12-10: 마을을 끝낼 때 보드 빈칸 수와 아직 잠긴 칸 수.</summary>
        public int EndEmptyCells;

        /// <summary>12-11: 마을을 하는 동안 가장 적었던 빈칸 수 (보드가 얼마나 꽉 찼었나).</summary>
        public int MinEmptyCells = int.MaxValue;

        /// <summary>12-11: 마을에 들어갈 때 보드에 놓인 아이템 수 (체인별, 보상 조각 포함) — 앞 마을에서 남은 것·안개에서 나온 것.</summary>
        public Dictionary<string, int> StartItemsByChain = new Dictionary<string, int>();

        /// <summary>12-11: 마을에 들어갈 때 빈칸 수.</summary>
        public int StartEmptyCells;
        public int EndLockedCells;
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

        /// <summary>게임 전체 보드 1개 (12-06: 마을이 바뀌어도 이어진다). 첫 마을에 들어갈 때 처음 시작 보드로 만든다.</summary>
        public BoardModel Board { get; private set; }

        /// <summary>생산기 상태 (게임 전체 보드 것, 마을이 바뀌어도 이어진다).</summary>
        public MemoryGeneratorStateStore GeneratorStore { get; } = new MemoryGeneratorStateStore();

        /// <summary>하우징으로 이사한 생산기 (12-08 A안, 게임과 같이 마을에 들어갈 때 정리).</summary>
        public GeneratorHousingState Housing { get; } = new GeneratorHousingState();

        /// <summary>증강 보유·장착 (GreedyAugments 일 때 마을끼리 이어진다 — 게임과 같이 영구 보유).</summary>
        public MemoryAugmentStateStore AugmentStore { get; } = new MemoryAugmentStateStore();

        /// <summary>4차: 봇의 재료 보관함 (게임 저장과 따로, 마을끼리 이어진다).</summary>
        public MemoryMaterialStore Pieces { get; } = new MemoryMaterialStore();

        /// <summary>마을별로 이 자동 플레이가 고친 집 (12-09: 앞 마을 집 생산기를 다음 마을 보드에서도 쓴다).</summary>
        public Dictionary<string, HashSet<string>> HomeDoneByVillage { get; } = new Dictionary<string, HashSet<string>>();

        /// <summary>4차: 다음 나무 상자까지 센 랜덤 주문 수.</summary>
        public int RandomOrdersSinceChest;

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

        /// <summary>12-10 접속 세션: 지금이 몇 번째 접속인지(1부터)와 이번 접속에서 흐른 게임 시간(초). 마을끼리 이어진다.</summary>
        public int SessionIndex { get; private set; } = 1;
        public double SessionElapsedGameSec { get; private set; }

        /// <summary>접속 중에 흐른 시간을 센다 (행동·대기).</summary>
        private void CountSessionTime(double dt) => SessionElapsedGameSec += Math.Max(0d, dt);

        /// <summary>나갔다가 gap 초 뒤에 다시 들어온다 (그동안 에너지·쿨타임이 돈다). 마을 시간에는 넣지 않는다.</summary>
        public void LeaveAndReturn(double gapGameSec)
        {
            WaitGameSeconds(gapGameSec);
            SessionIndex++;
            SessionElapsedGameSec = 0d;
        }

        /// <summary>게임 시간 dt 초를 기다린다 (실제 시계를 dt ÷ 배율만큼 움직인다).</summary>
        public void WaitGameSeconds(double dt)
        {
            CountSessionTime(dt);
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
            private readonly HashSet<string> _homeDone;
            private readonly Func<string, int> _prevSpecialCounter;
            private readonly Func<string, HashSet<string>> _prevBoardSource;
            private readonly Random _rng;
            private readonly SeededRandom _chestRng;
            private readonly List<UnityEngine.Vector2Int> _fogCells;

            public VillageRun(QaPlaythrough owner, string villageId, QaPlaySettings settings, QaVillageResult result)
            {
                _owner = owner;
                _db = owner._db;
                _settings = settings;
                _result = result;
                _picks = settings.AugmentPicks != null && settings.AugmentPicks.TryGetValue(villageId, out var p) && p != null
                    ? p
                    : new List<string>();

                if (owner.Board == null) owner.Board = settings.StartBoardFactory != null ? settings.StartBoardFactory(_db) : BoardSetup.CreateStartBoard(_db);
                _board = owner.Board;
                GeneratorHousing.Apply(_board, _db, villageId, owner.Housing);
                VillageFog.ReleaseBound(_board, _db, villageId, owner.Housing); // 12-10 첫 마을의 묶인 재료는 다음 마을부터 풀린다
                var fogBefore = new HashSet<UnityEngine.Vector2Int>(_board.LockedCells());
                _result.ThickFogPlaced = VillageFog.Apply(_board, _db, villageId, owner.Housing, out _result.PreviewFogPlaced);
                _fogCells = _board.ThickFogCells().Where(c => !fogBefore.Contains(c)).ToList();
                _augments = new AugmentService(_db, villageId, settings.GreedyAugments ? owner.AugmentStore : new MemoryAugmentStateStore());
                _board.MergeRules = new MergeRules(_db) { Modifiers = _augments, Random = new SeededRandom(settings.Seed * 31 + 1) };
                _gen = new GeneratorService(_db, _board, owner.Energy, () => owner.Time.Now, villageId,
                    owner.GeneratorStore, _augments)
                {
                    Random = new SeededRandom(settings.Seed * 31 + 2),
                    PieceStore = owner.Pieces,
                };
                _chestRng = new SeededRandom(settings.Seed * 31 + 5);
                _orders = new OrderService(_db, villageId, _board, owner.Energy, owner.Gold)
                {
                    RewardModifiers = _augments,
                    RequirementModifiers = _augments,
                    ReturnModifiers = _augments,
                };
                _restore = new RestoreService(_db, _orders) { StageRewardModifiers = _augments };
                _villageId = villageId;
                _rng = new Random(settings.Seed * 31 + 3);
                // 12-09: 앞 마을에서 고친 집(그 집 생산기)은 보드에 남는다 — 게임은 저장된 로비 기록을 읽지만
                // 에디터 테스트에서는 빈 기록이라, 앞 마을 체인 이야기 주문이 열리지 않고 랜덤 주문으로만 채워졌다.
                if (!owner.HomeDoneByVillage.TryGetValue(villageId, out _homeDone))
                    owner.HomeDoneByVillage[villageId] = _homeDone = new HashSet<string>();
                _prevBoardSource = HomeProgress.BoardSource;
                HomeProgress.BoardSource = v => owner.HomeDoneByVillage.TryGetValue(v, out var d) ? d : new HashSet<string>();
                // 12-04: 주민 주문은 집을 고친 뒤부터, 증강 건물 수리 수는 이 자동 플레이가 센다.
                _orders.Progress.Eligible = o => HomeProgress.IsOrderEligible(_db, _villageId, o, _homeDone);
                // 12-06 4단계: 게임과 같이 이야기 주문 뒤 빈자리는 주민 풀 랜덤 주문
                if (_db.NpcOrders != null)
                    _orders.Progress.RandomOrders = new RandomOrderMaker(_db, villageId)
                    {
                        Random = new SeededRandom(settings.Seed * 31 + 4),
                        IsNpcHere = npc => _db.Homes == null || _db.Homes.IsResidentActive(_villageId, npc, _homeDone),
                        AvailableChains = () => HomeProgress.AvailableChains(_db, _villageId, _homeDone),
                    };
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

                // 12-06: 시작 아이템은 게임 처음(첫 마을)에만 놓인다
                if (_db.Villages.Count > 0 && _db.Villages[0].VillageId == villageId)
                    _result.StartItemProductionEquivalent = _db.StartBoard.StartItems.Sum(s => (1 << (s.Item.Tier - 1)) * s.Count);
            }

            public void Dispose()
            {
                _orders.OrderCompleted -= OnOrderCompleted;
                AugmentTriggerService.SpecialRepairCounter = _prevSpecialCounter;
                HomeProgress.BoardSource = _prevBoardSource;
                _owner.Log.DetachAll();
                _completion.Dispose();
                _triggers.Dispose();
                _restore.Dispose();
                _gen.Dispose();
            }

            public void Play()
            {
                _result.StartEnergy = _owner.Energy.Current;
                _result.StartEmptyCells = _board.EmptyCount;
                foreach (var p in _board.Pieces())
                    if (p.Value.IsItem)
                    {
                        _result.StartItemsByChain.TryGetValue(p.Value.Item.ChainId, out int n);
                        _result.StartItemsByChain[p.Value.Item.ChainId] = n + 1;
                    }
                int goldStart = _owner.Gold.Amount;

                _orders.StartVillage();
                _triggers.EnterVillage();
                RecordNewTriggers();

                for (int step = 0; step < MaxSteps; step++)
                {
                    if (_board.EmptyCount < _result.MinEmptyCells) _result.MinEmptyCells = _board.EmptyCount;
                    Act();
                    HandleAugments();
                    if (TryAssemble()) continue; // 12-10 가십하버식: 생산기 조각부터 조립
                    if (TryCollectReward()) continue; // 12-10 상자 속 코인·에너지는 바로 줍는다
                    if (_board.EmptyCount <= 3 && TryFreeAnySealed()) continue; // 12-10 칸이 모자라면 묶인 재료부터 푼다 (풀면 1칸 빔)
                    if (TryRepairHome())
                    {
                        if (_result.Completed) break;
                        continue;
                    }

                    int focus = PickFocusOrder();
                    if (focus <= 0)
                    {
                        _result.FailReason = "만들 수 있는 열린 주문이 없다 (생산기 잠김): " + StuckDetail();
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
                    if (_settings.Skill == QaSkill.Expert && TryOpenSealed(focus)) continue;
                    if (_settings.Skill == QaSkill.Beginner && TryWastedTap()) continue;
                    if (!StepToward(focus))
                    {
                        // 12-10: 보드가 꽉 차 새 생산기(하우징에서 올라올 생산기 등)가 놓이지 못하면 탭할 생산기가 없어 여기로 온다.
                        // 플레이어처럼 남는 아이템을 머지·정리해 칸을 비우고 다시 해 본다 (비울 게 없으면 진짜 막힘).
                        if (_board.EmptyCount == 0 && FreeCell()) continue;
                        // 12-10 가십하버식: 묶인 재료 칸을 같은 아이템으로 풀면 칸이 하나 빈다 (사람도 보드가 차면 이렇게 정리한다).
                        if (_board.EmptyCount == 0 && TryFreeAnySealed()) continue;
                        _result.FailReason = $"주문 {focus} 를 만들 행동이 없다 (보드 가득 등)";
                        break;
                    }
                }
                if (!_result.Completed && _result.FailReason == null) _result.FailReason = "단계 한도 초과";
                // 로비로 나가며 마을 데이터를 지운 것으로 표시 (이 자동 플레이는 서비스를 통째로 버린다).
                if (_result.Completed) _owner.Progress.MarkCleanupDone(_augments.VillageId);

                _result.EndEnergy = _owner.Energy.Current;
                _result.SessionAtEnd = _owner.SessionIndex;
                _result.EndEmptyCells = _board.EmptyCount;
                _result.EndLockedCells = _board.LockedCount;
                _result.GoldEarned = _owner.Gold.Amount - goldStart;
                _result.SelectedAugments.AddRange(_augments.SelectedIds);
            }

            // ───── 증강 ─────

            private void OnOrderCompleted(OrderCompletedEvent e)
            {
                _result.CompletionOrder.Add(e.OrderNo);
                if (_result.FirstDeliveryGameSec < 0d)
                {
                    _result.FirstDeliveryGameSec = _result.TotalGameSec;
                    _result.FirstDeliveryTaps = _result.SuccessfulTaps;
                }
                if (e.HasUnlock) _gen.OnOrderCompleted(e.OrderNo);
                // 4차 보물상자 (BoardScreenController.GrantOrderChest 와 같은 규칙)
                if (e.Order != null && e.Order.IsRandom)
                {
                    if (++_owner.RandomOrdersSinceChest >= TreasureChests.RandomOrdersPerChest)
                    {
                        _owner.RandomOrdersSinceChest = 0;
                        GrantChest(ChestGrade.Wood);
                    }
                }
                else if (e.Order != null && e.OrderNo == _db.GetOrders(_villageId).Where(o => !o.IsRandom).Select(o => o.OrderNo).DefaultIfEmpty(0).Max())
                    GrantChest(ChestGrade.Wood);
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
                    if (_settings.GreedyAugments)
                    {
                        PickGreedy(request.Sequence);
                        continue;
                    }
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

            private void PickGreedy(int sequence)
            {
                var shown = _triggers.OpenCurrent(new SeededRandom(_settings.Seed * 101 + sequence * 7 + _db.Villages.TakeWhile(v => v.VillageId != _villageId).Count() * 13));
                if (shown.Count == 0) throw new InvalidOperationException($"{_villageId} 증강 화면 #{sequence}: 후보가 없다");
                var best = shown.OrderByDescending(a => QaGreedyAugments.Score(_db, a, _gen)).First();
                var r = _triggers.Choose(best.AugId);
                if (r != AugmentSelectResult.Selected) throw new InvalidOperationException($"{best.AugId} 선택 실패: {r}");
                if (!_augments.IsEquipped(best.AugId))
                {
                    // 칸이 찼다 → 지금 가장 약한 장착 증강보다 좋으면 바꾼다 (게임의 "바꿀 증강 고르기")
                    var weakest = _augments.Equipped.OrderBy(a => QaGreedyAugments.Score(_db, a, _gen)).FirstOrDefault();
                    if (weakest != null && QaGreedyAugments.Score(_db, best, _gen) > QaGreedyAugments.Score(_db, weakest, _gen))
                        _augments.Equip(best.AugId, weakest.AugId);
                }
            }

            // ───── 보물상자·생산기 업그레이드 (4차) ─────

            private void GrantChest(ChestGrade grade)
            {
                var chest = TreasureChests.Roll(grade, "qa", _chestRng);
                int pieces = chest.Pieces;
                // 12-11 상자 속 에너지 조각: 봇은 보드에 놓는 대신 바로 받는다 (사람도 곧 탭해서 받는다)
                if (chest.EnergyTotal > 0) { _owner.Energy.Grant(chest.EnergyTotal); _result.ChestEnergy += chest.EnergyTotal; }
                Materials.Add(_owner.Pieces, GeneratorLevels.PieceMaterialId, pieces);
                _result.ChestPieces += pieces;
                UpgradeGenerators();
            }

            /// <summary>
            /// 조각이 되는 대로 올린다 (빨간 점을 보고 누르는 플레이어). 열린 주문에 많이 쓰이는 체인의 생산기부터, 같으면 낮은 레벨부터.
            /// </summary>
            private void UpgradeGenerators()
            {
                if (!_settings.UpgradeGenerators) return;
                var need = new Dictionary<string, int>();
                foreach (var o in _orders.Progress.OpenOrders)
                    foreach (var r in o.Req)
                    {
                        need.TryGetValue(r.Item.ChainId, out int c);
                        need[r.Item.ChainId] = c + r.Count;
                    }
                for (int guard = 0; guard < 20; guard++)
                {
                    var pick = _gen.GeneratorIds.Where(g => _gen.CanUpgrade(g) && _board.Pieces().Any(p => p.Value.IsGenerator && p.Value.GenId == g)) // 하우징에 있는 생산기는 올리지 않는다
                        .OrderByDescending(g => need.TryGetValue(_db.GetGenerator(g)?.ChainId ?? "", out int c) ? c : 0)
                        .ThenBy(_gen.GetLevel)
                        .FirstOrDefault();
                    if (pick == null || !_gen.TryUpgrade(pick)) return;
                    _result.Upgrades.Add($"{pick}→{_gen.GetLevel(pick)}");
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
                if (!string.IsNullOrEmpty(row.Zone)) _board.UnlockZone(row.Zone); // 12-10 보드 구역
                _orders.Progress.Refill();
                if (row.Role == HomeTaskRole.Augment)
                {
                    _triggers.EnterVillage(); // 보드 입장 때처럼 special:n 을 따라잡는다
                    RecordNewTriggers();
                    GrantChest(ChestGrade.Wood); // 4차: 증강 건물 = 나무 상자
                }
                if (row.Role == HomeTaskRole.Unlock && _restore.CompleteVillage())
                {
                    _result.Completed = true;
                    _result.ThickFogOpened = _fogCells.Count(c => !_board.IsLocked(c));
                    GrantChest(ChestGrade.Silver); // 4차: 마을 완료 = 은 상자
                }
                return true;
            }

            // ───── 주문 ─────

            private int PickFocusOrder()
            {
                var open = _orders.Progress.OpenOrderNos;
                if (_settings.Skill == QaSkill.Beginner)
                {
                    var can = open.Where(CanMake).ToList();
                    return can.Count == 0 ? 0 : can[_rng.Next(can.Count)];
                }
                if (_settings.Skill == QaSkill.Expert)
                    return open.Where(CanMake).OrderBy(EstimatedTaps).ThenBy(n => n).FirstOrDefault();
                IEnumerable<int> ordered = _settings.OrderPolicy == QaOrderPolicy.HighestFirst
                    ? open.OrderByDescending(n => n)
                    : open.OrderBy(n => n);
                foreach (int no in ordered)
                    if (CanMake(no)) return no;
                return 0;
            }

            /// <summary>요구 아이템이 이미 보드에 있거나, 그 체인을 내는 생산기가 해금돼 있다.</summary>
            /// <summary>막혔을 때 원인 확인용: 열린 주문·요구 아이템, 골드, 고친 곳 (12-06).</summary>
            private string StuckDetail()
            {
                var orders = string.Join(" / ", _orders.Progress.OpenOrderNos.Select(no =>
                {
                    var o = _orders.Progress.GetOrder(no);
                    return $"{no}:" + string.Join("+", _orders.GetRequirements(o).Select(r =>
                        $"{r.Item.ChainId}{r.Item.Tier}x{r.Count}{(FindGenerator(r.Item.ChainId) == null && !_orders.HasOnBoard(r) ? "(생산기 없음)" : "")}"));
                }));
                return $"열린 주문 [{orders}], 골드 {_owner.Gold.Amount}, 고친 곳 [{string.Join(",", _homeDone)}]";
            }

            /// <summary>12-10: 같은 생산기 조각 2개가 있으면 겹쳐 생산기로 만든다 (튜토리얼 첫 행동).</summary>
            private bool TryAssemble()
            {
                var pieces = _board.Pieces().Where(p => p.Value.IsFragment).ToList();
                foreach (var a in pieces)
                    foreach (var b in pieces)
                        if (!a.Key.Equals(b.Key) && BoardPiece.AreMatchingFragments(a.Value, b.Value))
                            return _board.Drop(a.Key, b.Key) == BoardMoveResult.Merged;
                return false;
            }

            private bool CanMake(int orderNo)
            {
                var order = _orders.Progress.GetOrder(orderNo);
                foreach (var req in _orders.GetRequirements(order))
                {
                    if (_orders.HasOnBoard(req)) continue;
                    var chains = _db.ProducerChains(req.Item); // 12-09: 특제품은 레시피 두 재료의 생산기
                    if (chains.Count == 0 || chains.Any(c => FindGenerator(c) == null)) return false;
                }
                return true;
            }

            // ───── 봇 실력 (12-05) ─────

            /// <summary>행동 1번에 드는 시간만큼 시계를 움직인다 (그동안 에너지·쿨타임이 돈다).</summary>
            private void Act()
            {
                // 12-10 접속 세션: 앉는 시간이 다 됐으면 나갔다가 다시 들어온다.
                if (_settings.SessionPlayGameSec > 0d && _owner.SessionElapsedGameSec >= _settings.SessionPlayGameSec)
                    LeaveSession(false);
                double a = _settings.ActionGameSec;
                if (a <= 0d) return;
                _result.ActionGameSec += a;
                _owner.WaitGameSeconds(a);
            }

            /// <summary>12-10 접속 세션: 나갔다가 다시 들어온다. 나가 있는 시간은 마을 시간(TotalGameSec)에 넣지 않는다.</summary>
            private void LeaveSession(bool byEnergy)
            {
                _result.SessionBreaks++;
                if (byEnergy) _result.SessionBreaksByEnergy++;
                _owner.LeaveAndReturn(_settings.SessionGapGameSec);
            }

            /// <summary>이 주문을 끝내려면 1단계 생산이 몇 번 더 필요한지 (보드에 있는 건 뺀다).</summary>
            private int EstimatedTaps(int orderNo)
            {
                int taps = 0;
                foreach (var req in _orders.GetRequirements(_orders.Progress.GetOrder(orderNo)))
                    taps += Math.Max(0, req.Count - _orders.CountOnBoard(req.Item)) * TapsFor(req.Item);
                return taps;
            }

            /// <summary>1단계부터 만드는 데 드는 생산 횟수. 특제품은 두 재료의 합 (12-09).</summary>
            private int TapsFor(ItemRef item)
            {
                var recipe = RecipeTable.IsSpecial(item) ? _db.Recipes?.FindByOutput(item) : null;
                if (recipe != null) return TapsFor(recipe.InA) + TapsFor(recipe.InB);
                return 1 << Math.Max(0, item.Tier - 1);
            }

            /// <summary>보드에 같은 아이템이 있는 묶인 칸을 하나 푼다 (주문 수요는 따지지 않음, 보드가 찼을 때만).</summary>
            private bool TryFreeAnySealed()
            {
                foreach (var seal in _board.SealedCells().ToList())
                {
                    var from = _board.Pieces().FirstOrDefault(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(seal.Value));
                    if (from.Value == null) continue;
                    if (_board.Drop(from.Key, seal.Key) != BoardMoveResult.Merged) continue;
                    _result.SealedOpened++;
                    return true;
                }
                return false;
            }

            /// <summary>
            /// 보드의 코인·에너지 수집 조각을 처리한다. 12-11: 같은 조각 2개가 있으면 먼저 머지한다
            /// (가십하버 비율이라 2+2 → 6 처럼 합칠수록 이득 — 사람도 합친 뒤 줍는다). 짝이 없으면 하나 줍는다.
            /// </summary>
            private bool TryCollectReward()
            {
                var rewards = _board.Pieces().Where(p => BoardRewards.IsReward(p.Value)).ToList();
                foreach (var a in rewards)
                    foreach (var b in rewards)
                        if (!a.Key.Equals(b.Key) && BoardRewards.TryMerge(a.Value.Item, b.Value.Item, out _)
                            && _board.Drop(a.Key, b.Key) == BoardMoveResult.Merged)
                        {
                            _result.RewardsMerged++;
                            return true;
                        }
                var hit = rewards.FirstOrDefault();
                if (hit.Value == null) return false;
                if (!BoardRewards.Collect(_board, hit.Key, _owner.Energy, _owner.Gold, out _)) return false;
                _result.RewardsCollected++;
                return true;
            }

            /// <summary>고수: 주문에 안 쓰는 같은 아이템이 보드에 있으면 회색 아이템 칸에 머지해 연다.</summary>
            private bool TryOpenSealed(int focus)
            {
                var demand = new Dictionary<ItemRef, int>();
                foreach (int no in _orders.Progress.OpenOrderNos)
                    foreach (var r in _orders.GetRequirements(_orders.Progress.GetOrder(no)))
                        demand[r.Item] = (demand.TryGetValue(r.Item, out var n) ? n : 0) + r.Count;
                foreach (var seal in _board.SealedCells().ToList())
                {
                    int need = demand.TryGetValue(seal.Value, out var d) ? d : 0;
                    // 칸을 열면 한 단계 위 아이템이 생기니, 그 아이템이 주문에 쓰이면 하나 써도 된다.
                    var up = new ItemRef(seal.Value.ChainId, seal.Value.Tier + 1);
                    bool upUseful = demand.ContainsKey(up) && _orders.CountOnBoard(up) < demand[up];
                    if (_orders.CountOnBoard(seal.Value) <= need && !(upUseful && _orders.CountOnBoard(seal.Value) > 0)) continue;
                    var from = _board.Pieces().FirstOrDefault(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(seal.Value)).Key;
                    if (_board.Drop(from, seal.Key) != BoardMoveResult.Merged) continue;
                    _result.SealedOpened++;
                    return true;
                }
                return false;
            }

            /// <summary>초보: 빈칸이 넉넉하면 가끔 주문과 상관없는 생산기를 누른다 (에너지 낭비·보드 어지럽힘).</summary>
            private bool TryWastedTap()
            {
                if (_board.EmptyCount < 8 || _owner.Energy.Current <= 0 || _rng.NextDouble() >= _settings.WastedTapChance) return false;
                var ready = _gen.GeneratorIds.Where(g => _gen.IsUnlocked(g) && _gen.GetCooldownRemainingSec(g) <= 0d).ToList();
                if (ready.Count == 0) return false;
                if (_gen.Tap(ready[_rng.Next(ready.Count)]) != ProduceResult.Produced) return false;
                _result.SuccessfulTaps++;
                _result.WastedTaps++;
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
                if (RecipeTable.IsSpecial(item)) return MakeSpecial(item, demand);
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

            /// <summary>
            /// 특제품 (12-09 이종머지): 레시피 두 재료가 주문에 안 쓰이는 몫으로 보드에 있으면 겹친다.
            /// 없으면 모자란 재료부터 만든다. 재료가 주문에도 쓰이면 그 몫은 남긴다.
            /// </summary>
            private bool MakeSpecial(ItemRef item, Dictionary<ItemRef, int> demand)
            {
                var recipe = _db.Recipes?.FindByOutput(item);
                if (recipe == null) return false;
                var a = FreeCellOf(recipe.InA, demand);
                if (a == null) return Make(recipe.InA, WithDemand(demand, recipe.InA));
                var b = FreeCellOf(recipe.InB, demand);
                if (b == null) return Make(recipe.InB, WithDemand(demand, recipe.InB));
                if (_board.Drop(a.Value, b.Value) != BoardMoveResult.Merged) return false;
                _result.CrossMerges++;
                return true;
            }

            /// <summary>주문 몫을 빼고도 남는 item 한 칸 (없으면 null).</summary>
            private UnityEngine.Vector2Int? FreeCellOf(ItemRef item, Dictionary<ItemRef, int> demand)
            {
                int reserved = demand.TryGetValue(item, out var n) ? n : 0;
                var cells = _board.Pieces().Where(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(item)).Select(p => p.Key).ToList();
                return cells.Count > reserved ? cells[reserved] : (UnityEngine.Vector2Int?)null;
            }

            /// <summary>재료를 만들 때는 그 재료 몫 1개를 더 잡아 둔다 (아래 단계 머지가 재료를 먹지 않게).</summary>
            private static Dictionary<ItemRef, int> WithDemand(Dictionary<ItemRef, int> demand, ItemRef item)
            {
                var d = new Dictionary<ItemRef, int>(demand);
                d[item] = (d.TryGetValue(item, out var n) ? n : 0) + 1;
                return d;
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
                        // 12-10 접속 세션: 에너지가 0 이면 기다리지 않고 나간다 (방금 들어온 참이면 기다린다 — 들락날락 방지).
                        if (_settings.SessionPlayGameSec > 0d && _owner.SessionElapsedGameSec >= 60d)
                        {
                            LeaveSession(true);
                            return true;
                        }
                        double dt = _owner.Energy.SecondsUntilNextRegen;
                        _result.EnergyWaitGameSec += Math.Max(0d, dt);
                        _owner.WaitGameSeconds(dt);
                        return true;
                    }
                    case ProduceResult.BoardFull:
                        return FreeCell();
                    default:
                        return false;
                }
            }

            /// <summary>
            /// 보드가 가득 찼을 때 플레이어처럼 칸을 비운다 (12-08 마을 5 초안: 마을을 여러 개 거치면 앞 마을 아이템이 쌓인다).
            /// 1) 열린 주문에 안 쓰는 같은 아이템 2개를 머지 (칸 1개가 빈다) 2) 그래도 없으면 안 쓰는 아이템을 버린다
            /// — 보드에 생산기가 없는 체인부터, 낮은 단계부터. 비웠으면 true.
            /// </summary>
            private bool FreeCell()
            {
                var needed = new HashSet<ItemRef>();
                foreach (var o in _orders.Progress.OpenOrders)
                    foreach (var r in _orders.GetRequirements(o))
                    {
                        var recipe = RecipeTable.IsSpecial(r.Item) ? _db.Recipes?.FindByOutput(r.Item) : null;
                        foreach (var item in recipe != null ? new[] { r.Item, recipe.InA, recipe.InB } : new[] { r.Item })
                            for (int t = 1; t <= item.Tier; t++) needed.Add(new ItemRef(item.ChainId, t));
                    }
                var spare = _board.Pieces().Where(p => p.Value.IsItem && !needed.Contains(p.Value.Item)).ToList();
                var pair = spare.GroupBy(p => p.Value.Item)
                    .Where(g => g.Count() >= 2 && !RecipeTable.IsSpecial(g.Key) && g.Key.Tier < _db.GetMaxTier(g.Key.ChainId))
                    .OrderBy(g => g.Key.Tier)
                    .FirstOrDefault();
                if (pair != null)
                {
                    var cells = pair.Take(2).Select(p => p.Key).ToList();
                    if (_board.Drop(cells[0], cells[1]) == BoardMoveResult.Merged)
                    {
                        _result.FreedByMerge++;
                        return true;
                    }
                }
                var onBoard = new HashSet<string>(_gen.GeneratorIds.Where(g => _board.Pieces().Any(p => p.Value.IsGenerator && p.Value.GenId == g))
                    .Select(g => _db.GetGenerator(g)?.ChainId));
                var victim = spare.OrderBy(p => onBoard.Contains(p.Value.Item.ChainId) ? 1 : 0).ThenBy(p => p.Value.Item.Tier).FirstOrDefault();
                // 12-10 가십하버식(묶인 재료가 칸을 차지): 남는 게 없으면 다시 만들기 쉬운 가장 낮은 단계를 버린다 (사람은 팔거나 인벤토리에 넣는다).
                if (victim.Value == null)
                    victim = _board.Pieces().Where(p => p.Value.IsItem && !p.Value.IsBubble && !RecipeTable.IsSpecial(p.Value.Item))
                        .OrderBy(p => p.Value.Item.Tier).FirstOrDefault();
                if (victim.Value == null) return false;
                _board.Remove(victim.Key);
                _result.Discarded++;
                return true;
            }
        }
    }

    /// <summary>
    /// 욕심쟁이 증강 점수 (12-06 5단계). 마을 시간을 얼마나 줄일지 대충 매긴 값 — 큰 것을 고른다.
    /// 생산기가 아직 없으면(해금 후 적용) 절반만 친다.
    /// </summary>
    public static class QaGreedyAugments
    {
        public static float Score(GameDatabase db, AugmentRow a, GeneratorService gen)
        {
            if (a == null) return 0f;
            float w;
            switch (a.EffectType)
            {
                case EffectTypes.CooldownDown: w = 1.2f * a.Value; break;      // 쿨타임 대기가 가장 길다
                case EffectTypes.CapacityUp: w = 6f * a.Value; break;
                case EffectTypes.BonusOutput: w = 1.0f * a.Value; break;
                case EffectTypes.GoldUp: w = 1.0f * a.Value; break;
                case EffectTypes.MergeLuck: w = 1.5f * a.Value; break;
                case EffectTypes.OrderDiscount: w = 20f * a.Value; break;
                case EffectTypes.ReturnOnDeliver: w = 7f * a.Value; break;
                case EffectTypes.ExtraRecipe: w = 15f * a.Value; break;
                case EffectTypes.StageGoldUp: w = 0.3f * a.Value; break;
                default: w = a.Value; break;
            }
            if (a.Target == AugmentRow.Wildcard) w *= 1.3f; // 모든 생산기·체인
            if (!string.IsNullOrEmpty(a.RequiresGen) && gen != null && !gen.IsUnlocked(a.RequiresGen)) w *= 0.5f;
            return w;
        }
    }
}
