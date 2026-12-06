using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CatMergeTown.Data;
using CatMergeTown.Playtest;
using CatMergeTown.Timing;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.EditorTools
{
    /// <summary>
    /// T-028 통합 플레이 테스트 메뉴. 실제 데이터 테이블·GameConfig·TimeScaleConfig 에셋으로
    /// 두 마을 자동 플레이(증강·광고 없음 / 주문 순서 2가지 / 효율 증강 2개)를 돌리고
    /// 실행 기록(마크다운)과 테스트 로그(JSON·CSV)를 쓴 뒤, 점검표의 "실행 결과" 칸(QA-AUTO 표시 사이)을 채운다.
    /// - 메뉴: {persistentDataPath}/CatMergeTown/qa/ 에 쓰고 점검표도 채운다.
    /// - 배치·자동 실행: Assets/CatMergeTown/QA/RunRecords/ 에 써서 실행 기록이 커밋되게 한다.
    /// </summary>
    public static class CatMergeTownQaMenu
    {
        private const string GameConfigPath = "Assets/CatMergeTown/Data/GameConfig.asset";
        private const string TimeScaleConfigPath = "Assets/CatMergeTown/Resources/CatMergeTown/TimeScaleConfig.asset";
        private const string TablesDir = "Assets/CatMergeTown/Data/Tables";
        private const string RuntimeScriptsDir = "Assets/CatMergeTown/Scripts/Runtime";
        public const string RunRecordsDir = "Assets/CatMergeTown/QA/RunRecords";
        public const string LatestRecordPath = RunRecordsDir + "/qa_T-028_latest.md";
        public const string ChecklistPath = "Assets/CatMergeTown/QA/T-028_수용기준_점검표.md";
        private const string FingerprintPrefix = "- 입력 지문(fingerprint): ";

        [MenuItem("CatMergeTown/QA/Run Acceptance Playthrough (T-028)")]
        public static void Run()
        {
            var path = RunTo(Path.Combine(Application.persistentDataPath, "CatMergeTown", "qa"), "에디터 메뉴");
            AssetDatabase.Refresh();
            if (path != null) EditorUtility.RevealInFinder(path);
        }

        /// <summary>
        /// 배치 모드 실행용: Unity.exe -batchmode -quit -executeMethod CatMergeTown.EditorTools.CatMergeTownQaMenu.RunBatch [-qaOut &lt;dir&gt;]
        /// -qaOut 이 없으면 저장소 안 Assets/CatMergeTown/QA/RunRecords/ 에 쓴다. 판정 실패면 종료 코드 1.
        /// </summary>
        public static void RunBatch()
        {
            string dir = RunRecordsDir;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-qaOut") dir = args[i + 1];
            var result = RunTo(dir, "배치 -executeMethod");
            AssetDatabase.Refresh();
            if (Application.isBatchMode && result == null) EditorApplication.Exit(1);
        }

        /// <summary>입력(테이블·런타임 코드·설정 에셋)이 지난 실행 기록과 다를 때만 실행한다 (자동 실행용).</summary>
        public static bool RunIfInputsChanged(string trigger)
        {
            string fp = ComputeFingerprint();
            if (File.Exists(LatestRecordPath) && File.ReadAllText(LatestRecordPath).Contains(FingerprintPrefix + fp))
                return false;
            RunTo(RunRecordsDir, trigger, fp);
            return true;
        }

        /// <summary>실행하고 기록 파일 경로를 돌려준다. 예외가 나면 실패 기록을 남기고 null.</summary>
        private static string RunTo(string dir, string trigger, string fingerprint = null)
        {
            fingerprint ??= ComputeFingerprint();
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            bool tempConfig = config == null;
            if (tempConfig) config = ScriptableObject.CreateInstance<GameConfig>();
            var time = AssetDatabase.LoadAssetAtPath<TimeScaleConfig>(TimeScaleConfigPath);
            bool tempTime = time == null;
            if (tempTime) time = ScriptableObject.CreateInstance<TimeScaleConfig>();

            var now = DateTime.UtcNow;
            var header = new StringBuilder();
            header.AppendLine($"- 실행 방식: {trigger} · Unity {Application.unityVersion} · 배치 모드={Application.isBatchMode}");
            header.AppendLine($"- 설정 출처: GameConfig={(tempConfig ? "기본값(에셋 아직 없음)" : GameConfigPath)}, TimeScaleConfig={(tempTime ? "기본값(에셋 아직 없음)" : TimeScaleConfigPath)}");
            header.AppendLine(FingerprintPrefix + fingerprint);

            try
            {
                Directory.CreateDirectory(dir);
                // 12-06: 시작 보드(start_board.csv)를 빠뜨리면 보드가 비어 첫 주문부터 막혔다 (A1+A4 시드 1 "생산기 잠김" 오류의 원인)
                var db = GameDatabase.FromCsv(config, Read("items.csv"), Read("generators.csv"), Read("villages.csv"),
                    Read("orders.csv"), Read("augments.csv"), Read("start_board.csv"));
                db.Homes = HomeTable.FromCsv(db, Read("homes.csv")); // 12-04: 섬 홈 집 생산기·주민
                db.NpcOrders = NpcOrderTable.FromCsv(db, Read("npc_pool.csv"), Read("npc_lines.csv")); // 12-06 랜덤 주문 (게임과 같게)
                if (db.LoadIssues.Count > 0)
                    Debug.LogWarning("[CatMergeTown] 데이터 문제:\n" + string.Join("\n", db.LoadIssues));

                var run = QaAcceptanceScenarios.RunAll(db, time);
                const string title = "# T-028 자동 플레이 실행 기록\n";
                string report = QaAcceptanceScenarios.BuildReport(run, now).Replace("\r\n", "\n");
                report = title + "\n" + header.ToString().Replace("\r\n", "\n") +
                         (report.StartsWith(title) ? report.Substring(title.Length) : "\n" + report);

                // 증강·광고 없는 두 마을 플레이의 테스트 로그(JSON·CSV)도 같이 내보낸다.
                var exported = PlaytestLogExporter.Export(run.Campaign.LogData, dir, now);
                report += $"\n- 테스트 로그 파일: {Path.GetFileName(exported.JsonPath)}, {Path.GetFileName(exported.RunsCsvPath)}, {Path.GetFileName(exported.AugmentsCsvPath)}\n";

                string path = Path.Combine(dir, $"qa_T-028_{now:yyyyMMdd_HHmmss}.md");
                File.WriteAllText(path, report);
                if (Path.GetFullPath(dir) == Path.GetFullPath(RunRecordsDir)) File.WriteAllText(LatestRecordPath, report);

                FillChecklist(run, now, trigger, Path.GetFileName(path));
                Debug.Log($"[CatMergeTown] T-028 QA 실행 기록: {path} (모두 통과={run.AllPass})\n{report}");
                return run.AllPass ? path : null;
            }
            catch (Exception e)
            {
                string failure = "# T-028 자동 플레이 실행 기록 — 실행 오류\n\n" + header +
                                 $"- 실행 시각(UTC): {now:yyyy-MM-dd HH:mm:ss}\n\n```\n{e}\n```\n";
                try
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, $"qa_T-028_{now:yyyyMMdd_HHmmss}_error.md"), failure);
                    if (Path.GetFullPath(dir) == Path.GetFullPath(RunRecordsDir)) File.WriteAllText(LatestRecordPath, failure);
                    ReplaceBlock(ChecklistPath, "STATUS",
                        $"> ⚠ **실행 상태: 실행 오류** ({now:yyyy-MM-dd HH:mm} UTC, {trigger}) — 자동 플레이가 예외로 멈췄다. `{LatestRecordPath}` 참고. 아래 판정은 확정되지 않았다.");
                }
                catch (Exception inner) { Debug.LogException(inner); }
                Debug.LogError("[CatMergeTown] T-028 QA 자동 플레이 오류: " + e);
                return null;
            }
            finally
            {
                if (tempConfig) UnityEngine.Object.DestroyImmediate(config);
                if (tempTime) UnityEngine.Object.DestroyImmediate(time);
            }
        }

        // ───────── 점검표 채우기 ─────────

        private static string V(bool pass) => pass ? "통과" : "실패";

        private static void FillChecklist(QaAcceptanceRun run, DateTime now, string trigger, string recordFile)
        {
            if (!File.Exists(ChecklistPath)) return;
            string stamp = $"{now:yyyy-MM-dd HH:mm} UTC · Unity {Application.unityVersion} · {trigger} · 기록 `RunRecords/{recordFile}`";
            ReplaceBlock(ChecklistPath, "STATUS",
                $"> **자동 플레이 실행 상태: 실행됨** ({stamp}) — 완료 기준 2 {V(run.PassNoAugmentNoAd)} · 완료 기준 3 {V(run.PassOrderSequences)} · " +
                $"완료 기준 4 {V(run.PassEfficiency)}. EditMode 테스트 전체 결과는 §5-0 (테스트 실행 시 자동 기록).");
            ReplaceBlock(ChecklistPath, "5-1", $"**실행 결과** ({stamp})\n\n" + Demote(QaAcceptanceScenarios.SectionNoAugment(run)));
            ReplaceBlock(ChecklistPath, "5-2", $"**실행 결과** ({stamp})\n\n" + Demote(QaAcceptanceScenarios.SectionOrderSequences(run)));
            ReplaceBlock(ChecklistPath, "5-3", $"**실행 결과** ({stamp})\n\n" + Demote(QaAcceptanceScenarios.SectionEfficiency(run)));
        }

        /// <summary>보고서 절 제목(## …)은 점검표 안에서 빼고 표·판정만 남긴다.</summary>
        private static string Demote(string section) =>
            string.Join("\n", section.Replace("\r\n", "\n").Split('\n').Where(l => !l.StartsWith("## "))).Trim();

        /// <summary>파일 안 &lt;!-- QA-AUTO:key --&gt; … &lt;!-- /QA-AUTO:key --&gt; 사이를 content 로 바꾼다.</summary>
        public static void ReplaceBlock(string path, string key, string content)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            string open = $"<!-- QA-AUTO:{key} -->", close = $"<!-- /QA-AUTO:{key} -->";
            var rx = new Regex(Regex.Escape(open) + ".*?" + Regex.Escape(close), RegexOptions.Singleline);
            if (!rx.IsMatch(text))
            {
                Debug.LogWarning($"[CatMergeTown] 점검표에 {open} 표시가 없어 채우지 못했다: {path}");
                return;
            }
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            string body = content.Replace("\r\n", "\n").Replace("\n", nl);
            File.WriteAllText(path, rx.Replace(text, _ => open + nl + body + nl + close, 1));
        }

        // ───────── 입력 지문 ─────────

        /// <summary>데이터 테이블·런타임 코드·설정 에셋 내용의 SHA-256 (앞 16자). 바뀌면 자동 실행을 다시 한다.</summary>
        public static string ComputeFingerprint()
        {
            var files = Directory.GetFiles(TablesDir, "*.csv")
                .Concat(Directory.GetFiles(RuntimeScriptsDir, "*.cs", SearchOption.AllDirectories))
                .Concat(new[] { GameConfigPath, TimeScaleConfigPath }.Where(File.Exists))
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.Ordinal);
            using var sha = SHA256.Create();
            foreach (var f in files)
            {
                byte[] name = Encoding.UTF8.GetBytes(f + "\n");
                sha.TransformBlock(name, 0, name.Length, null, 0);
                byte[] data = Encoding.UTF8.GetBytes(File.ReadAllText(f).Replace("\r\n", "\n"));
                sha.TransformBlock(data, 0, data.Length, null, 0);
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "").Substring(0, 16).ToLowerInvariant();
        }

        private static string Read(string file) => File.ReadAllText(Path.Combine(TablesDir, file));
    }
}
