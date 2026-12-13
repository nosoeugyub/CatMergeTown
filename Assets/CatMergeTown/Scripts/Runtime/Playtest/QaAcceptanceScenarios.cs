using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CatMergeTown.Data;
using CatMergeTown.Timing;

namespace CatMergeTown.Playtest
{
    /// <summary>
    /// T-028 통합 플레이 테스트 시나리오 모음. EditMode 테스트와 에디터 메뉴(QA 보고서)가 같은 코드를 쓴다.
    /// </summary>
    public static class QaAcceptanceScenarios
    {
        /// <summary>레벨 표 필요 생산 횟수 = Σ 2^(단계-1) × 수량 (메커닉 §3 공식, 확률·시작 아이템 없음).</summary>
        public static int SpecProductionCount(GameDatabase db, string villageId) =>
            db.GetOrders(villageId).SelectMany(o => o.Req).Sum(r => (1 << (r.Item.Tier - 1)) * r.Count);

        /// <summary>광고 없이 모든 마을을 끝까지 (레벨 §6 첫 항목).</summary>
        public static QaCampaignResult NoAds(GameDatabase db, TimeScaleConfig time, int seed = 1)
        {
            var play = new QaPlaythrough(db, time);
            return play.PlayAllVillages(new QaPlaySettings { Seed = seed });
        }

        /// <summary>마을 1개만 새 게임으로 플레이 (마을 1 또는 앞 마을을 끝낸 뒤 대상 마을).</summary>
        public static QaVillageResult PlaySingle(GameDatabase db, TimeScaleConfig time, string villageId,
            QaOrderPolicy policy, int seed = 1)
        {
            var play = new QaPlaythrough(db, time);
            foreach (var v in db.Villages)
            {
                if (v.VillageId == villageId) break;
                var before = play.PlayVillage(v.VillageId, new QaPlaySettings { Seed = seed });
                if (!before.Completed) return before;
            }
            return play.PlayVillage(villageId, new QaPlaySettings { OrderPolicy = policy, Seed = seed });
        }

        // ───────── 한 번에 전부 실행 (에디터 메뉴·배치·자동 실행) ─────────

        /// <summary>완료 기준 2·3 을 한 번에 실행한다. 판정 기준은 AcceptancePlaythroughTests 의 단언과 같다.</summary>
        public static QaAcceptanceRun RunAll(GameDatabase db, TimeScaleConfig time)
        {
            var run = new QaAcceptanceRun { TimeScale = time.devDefaultScale };
            run.Campaign = NoAds(db, time);
            run.OrderLowestFirst = PlaySingle(db, time, "V01", QaOrderPolicy.LowestFirst);
            run.OrderHighestFirst = PlaySingle(db, time, "V01", QaOrderPolicy.HighestFirst);
            foreach (var v in run.Campaign.Villages) run.SpecProductions[v.VillageId] = SpecProductionCount(db, v.VillageId);
            return run;
        }

        // ───────── 보고서 (에디터 메뉴) ─────────

        private static string Sec(double s) => s.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Pct(double ratio) => (ratio * 100d).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        private static string Verdict(bool pass) => pass ? "**통과**" : "**실패**";

        /// <summary>자동 플레이 결과를 마크다운 표로 만든다 (점검표 "실행 기록").</summary>
        public static string BuildReport(QaAcceptanceRun run, DateTime utcNow)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# T-028 자동 플레이 실행 기록");
            sb.AppendLine();
            sb.AppendLine($"- 실행 시각(UTC): {utcNow:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- 시간 배율: {run.TimeScale}배 (TimeScaleConfig.devDefaultScale, 개발·QA 빌드)");
            sb.AppendLine("- 조작 시간은 0으로 보고 에너지·쿨타임 대기만 잰다. 광고 사용 없음.");
            sb.AppendLine();
            sb.AppendLine(SectionNoAds(run));
            sb.AppendLine(SectionOrderSequences(run));
            return sb.ToString();
        }

        /// <summary>완료 기준 2: 광고 없이 모든 마을 끝까지.</summary>
        public static string SectionNoAds(QaAcceptanceRun run)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## 1. 광고 없이 모든 마을 끝까지");
            sb.AppendLine();
            sb.AppendLine("| 마을 | 완료 | 주문 완료 순서 | 레벨 표 생산 | 로그 생산 | 시작 에너지 | 끝 에너지(스테이지 보상 포함) | 에너지 대기(게임 초) | 쿨타임 대기(게임 초) | 실제 대기(초, 배율 적용) | 로그 에너지 0(초) | 섬 홈 복구 순서 | 다음 마을 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var v in run.Campaign.Villages)
            {
                run.SpecProductions.TryGetValue(v.VillageId, out int spec);
                sb.AppendLine($"| {v.VillageId} | {(v.Completed ? "O" : "X " + v.FailReason)} | {string.Join("→", v.CompletionOrder)} | " +
                              $"{spec} | {v.LoggedProductions} (시작 아이템 {v.StartItemProductionEquivalent}회분) | " +
                              $"{v.StartEnergy} | {v.EndEnergy} | {Sec(v.EnergyWaitGameSec)} | {Sec(v.CooldownWaitGameSec)} | {Sec(v.WaitRealSec)} | " +
                              $"{Sec(v.Log?.energyZeroSec ?? 0d)} | {string.Join("→", v.HomeRepairs)} | {(string.IsNullOrEmpty(v.NextVillageId) ? "준비 중" : v.NextVillageId)} |");
            }
            sb.AppendLine();
            sb.AppendLine($"- 자동 판정: {Verdict(run.PassNoAds)} — 마을 {run.Campaign.Villages.Count}개, 모두 완료={run.Campaign.AllCompleted}, " +
                          $"광고 {run.AdUses}회");
            return sb.ToString();
        }

        /// <summary>완료 기준 3: 마을 1 을 주문 완료 순서 2가지로 끝낸다.</summary>
        public static string SectionOrderSequences(QaAcceptanceRun run)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## 2. 마을 1 주문 완료 순서 바꾸기");
            sb.AppendLine();
            sb.AppendLine("| 방식 | 완료 | 주문 완료 순서 |");
            sb.AppendLine("|---|---|---|");
            foreach (var (policy, r) in new[] { (QaOrderPolicy.LowestFirst, run.OrderLowestFirst), (QaOrderPolicy.HighestFirst, run.OrderHighestFirst) })
                sb.AppendLine($"| {policy} | {(r.Completed ? "O" : "X " + r.FailReason)} | {string.Join("→", r.CompletionOrder)} |");
            sb.AppendLine();
            sb.AppendLine($"- 자동 판정: {Verdict(run.PassOrderSequences)} — 두 순서가 다름={run.OrderSequencesDiffer}");
            return sb.ToString();
        }

    }

    /// <summary>T-028 완료 기준 2·3 실행 결과 묶음과 자동 판정.</summary>
    public sealed class QaAcceptanceRun
    {
        public float TimeScale;
        public QaCampaignResult Campaign;
        public QaVillageResult OrderLowestFirst;
        public QaVillageResult OrderHighestFirst;
        public readonly Dictionary<string, int> SpecProductions = new Dictionary<string, int>();

        public int AdUses => Campaign.Villages.Sum(v => v.Log?.cooldowns.Sum(c => c.adSkipCount) ?? 0);

        public bool PassNoAds =>
            Campaign.Villages.Count >= 2 && Campaign.AllCompleted && AdUses == 0;

        public bool OrderSequencesDiffer => !OrderLowestFirst.CompletionOrder.SequenceEqual(OrderHighestFirst.CompletionOrder);

        public bool PassOrderSequences => OrderSequencesDiffer && OrderLowestFirst.Completed && OrderHighestFirst.Completed;

        public bool AllPass => PassNoAds && PassOrderSequences;
    }
}
