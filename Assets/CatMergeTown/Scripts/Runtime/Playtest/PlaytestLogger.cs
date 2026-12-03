using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Restore;
using CatMergeTown.Timing;
using UnityEngine;

namespace CatMergeTown.Playtest
{
    /// <summary>
    /// 테스트 로그 기록기 (볼륨 §2 "테스트 로그", 레벨 §6 "효율 증강 2개 → 필요 생산 횟수 10% 이상 감소" 확인용).
    /// 마을 1번 플레이마다 다음을 기기에 남긴다:
    /// - 생산기별 생산 성공 횟수 (GeneratorService.Produced).
    /// - 에너지 0 상태 지속 시간: 에너지가 0 이 된 순간 ~ 0 보다 커진 순간. 자연 회복으로 벗어나면 회복 시각(0 이 된 순간의
    ///   "다음 회복까지 남은 시간"으로 계산)에 끝난 것으로 본다 — 화면이 값을 늦게 읽어도 길어지지 않는다.
    /// - 쿨타임 대기 시간: 생산량을 다 써서 쿨타임에 들어간 순간 ~ 다시 충전(쿨타임 종료 시각, 광고면 광고 시각).
    /// - 증강 화면마다 제시 후보 ID·리롤 여부(리롤 후보)·선택 ID.
    /// 시간은 게임 초(GameTime)다. 앱을 꺼도 열린 구간은 저장되고 다시 켜면 이어서 잰다.
    /// 출시 빌드는 기록하지 않는다 (Shared = null).
    /// </summary>
    public sealed class PlaytestLogger
    {
        private readonly IPlaytestLogStore _store;
        private readonly Func<double> _now;
        private readonly Func<DateTime> _utcNow;

        private GeneratorService _generators;
        private EnergyService _energy;
        private AugmentTriggerService _augments;
        private RestoreService _restore;
        private bool _evaluatingEnergy;

        public PlaytestLogData Data { get; private set; }

        /// <summary>지금 기록 중인 마을 플레이. BeginVillage 전에는 null.</summary>
        public VillageRunLog Current { get; private set; }

        /// <summary>기록이 바뀌었다 (디버그 표시용).</summary>
        public event Action Changed;

        public PlaytestLogger(IPlaytestLogStore store, Func<double> now, Func<DateTime> utcNow = null)
        {
            _store = store ?? new MemoryPlaytestLogStore();
            _now = now ?? throw new ArgumentNullException(nameof(now));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            Data = _store.TryLoad(out var saved) && saved != null ? saved : new PlaytestLogData();
            if (Data.runs == null) Data.runs = new List<VillageRunLog>();
        }

        // ───────── 기본 인스턴스 (개발·QA 빌드) ─────────

        private static PlaytestLogger _shared;

        /// <summary>
        /// 기기 저장 기록기. 개발·QA 빌드의 플레이 중에만 있다 (출시 빌드·에디터 편집 모드는 null).
        /// </summary>
        public static PlaytestLogger Shared
        {
            get
            {
                if (_shared != null) return _shared;
                if (!Application.isPlaying || !BuildFlavor.IsDevOrQa) return null;
                _shared = new PlaytestLogger(new FilePlaytestLogStore(), () => GameTime.Now);
                return _shared;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _shared = null;

        // ───────── 마을 시작·끝 ─────────

        /// <summary>
        /// 마을 연결 시 부른다. 이 마을의 끝나지 않은 기록이 있으면 이어서 쓰고(앱 재시작), 없으면 새 기록을 만든다.
        /// 다른 서비스 연결은 Attach* 로 한다.
        /// </summary>
        public VillageRunLog BeginVillage(string villageId)
        {
            DetachAll();
            var last = Data.runs.LastOrDefault(r => r.villageId == villageId);
            if (last != null && !last.completed)
            {
                Current = last;
            }
            else
            {
                Current = new VillageRunLog
                {
                    villageId = villageId,
                    runNo = Data.runs.Count(r => r.villageId == villageId) + 1,
                    startedUtc = _utcNow().ToString("o", CultureInfo.InvariantCulture),
                    startGameSec = _now(),
                };
                Data.runs.Add(Current);
            }
            Save();
            return Current;
        }

        /// <summary>구독을 모두 푼다 (마을 화면을 떠날 때). 열린 구간은 닫지 않고 저장한다 (다시 연결하면 이어서 잰다).</summary>
        public void DetachAll()
        {
            AttachGenerators(null);
            AttachEnergy(null);
            AttachAugments(null);
            AttachRestore(null);
        }

        /// <summary>마을 완료: 열린 구간을 지금 닫고 완료로 표시한다. 이후 같은 마을을 다시 시작하면 새 기록이 된다.</summary>
        public void CompleteVillage()
        {
            var run = Current;
            if (run == null || run.completed) return;
            double now = _now();
            if (run.IsEnergyZeroOpen) CloseEnergyZero(run, now);
            foreach (var c in run.cooldowns.Where(c => c.IsOpen)) CloseCooldown(c, Math.Min(now, c.openEndsAt), false);
            run.completed = true;
            run.completedGameSec = now;
            Save();
        }

        /// <summary>기록을 모두 지운다 (디버그 메뉴). 연결 중인 마을은 새 기록으로 다시 시작한다.</summary>
        public void ClearAll()
        {
            string village = Current?.villageId;
            Data = new PlaytestLogData();
            Current = null;
            _store.Clear();
            if (village == null)
            {
                Changed?.Invoke();
                return;
            }
            var gen = _generators;
            var energy = _energy;
            var aug = _augments;
            var restore = _restore;
            BeginVillage(village);
            AttachGenerators(gen);
            AttachEnergy(energy);
            AttachAugments(aug);
            AttachRestore(restore);
        }

        /// <summary>매 프레임(또는 가끔) 부른다: 에너지 자연 회복·쿨타임 종료를 반영한다.</summary>
        public void Tick()
        {
            EvaluateEnergy();
            if (_generators == null || Current == null) return;
            foreach (var c in Current.cooldowns.Where(c => c.IsOpen).ToList())
                _generators.GetRemaining(c.genId); // 쿨타임이 끝났으면 Refilled 가 온다
        }

        // ───────── 연결 ─────────

        /// <summary>생산기 서비스 연결 (같은 인스턴스면 아무것도 하지 않는다. null = 해제).</summary>
        public void AttachGenerators(GeneratorService service)
        {
            if (ReferenceEquals(service, _generators)) return;
            if (_generators != null)
            {
                _generators.Produced -= OnProduced;
                _generators.CooldownStarted -= OnCooldownStarted;
                _generators.Refilled -= OnRefilled;
                _generators.EnergyShortage -= OnEnergyShortage;
            }
            _generators = service;
            if (service == null || Current == null) return;
            service.Produced += OnProduced;
            service.CooldownStarted += OnCooldownStarted;
            service.Refilled += OnRefilled;
            service.EnergyShortage += OnEnergyShortage;

            // 재시작 복원: 저장된 열린 쿨타임을 지금 상태와 맞춘다.
            double now = _now();
            bool changed = false;
            foreach (var genId in service.GeneratorIds)
            {
                service.GetRemaining(genId); // 끝났으면 Refilled → 닫힘
                var log = Current.GetCooldown(genId);
                bool cooling = service.IsCoolingDown(genId);
                if (log != null && log.IsOpen && !cooling)
                {
                    CloseCooldown(log, Math.Min(now, log.openEndsAt), false);
                    changed = true;
                }
                else if (cooling && (log == null || !log.IsOpen))
                {
                    // 기록 전에 시작된 쿨타임 (로그 초기화 등): 지금부터 잰다.
                    log = Current.GetOrAddCooldown(genId);
                    log.openSince = now;
                    log.openEndsAt = now + service.GetCooldownRemainingSec(genId);
                    changed = true;
                }
            }
            if (changed) Save();
        }

        public void AttachEnergy(EnergyService energy)
        {
            if (ReferenceEquals(energy, _energy)) return;
            if (_energy != null) _energy.Changed -= OnEnergyChanged;
            _energy = energy;
            if (energy == null || Current == null) return;
            energy.Changed += OnEnergyChanged;
            EvaluateEnergy();
        }

        public void AttachAugments(AugmentTriggerService triggers)
        {
            if (ReferenceEquals(triggers, _augments)) return;
            if (_augments != null)
            {
                _augments.CandidatesPresented -= OnCandidatesPresented;
                _augments.RequestResolved -= OnAugmentResolved;
            }
            _augments = triggers;
            if (triggers == null || Current == null) return;
            triggers.CandidatesPresented += OnCandidatesPresented;
            triggers.RequestResolved += OnAugmentResolved;
        }

        public void AttachRestore(RestoreService restore)
        {
            if (ReferenceEquals(restore, _restore)) return;
            if (_restore != null) _restore.VillageCompleted -= OnVillageCompleted;
            _restore = restore;
            if (restore == null || Current == null) return;
            restore.VillageCompleted += OnVillageCompleted;
        }

        // ───────── 생산 ─────────

        private void OnProduced(string genId, Vector2Int cell, ItemRef item)
        {
            var run = Current;
            if (run == null || run.completed) return;
            var p = run.GetOrAddProduction(genId);
            p.count++;
            if (item.Tier > GeneratorService.OutputTier) p.upperTierCount++;
            Save();
        }

        private void OnEnergyShortage(string genId)
        {
            var run = Current;
            if (run == null || run.completed) return;
            run.noEnergyTaps++;
            Save();
        }

        // ───────── 쿨타임 ─────────

        private void OnCooldownStarted(string genId, double endsAt)
        {
            var run = Current;
            if (run == null || run.completed) return;
            var log = run.GetOrAddCooldown(genId);
            double now = _now();
            if (log.IsOpen) CloseCooldown(log, Math.Min(now, log.openEndsAt), false);
            log.openSince = now;
            log.openEndsAt = endsAt;
            Save();
        }

        private void OnRefilled(string genId)
        {
            var run = Current;
            if (run == null || run.completed) return;
            var log = run.GetCooldown(genId);
            if (log == null || !log.IsOpen) return;
            double now = _now();
            bool byAd = now < log.openEndsAt;
            CloseCooldown(log, byAd ? now : log.openEndsAt, byAd);
            Save();
        }

        private static void CloseCooldown(CooldownWaitLog log, double end, bool byAd)
        {
            log.totalSec += Math.Max(0d, end - log.openSince);
            log.count++;
            if (byAd) log.adSkipCount++;
            log.openSince = -1d;
            log.openEndsAt = -1d;
        }

        // ───────── 에너지 0 ─────────

        private void OnEnergyChanged(int value) => EvaluateEnergy();

        private void EvaluateEnergy()
        {
            var run = Current;
            if (_energy == null || run == null || run.completed || _evaluatingEnergy) return;
            _evaluatingEnergy = true;
            try
            {
                int current = _energy.Current; // 자연 회복 반영 (Changed 가 다시 와도 막는다)
                double now = _now();
                if (current <= 0 && !run.IsEnergyZeroOpen)
                {
                    run.energyZeroOpenSince = now;
                    run.energyZeroOpenRegenAt = now + _energy.SecondsUntilNextRegen;
                    Save();
                }
                else if (current > 0 && run.IsEnergyZeroOpen)
                {
                    CloseEnergyZero(run, now);
                    Save();
                }
            }
            finally
            {
                _evaluatingEnergy = false;
            }
        }

        /// <summary>자연 회복으로 벗어났으면 회복 시각에, 보상 지급(주문·광고)이면 지금 닫는다 (더 이른 쪽).</summary>
        private static void CloseEnergyZero(VillageRunLog run, double now)
        {
            double end = run.energyZeroOpenRegenAt >= 0d ? Math.Min(now, run.energyZeroOpenRegenAt) : now;
            run.energyZeroSec += Math.Max(0d, end - run.energyZeroOpenSince);
            run.energyZeroCount++;
            run.energyZeroOpenSince = -1d;
            run.energyZeroOpenRegenAt = -1d;
        }

        // ───────── 증강 ─────────

        private void OnCandidatesPresented(AugmentRequest request, IReadOnlyList<string> ids, bool isReroll)
        {
            var run = Current;
            if (run == null || run.completed) return;
            var list = ids?.ToList() ?? new List<string>();
            var screen = FindOpenScreen(run, request.Sequence);
            if (screen == null)
            {
                run.augmentScreens.Add(new AugmentScreenLog
                {
                    sequence = request.Sequence,
                    trigger = FormatTrigger(request.Threshold),
                    isEntry = request.IsEntry,
                    openedGameSec = _now(),
                    candidateIds = list,
                    rerolled = isReroll,
                    rerollCount = isReroll ? 1 : 0,
                });
            }
            else if (isReroll)
            {
                screen.rerolled = true;
                screen.rerollCount++;
                screen.rerolls.Add(new AugmentCandidateSet { candidateIds = list });
            }
            else if (!screen.FinalCandidateIds.SequenceEqual(list))
            {
                // 저장된 후보와 다른 후보로 다시 열렸다 (드묾) — 보인 그대로 남긴다.
                screen.rerolls.Add(new AugmentCandidateSet { candidateIds = list });
            }
            else
            {
                return; // 같은 화면 다시 열기 (앱 재시작 복원)
            }
            Save();
        }

        private void OnAugmentResolved(AugmentRequest request, string augId)
        {
            var run = Current;
            if (run == null || run.completed) return;
            var screen = FindOpenScreen(run, request.Sequence);
            if (screen == null)
            {
                screen = new AugmentScreenLog
                {
                    sequence = request.Sequence,
                    trigger = FormatTrigger(request.Threshold),
                    isEntry = request.IsEntry,
                    openedGameSec = _now(),
                };
                run.augmentScreens.Add(screen);
            }
            screen.selectedId = augId ?? "";
            screen.resolved = true;
            screen.resolvedGameSec = _now();
            Save();
        }

        private static AugmentScreenLog FindOpenScreen(VillageRunLog run, int sequence) =>
            run.augmentScreens.LastOrDefault(s => s.sequence == sequence && !s.resolved);

        public static string FormatTrigger(AugmentThreshold t)
        {
            switch (t.Kind)
            {
                case AugmentTriggerKind.Entry: return "entry";
                case AugmentTriggerKind.AfterOrder: return "after_order:" + t.Value;
                case AugmentTriggerKind.SpecialRepair: return "special:" + t.Value;
                default: return t.Value + "%";
            }
        }

        // ───────── 마을 완료 ─────────

        private void OnVillageCompleted(VillageCompletedEvent e)
        {
            if (Current == null || Current.villageId != e.VillageId) return;
            CompleteVillage();
        }

        private void Save()
        {
            _store.Save(Data);
            Changed?.Invoke();
        }
    }
}
