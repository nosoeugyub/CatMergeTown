using System;
using System.Collections.Generic;
using System.Linq;

namespace CatMergeTown.Playtest
{
    /// <summary>
    /// 테스트 로그 전체 (볼륨 §2 "테스트 로그", 레벨 §6 수용 기준 확인용). JSON 으로 기기에 저장한다.
    /// 시간 값은 모두 게임 초(GameTime 기준 — 시간 배율이 반영된 1배 환산 초)다.
    /// </summary>
    [Serializable]
    public sealed class PlaytestLogData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        /// <summary>마을 플레이 기록 (시작 순서). 같은 마을을 다시 시작하면 새 기록이 붙는다.</summary>
        public List<VillageRunLog> runs = new List<VillageRunLog>();
    }

    /// <summary>마을 1번 플레이 기록 (시작 ~ 마을 완료).</summary>
    [Serializable]
    public sealed class VillageRunLog
    {
        public string villageId;

        /// <summary>이 마을의 몇 번째 기록인가 (1부터).</summary>
        public int runNo;

        /// <summary>기록 시작 시각 (기기 UTC, ISO 8601).</summary>
        public string startedUtc;

        public double startGameSec;

        public bool completed;
        public double completedGameSec;

        // ───────── 생산 ─────────

        /// <summary>생산기별 생산 성공 횟수 (생산기 탭 → ProduceResult.Produced).</summary>
        public List<GeneratorProductionLog> productions = new List<GeneratorProductionLog>();

        /// <summary>에너지가 모자라 생산하지 못한 탭 횟수.</summary>
        public int noEnergyTaps;

        // ───────── 에너지 0 대기 ─────────

        /// <summary>에너지 0 상태로 있던 시간 합 (게임 초, 닫힌 구간만).</summary>
        public double energyZeroSec;

        /// <summary>에너지 0 이 된 횟수 (닫힌 구간).</summary>
        public int energyZeroCount;

        /// <summary>진행 중인 에너지 0 구간 시작 (게임 초). 없으면 -1.</summary>
        public double energyZeroOpenSince = -1d;

        /// <summary>진행 중인 구간이 자연 회복으로 끝날 시각 (0 이 된 순간의 다음 회복 시각).</summary>
        public double energyZeroOpenRegenAt = -1d;

        // ───────── 쿨타임 대기 ─────────

        /// <summary>생산기별 쿨타임 대기 (쿨타임 시작 ~ 다시 충전).</summary>
        public List<CooldownWaitLog> cooldowns = new List<CooldownWaitLog>();

        // ───────── 증강 ─────────

        /// <summary>증강 화면마다 1개 (선택 순서).</summary>
        public List<AugmentScreenLog> augmentScreens = new List<AugmentScreenLog>();

        public int TotalProductions => productions.Sum(p => p.count);

        public double TotalCooldownWaitSec => cooldowns.Sum(c => c.totalSec);

        public bool IsEnergyZeroOpen => energyZeroOpenSince >= 0d;

        public GeneratorProductionLog GetOrAddProduction(string genId)
        {
            var p = productions.FirstOrDefault(x => x.genId == genId);
            if (p != null) return p;
            p = new GeneratorProductionLog { genId = genId };
            productions.Add(p);
            return p;
        }

        public int GetProductions(string genId) => productions.FirstOrDefault(x => x.genId == genId)?.count ?? 0;

        public CooldownWaitLog GetOrAddCooldown(string genId)
        {
            var c = cooldowns.FirstOrDefault(x => x.genId == genId);
            if (c != null) return c;
            c = new CooldownWaitLog { genId = genId };
            cooldowns.Add(c);
            return c;
        }

        public CooldownWaitLog GetCooldown(string genId) => cooldowns.FirstOrDefault(x => x.genId == genId);

        /// <summary>선택한 증강 ID (화면 순서, 건너뛴 화면 제외).</summary>
        public List<string> SelectedAugmentIds =>
            augmentScreens.Where(s => !string.IsNullOrEmpty(s.selectedId)).Select(s => s.selectedId).ToList();
    }

    [Serializable]
    public sealed class GeneratorProductionLog
    {
        public string genId;
        public int count;

        /// <summary>그중 1단계보다 높은 아이템이 나온 횟수 (bonus_output).</summary>
        public int upperTierCount;
    }

    [Serializable]
    public sealed class CooldownWaitLog
    {
        public string genId;

        /// <summary>쿨타임 대기 합 (게임 초, 닫힌 구간만).</summary>
        public double totalSec;

        /// <summary>끝난 쿨타임 횟수.</summary>
        public int count;

        /// <summary>그중 광고(쿨타임 초기화)로 일찍 끝난 횟수.</summary>
        public int adSkipCount;

        /// <summary>진행 중인 쿨타임 시작 (게임 초). 없으면 -1.</summary>
        public double openSince = -1d;

        /// <summary>진행 중인 쿨타임이 끝날 시각.</summary>
        public double openEndsAt = -1d;

        public bool IsOpen => openSince >= 0d;
    }

    /// <summary>증강 화면 1번.</summary>
    [Serializable]
    public sealed class AugmentScreenLog
    {
        /// <summary>이 마을에서 몇 번째 증강 선택인가 (1부터).</summary>
        public int sequence;

        /// <summary>등장 기준 (entry / after_order:n / n%).</summary>
        public string trigger;

        public bool isEntry;

        public double openedGameSec;

        /// <summary>처음 제시된 후보 aug_id (표시 순서).</summary>
        public List<string> candidateIds = new List<string>();

        public bool rerolled;

        /// <summary>이 화면에서 쓴 리롤 횟수.</summary>
        public int rerollCount;

        /// <summary>리롤로 새로 제시된 후보 (리롤마다 1개).</summary>
        public List<AugmentCandidateSet> rerolls = new List<AugmentCandidateSet>();

        /// <summary>선택한 aug_id. 아직 고르지 않았거나 후보가 없어 건너뛰었으면 빈 값.</summary>
        public string selectedId = "";

        public bool resolved;
        public double resolvedGameSec;

        /// <summary>선택 시점에 화면에 있던 후보 (리롤이 없으면 candidateIds 와 같다).</summary>
        public List<string> FinalCandidateIds => rerolls.Count > 0 ? rerolls[rerolls.Count - 1].candidateIds : candidateIds;
    }

    [Serializable]
    public sealed class AugmentCandidateSet
    {
        public List<string> candidateIds = new List<string>();
    }
}
