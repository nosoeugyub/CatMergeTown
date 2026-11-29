using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace CatMergeTown.Playtest
{
    /// <summary>내보낸 파일 경로.</summary>
    public sealed class PlaytestExportResult
    {
        public string JsonPath;
        public string RunsCsvPath;
        public string AugmentsCsvPath;
        public string Directory;
    }

    /// <summary>
    /// 테스트 로그 내보내기 (개발·QA 빌드). {persistentDataPath}/CatMergeTown/Exports/ 아래에 시각이 붙은 파일 3개를 만든다:
    /// - playtest_yyyyMMdd_HHmmss.json — 원본 기록 전체.
    /// - ..._runs.csv — 마을 플레이 1줄씩 (생산 횟수·에너지 0·쿨타임 대기·선택 증강).
    /// - ..._augments.csv — 증강 화면 1줄씩 (후보 3개·리롤 여부·리롤 후보·선택).
    /// </summary>
    public static class PlaytestLogExporter
    {
        public static string DefaultExportDirectory => Path.Combine(FilePlaytestLogStore.DefaultDirectory, "Exports");

        public static PlaytestExportResult Export(PlaytestLogData data, string directory, DateTime utcNow)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            directory = directory ?? DefaultExportDirectory;
            System.IO.Directory.CreateDirectory(directory);
            string stamp = "playtest_" + utcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            var result = new PlaytestExportResult
            {
                Directory = directory,
                JsonPath = Path.Combine(directory, stamp + ".json"),
                RunsCsvPath = Path.Combine(directory, stamp + "_runs.csv"),
                AugmentsCsvPath = Path.Combine(directory, stamp + "_augments.csv"),
            };
            var utf8Bom = new UTF8Encoding(true); // 엑셀에서 한글이 깨지지 않게
            File.WriteAllText(result.JsonPath, JsonUtility.ToJson(data, true), new UTF8Encoding(false));
            File.WriteAllText(result.RunsCsvPath, BuildRunsCsv(data), utf8Bom);
            File.WriteAllText(result.AugmentsCsvPath, BuildAugmentsCsv(data), utf8Bom);
            return result;
        }

        public static string BuildRunsCsv(PlaytestLogData data)
        {
            var sb = new StringBuilder();
            sb.AppendLine("village_id,run_no,started_utc,completed,play_game_sec,production_total,production_by_gen," +
                          "upper_tier_outputs,no_energy_taps,energy_zero_sec,energy_zero_count,cooldown_wait_sec," +
                          "cooldown_by_gen,cooldown_ad_skips,selected_augments,rerolls_used");
            foreach (var r in data.runs)
            {
                double end = r.completed ? r.completedGameSec : double.NaN;
                sb.Append(Csv(r.villageId)).Append(',')
                    .Append(r.runNo).Append(',')
                    .Append(Csv(r.startedUtc)).Append(',')
                    .Append(r.completed ? "1" : "0").Append(',')
                    .Append(double.IsNaN(end) ? "" : Sec(end - r.startGameSec)).Append(',')
                    .Append(r.TotalProductions).Append(',')
                    .Append(Csv(string.Join(" ", r.productions.Select(p => $"{p.genId}={p.count}")))).Append(',')
                    .Append(r.productions.Sum(p => p.upperTierCount)).Append(',')
                    .Append(r.noEnergyTaps).Append(',')
                    .Append(Sec(r.energyZeroSec)).Append(',')
                    .Append(r.energyZeroCount).Append(',')
                    .Append(Sec(r.TotalCooldownWaitSec)).Append(',')
                    .Append(Csv(string.Join(" ", r.cooldowns.Select(c => $"{c.genId}={Sec(c.totalSec)}s/{c.count}")))).Append(',')
                    .Append(r.cooldowns.Sum(c => c.adSkipCount)).Append(',')
                    .Append(Csv(string.Join(" ", r.SelectedAugmentIds))).Append(',')
                    .Append(r.augmentScreens.Sum(s => s.rerollCount))
                    .AppendLine();
            }
            return sb.ToString();
        }

        public static string BuildAugmentsCsv(PlaytestLogData data)
        {
            var sb = new StringBuilder();
            sb.AppendLine("village_id,run_no,sequence,trigger,is_entry,candidates,rerolled,reroll_candidates,final_candidates,selected");
            foreach (var r in data.runs)
            foreach (var s in r.augmentScreens)
            {
                sb.Append(Csv(r.villageId)).Append(',')
                    .Append(r.runNo).Append(',')
                    .Append(s.sequence).Append(',')
                    .Append(Csv(s.trigger)).Append(',')
                    .Append(s.isEntry ? "1" : "0").Append(',')
                    .Append(Csv(string.Join(" ", s.candidateIds))).Append(',')
                    .Append(s.rerolled ? "1" : "0").Append(',')
                    .Append(Csv(string.Join(" | ", s.rerolls.Select(x => string.Join(" ", x.candidateIds))))).Append(',')
                    .Append(Csv(string.Join(" ", s.FinalCandidateIds))).Append(',')
                    .Append(Csv(s.selectedId))
                    .AppendLine();
            }
            return sb.ToString();
        }

        /// <summary>한 줄 요약 (디버그 메뉴 표시용).</summary>
        public static string Summary(VillageRunLog r)
        {
            if (r == null) return "(no run)";
            return $"{r.villageId} #{r.runNo}{(r.completed ? " done" : "")} · prod {r.TotalProductions} · " +
                   $"E0 {Sec(r.energyZeroSec)}s · CD {Sec(r.TotalCooldownWaitSec)}s · aug [{string.Join(",", r.SelectedAugmentIds)}]";
        }

        private static string Sec(double v) => Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture);

        private static string Csv(string v)
        {
            v = v ?? "";
            if (v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }
}
