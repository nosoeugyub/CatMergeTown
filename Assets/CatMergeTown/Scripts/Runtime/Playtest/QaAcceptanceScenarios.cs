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

        // ───────── 보고서 (에디터 메뉴) ─────────

        private static string Sec(double s) => s.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Pct(double ratio) => (ratio * 100d).ToString("0.0", CultureInfo.InvariantCulture) + "%";

        /// <summary>자동 플레이 결과를 마크다운 표로 만든다 (점검표에 붙여 넣는 "실행 기록").</summary>
        public static string BuildReport(GameDatabase db, TimeScaleConfig time, DateTime utcNow)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# T-028 자동 플레이 실행 기록");
            sb.AppendLine();
            sb.AppendLine($"- 실행 시각(UTC): {utcNow:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"- 시간 배율: {time.devDefaultScale}배 (TimeScaleConfig.devDefaultScale, 개발·QA 빌드)");
            sb.AppendLine("- 조작 시간은 0으로 보고 에너지·쿨타임 대기만 잰다. 광고 사용 없음.");
            sb.AppendLine();

            // 1) 증강·광고 없이 두 마을
            var campaign = NoAugmentNoAd(db, time);
            sb.AppendLine("## 1. 증강·광고 없이 두 마을 끝까지");
            sb.AppendLine();
            sb.AppendLine("| 마을 | 완료 | 주문 완료 순서 | 레벨 표 생산 | 로그 생산 | 시작 에너지 | 끝 에너지(스테이지 보상 포함) | 에너지 대기(게임 초) | 쿨타임 대기(게임 초) | 실제 대기(초, 배율 적용) | 로그 에너지 0(초) | 복구 단계 | 다음 마을 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var v in campaign.Villages)
            {
                sb.AppendLine($"| {v.VillageId} | {(v.Completed ? "O" : "X " + v.FailReason)} | {string.Join("→", v.CompletionOrder)} | " +
                              $"{SpecProductionCount(db, v.VillageId)} | {v.LoggedProductions} (시작 아이템 {v.StartItemProductionEquivalent}회분) | " +
                              $"{v.StartEnergy} | {v.EndEnergy} | {Sec(v.EnergyWaitGameSec)} | {Sec(v.CooldownWaitGameSec)} | {Sec(v.WaitRealSec)} | " +
                              $"{Sec(v.Log?.energyZeroSec ?? 0d)} | {string.Join("→", v.RestoreStages)} | {(string.IsNullOrEmpty(v.NextVillageId) ? "준비 중" : v.NextVillageId)} |");
            }
            sb.AppendLine();

            // 2) 주문 순서 바꾸기
            sb.AppendLine("## 2. 마을 1 주문 완료 순서 바꾸기 → 두 번째 증강 뒤 남은 필수 주문");
            sb.AppendLine();
            sb.AppendLine("| 방식 | 주문 완료 순서 | 두 번째 증강 기준 | 그때 복구율 | 그때 완료 주문 | 남은 필수 주문 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (var policy in new[] { QaOrderPolicy.LowestFirst, QaOrderPolicy.HighestFirst })
            {
                var r = PlaySingle(db, time, "V01", policy, null);
                var t = r.AugmentTriggers.Count > 1 ? r.AugmentTriggers[1] : null;
                sb.AppendLine($"| {policy} | {string.Join("→", r.CompletionOrder)} | {t?.Trigger ?? "-"} | {t?.RestorePct}% | " +
                              $"{(t != null ? string.Join(",", t.CompletedOrders) : "-")} | {t?.RemainingOrders.ToString() ?? "-"} |");
            }
            sb.AppendLine();

            // 3) 효율 증강 2개
            sb.AppendLine("## 3. 효율 증강 2개 선택 — 생산 횟수 감소율 (테스트 로그)");
            sb.AppendLine();
            sb.AppendLine("| 마을 | 증강 | 시드 수 | 레벨 표 | 증강 없음(로그) | 증강 평균(로그) | 최대 | 58회 대비 감소 | 증강 없음 대비 감소 | 최악 시드 58회 대비 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            // A3(주문 4 전용)는 50% 기준(주문 4 완료 뒤)에는 후보에 못 나오므로 첫 증강에서 고른다.
            foreach (var picks in new[] { new[] { "A1", "A4" }, new[] { "A3", "A1" } })
            {
                var e = Efficiency(db, time, "V01", picks);
                sb.AppendLine($"| {e.VillageId} | {string.Join("+", e.Picks)} | {e.Seeds} | {e.SpecProductions} | {e.BaselineProductions} | " +
                              $"{e.AugmentedAverage.ToString("0.00", CultureInfo.InvariantCulture)} | {e.AugmentedMax} | {Pct(e.ReductionVsSpec)} | " +
                              $"{Pct(e.ReductionVsBaseline)} | {Pct(e.WorstReductionVsSpec)} |");
            }
            sb.AppendLine();
            return sb.ToString();
        }
    }
}
