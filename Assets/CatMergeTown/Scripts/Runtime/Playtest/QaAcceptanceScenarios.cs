using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CatMergeTown.Data;
using CatMergeTown.Timing;

namespace CatMergeTown.Playtest
{
    /// <summary>효율 증강 조합 1개의 생산 횟수 비교 (레벨 §6 "효율 증강 2개 → 10% 이상 감소", 테스트 로그 기준).</summary>
    public sealed class QaEfficiencyStudy
    {
        public string VillageId;
        public List<string> Picks = new List<string>();
        public int Seeds;

        /// <summary>레벨 표 필요 생산 횟수 (마을 1 = 58).</summary>
        public int SpecProductions;

        /// <summary>증강 없이 플레이한 테스트 로그 생산 횟수 (시작 배치 아이템만큼 레벨 표보다 적다).</summary>
        public int BaselineProductions;

        /// <summary>시드별 증강 플레이 테스트 로그 생산 횟수.</summary>
        public List<int> AugmentedProductions = new List<int>();

        public double AugmentedAverage => AugmentedProductions.Count > 0 ? AugmentedProductions.Average() : 0d;
        public int AugmentedMax => AugmentedProductions.Count > 0 ? AugmentedProductions.Max() : 0;

        /// <summary>레벨 표 58회 대비 감소율 (0~1).</summary>
        public double ReductionVsSpec => SpecProductions > 0 ? 1d - AugmentedAverage / SpecProductions : 0d;

        /// <summary>같은 빌드의 증강 없는 플레이 대비 감소율 (0~1).</summary>
        public double ReductionVsBaseline => BaselineProductions > 0 ? 1d - AugmentedAverage / BaselineProductions : 0d;

        /// <summary>가장 나쁜 시드도 레벨 표 대비 감소율.</summary>
        public double WorstReductionVsSpec => SpecProductions > 0 ? 1d - (double)AugmentedMax / SpecProductions : 0d;
    }

    /// <summary>
    /// T-028 통합 플레이 테스트 시나리오 모음. EditMode 테스트와 에디터 메뉴(QA 보고서)가 같은 코드를 쓴다.
    /// </summary>
    public static class QaAcceptanceScenarios
    {
        /// <summary>레벨 표 필요 생산 횟수 = Σ 2^(단계-1) × 수량 (메커닉 §3 공식, 증강·확률·시작 아이템 없음).</summary>
        public static int SpecProductionCount(GameDatabase db, string villageId) =>
            db.GetOrders(villageId).SelectMany(o => o.Req).Sum(r => (1 << (r.Item.Tier - 1)) * r.Count);

        /// <summary>증강·광고 없이 두 마을을 끝까지 (레벨 §6 첫 항목).</summary>
        public static QaCampaignResult NoAugmentNoAd(GameDatabase db, TimeScaleConfig time, int seed = 1)
        {
            var play = new QaPlaythrough(db, time);
            return play.PlayAllVillages(new QaPlaySettings { Seed = seed });
        }

        /// <summary>마을 1개만 새 게임으로 플레이 (마을 1 또는 앞 마을을 증강 없이 끝낸 뒤 대상 마을).</summary>
        public static QaVillageResult PlaySingle(GameDatabase db, TimeScaleConfig time, string villageId,
            QaOrderPolicy policy, IList<string> picks, int seed = 1)
        {
            var play = new QaPlaythrough(db, time);
            foreach (var v in db.Villages)
            {
                if (v.VillageId == villageId) break;
                var before = play.PlayVillage(v.VillageId, new QaPlaySettings { Seed = seed });
                if (!before.Completed) return before;
            }
            var settings = new QaPlaySettings { OrderPolicy = policy, Seed = seed };
            if (picks != null && picks.Count > 0) settings.AugmentPicks[villageId] = picks.ToList();
            return play.PlayVillage(villageId, settings);
        }

        /// <summary>효율 증강 조합의 생산 횟수 감소율 (시드 seeds 개 평균).</summary>
        public static QaEfficiencyStudy Efficiency(GameDatabase db, TimeScaleConfig time, string villageId,
            IList<string> picks, int seeds = 20)
        {
            var study = new QaEfficiencyStudy
            {
                VillageId = villageId,
                Picks = picks.ToList(),
                Seeds = seeds,
                SpecProductions = SpecProductionCount(db, villageId),
                BaselineProductions = PlaySingle(db, time, villageId, QaOrderPolicy.LowestFirst, null).LoggedProductions,
            };
            for (int s = 1; s <= seeds; s++)
            {
                var r = PlaySingle(db, time, villageId, QaOrderPolicy.LowestFirst, picks, s);
                if (!r.Completed) throw new InvalidOperationException($"{villageId} {string.Join("+", picks)} 시드 {s}: {r.FailReason}");
                study.AugmentedProductions.Add(r.LoggedProductions);
            }
            return study;
        }

        // ───────── 한 번에 전부 실행 (에디터 메뉴·배치·자동 실행) ─────────

        /// <summary>완료 기준 2·3·4 를 한 번에 실행한다. 판정 기준은 AcceptancePlaythroughTests 의 단언과 같다.</summary>
        public static QaAcceptanceRun RunAll(GameDatabase db, TimeScaleConfig time)
        {
            var run = new QaAcceptanceRun { TimeScale = time.devDefaultScale, MinOrdersAfterLastAugment = db.Config.minOrdersAfterLastAugment };
            run.Campaign = NoAugmentNoAd(db, time);
            run.OrderLowestFirst = PlaySingle(db, time, "V01", QaOrderPolicy.LowestFirst, null);
            run.OrderHighestFirst = PlaySingle(db, time, "V01", QaOrderPolicy.HighestFirst, null);
            // A3(주문 4 전용)는 첫 증강에서 고른다.
            run.EfficiencyMain = Efficiency(db, time, "V01", new[] { "A1", "A4" });
            run.EfficiencyReference = Efficiency(db, time, "V01", new[] { "A3", "A1" });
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
            sb.AppendLine(SectionNoAugment(run));
            sb.AppendLine(SectionOrderSequences(run));
            sb.AppendLine(SectionEfficiency(run));
            return sb.ToString();
        }

        /// <summary>완료 기준 2: 증강·광고 없이 두 마을 끝까지.</summary>
        public static string SectionNoAugment(QaAcceptanceRun run)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## 1. 증강·광고 없이 두 마을 끝까지");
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
            sb.AppendLine($"- 자동 판정: {Verdict(run.PassNoAugmentNoAd)} — 마을 {run.Campaign.Villages.Count}개, 모두 완료={run.Campaign.AllCompleted}, " +
                          $"증강 선택 {run.Campaign.Villages.Sum(v => v.SelectedAugments.Count)}개, 광고 {run.AdUses}회");
            return sb.ToString();
        }

        /// <summary>완료 기준 3: 마을 1 주문 완료 순서 2가지 → 두 번째 증강 뒤 남은 필수 주문.</summary>
        public static string SectionOrderSequences(QaAcceptanceRun run)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## 2. 마을 1 주문 완료 순서 바꾸기 → 두 번째 증강 뒤 남은 필수 주문");
            sb.AppendLine();
            sb.AppendLine("| 방식 | 주문 완료 순서 | 두 번째 증강 기준 | 그때 완료 주문 | 남은 필수 주문 |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var (policy, r) in new[] { (QaOrderPolicy.LowestFirst, run.OrderLowestFirst), (QaOrderPolicy.HighestFirst, run.OrderHighestFirst) })
            {
                var t = r.AugmentTriggers.Count > 1 ? r.AugmentTriggers[1] : null;
                sb.AppendLine($"| {policy} | {string.Join("→", r.CompletionOrder)} | {t?.Trigger ?? "-"} | " +
                              $"{(t != null ? string.Join(",", t.CompletedOrders) : "-")} | {t?.RemainingOrders.ToString() ?? "-"} |");
            }
            sb.AppendLine();
            sb.AppendLine($"- 자동 판정: {Verdict(run.PassOrderSequences)} — 두 순서가 다름={run.OrderSequencesDiffer}, " +
                          "주문만으로는 증강 1회 (12-03: 복구율 증강 없음, 스페셜 수리 증강은 섬 홈에서)");
            return sb.ToString();
        }

        /// <summary>완료 기준 4: 효율 증강 2개 — 테스트 로그 TotalProductions 로 58회 대비 감소율.</summary>
        public static string SectionEfficiency(QaAcceptanceRun run)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## 3. 효율 증강 2개 선택 — 생산 횟수 감소율 (테스트 로그)");
            sb.AppendLine();
            sb.AppendLine("| 마을 | 증강 | 시드 수 | 레벨 표 | 증강 없음(로그) | 증강 평균(로그) | 최대 | 58회 대비 감소 | 증강 없음 대비 감소 | 최악 시드 58회 대비 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var e in new[] { run.EfficiencyMain, run.EfficiencyReference })
            {
                sb.AppendLine($"| {e.VillageId} | {string.Join("+", e.Picks)} | {e.Seeds} | {e.SpecProductions} | {e.BaselineProductions} | " +
                              $"{e.AugmentedAverage.ToString("0.00", CultureInfo.InvariantCulture)} | {e.AugmentedMax} | {Pct(e.ReductionVsSpec)} | " +
                              $"{Pct(e.ReductionVsBaseline)} | {Pct(e.WorstReductionVsSpec)} |");
            }
            sb.AppendLine();
            sb.AppendLine($"- 시드별 테스트 로그 TotalProductions ({string.Join("+", run.EfficiencyMain.Picks)}): {string.Join(", ", run.EfficiencyMain.AugmentedProductions)}");
            sb.AppendLine($"- 자동 판정: {Verdict(run.PassEfficiency)} — {string.Join("+", run.EfficiencyMain.Picks)} 평균, 증강 없음 {run.EfficiencyMain.BaselineProductions}회 대비 " +
                          $"{Pct(run.EfficiencyMain.ReductionVsBaseline)} 감소 (기준 ≥ 10%)");
            return sb.ToString();
        }
    }

    /// <summary>T-028 완료 기준 2·3·4 실행 결과 묶음과 자동 판정.</summary>
    public sealed class QaAcceptanceRun
    {
        public float TimeScale;
        public int MinOrdersAfterLastAugment;
        public QaCampaignResult Campaign;
        public QaVillageResult OrderLowestFirst;
        public QaVillageResult OrderHighestFirst;
        public QaEfficiencyStudy EfficiencyMain;
        public QaEfficiencyStudy EfficiencyReference;
        public readonly Dictionary<string, int> SpecProductions = new Dictionary<string, int>();

        public int AdUses => Campaign.Villages.Sum(v => v.Log?.cooldowns.Sum(c => c.adSkipCount) ?? 0);

        public bool PassNoAugmentNoAd =>
            Campaign.Villages.Count == 2 && Campaign.AllCompleted && AdUses == 0 &&
            Campaign.Villages.All(v => v.SelectedAugments.Count == 0);

        public bool OrderSequencesDiffer => !OrderLowestFirst.CompletionOrder.SequenceEqual(OrderHighestFirst.CompletionOrder);

        /// <summary>
        /// 12-03: 복구율 증강이 없어져, 보드 주문만으로는 어떤 순서든 튜토리얼 후 증강 1회만 열린다
        /// (나머지 증강은 섬 홈 스페셜 수리 → 다음 보드 입장 때).
        /// </summary>
        public bool PassOrderSequences =>
            OrderSequencesDiffer &&
            new[] { OrderLowestFirst, OrderHighestFirst }.All(r => r.Completed && r.AugmentTriggers.Count(a => !a.Trigger.StartsWith("special")) == 1);

        /// <summary>12-04: 마을 끝 = 해금 건물(골드)이라 레벨 표 생산 횟수 대신 같은 빌드의 증강 없는 플레이와 비교한다.</summary>
        public bool PassEfficiency => EfficiencyMain.BaselineProductions > 0 && EfficiencyMain.ReductionVsBaseline >= 0.10;

        public bool AllPass => PassNoAugmentNoAd && PassOrderSequences && PassEfficiency;
    }
}
