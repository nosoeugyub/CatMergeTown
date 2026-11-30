using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CatMergeTown.EditorTools;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-077: EditMode 테스트가 끝나면(Test Runner 창·명령줄 -runTests 모두) 0.2V 영역별 통과/실패 수와
    /// 실패한 테스트마다 원인 작업 ID(V02TestOwnership)를 QA/RunRecords/editmode_summary_T-077_latest.md 에 쓰고
    /// 점검표(QA/T-077_0.2V_통합_점검표.md)의 QA-AUTO:T077-SUMMARY 칸을 채운다.
    /// 일부 테스트만 돌렸을 때(전체 실행이 아닐 때)는 기록하지 않는다.
    /// </summary>
    [InitializeOnLoad]
    public static class V02CheckRecorder
    {
        public const string ChecklistPath = "Assets/CatMergeTown/QA/T-077_0.2V_통합_점검표.md";
        public const string SummaryPath = CatMergeTownQaMenu.RunRecordsDir + "/editmode_summary_T-077_latest.md";
        public const string BlockKey = "T077-SUMMARY";

        /// <summary>전체 실행으로 볼 최소 비율 (이 어셈블리 테스트 클래스 중 결과가 나온 비율).</summary>
        private const float FullRunFixtureRatio = 0.9f;

        static V02CheckRecorder()
        {
            try { ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks()); }
            catch (Exception e) { Debug.LogWarning("[CatMergeTown] T-077 결과 기록기 등록 실패: " + e.Message); }
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                try { Record(result); }
                catch (Exception e) { Debug.LogWarning("[CatMergeTown] T-077 결과 기록 실패: " + e.Message); }
            }
        }

        /// <summary>한 테스트 결과 (기록기·테스트가 같이 쓰는 단순 형태).</summary>
        public readonly struct Leaf
        {
            public readonly string ClassName, TestName, Status, Message;
            public Leaf(string className, string testName, string status, string message)
            { ClassName = className; TestName = testName; Status = status; Message = message; }
            public bool Passed => Status == "Passed";
            public bool Failed => Status == "Failed";
        }

        private static IEnumerable<ITestResultAdaptor> Leaves(ITestResultAdaptor r) =>
            r.HasChildren ? r.Children.SelectMany(Leaves) : new[] { r };

        private static string ClassOf(ITestAdaptor t)
        {
            var name = t.TypeInfo?.Name;
            if (!string.IsNullOrEmpty(name)) return name;
            string full = t.FullName ?? "";
            int paren = full.IndexOf('(');
            if (paren >= 0) full = full.Substring(0, paren);
            var parts = full.Split('.');
            return parts.Length >= 2 ? parts[parts.Length - 2] : full;
        }

        private static void Record(ITestResultAdaptor root)
        {
            var leaves = Leaves(root)
                .Where(l => (l.Test.FullName ?? "").StartsWith("CatMergeTown.Tests.", StringComparison.Ordinal))
                .Select(l => new Leaf(ClassOf(l.Test), l.Test.Name, l.TestStatus.ToString(), FirstLine(l.Message)))
                .ToList();
            if (leaves.Count == 0) return;

            var fixtures = V02TestOwnership.AllFixtureNames().ToList();
            int ran = leaves.Select(l => l.ClassName).Distinct().Count(fixtures.Contains);
            if (fixtures.Count > 0 && ran < fixtures.Count * FullRunFixtureRatio)
            {
                Debug.Log($"[CatMergeTown] T-077 기록 건너뜀: 일부 실행 (테스트 클래스 {ran}/{fixtures.Count})");
                return;
            }

            var now = DateTime.UtcNow;
            string stamp = $"{now:yyyy-MM-dd HH:mm} UTC · Unity {Application.unityVersion} · 배치 모드={Application.isBatchMode}";
            string body = BuildSummary(leaves, stamp);

            Directory.CreateDirectory(CatMergeTownQaMenu.RunRecordsDir);
            File.WriteAllText(SummaryPath, "# T-077 0.2V EditMode 테스트 실행 기록\n\n" + body.Replace("\r\n", "\n") + "\n");
            CatMergeTownQaMenu.ReplaceBlock(ChecklistPath, BlockKey, body);
        }

        /// <summary>영역별 표 + 실패 목록(원인 작업 ID). 순수 함수 — 테스트에서 직접 부른다.</summary>
        public static string BuildSummary(IReadOnlyList<Leaf> leaves, string stamp)
        {
            int passed = leaves.Count(l => l.Passed);
            int failed = leaves.Count(l => l.Failed);
            int other = leaves.Count - passed - failed;

            var sb = new StringBuilder();
            sb.AppendLine($"**실행 결과** ({stamp})");
            sb.AppendLine();
            sb.AppendLine($"- CatMergeTown EditMode 테스트: 전체 {leaves.Count} / 통과 {passed} / 실패 {failed} / 건너뜀·기타 {other}");
            sb.AppendLine($"- 판정: {(failed == 0 ? "**통과** (실패 0개)" : $"**실패 {failed}개** — 아래 표의 원인 작업 ID 로 후속 작업")}");
            sb.AppendLine();
            sb.AppendLine("| 영역 | 테스트 클래스 | 전체 | 통과 | 실패 | 건너뜀·기타 |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (V02Area area in Enum.GetValues(typeof(V02Area)))
            {
                var inArea = leaves.Where(l => V02TestOwnership.Of(l.ClassName).Area == area).ToList();
                if (inArea.Count == 0) continue;
                int p = inArea.Count(l => l.Passed), f = inArea.Count(l => l.Failed);
                string classes = string.Join(", ", inArea.Select(l => l.ClassName).Distinct().OrderBy(x => x, StringComparer.Ordinal));
                sb.AppendLine($"| {V02TestOwnership.AreaTitle(area)} | {classes} | {inArea.Count} | {p} | {f} | {inArea.Count - p - f} |");
            }

            var failures = leaves.Where(l => l.Failed).ToList();
            if (failures.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| 실패 테스트 | 영역 | 원인 작업 ID | 메시지 첫 줄 |");
                sb.AppendLine("|---|---|---|---|");
                foreach (var l in failures)
                {
                    var o = V02TestOwnership.Of(l.ClassName);
                    sb.AppendLine($"| `{l.ClassName}.{l.TestName}` | {V02TestOwnership.AreaTitle(o.Area)} | {o.TaskIds} | {Cell(l.Message)} |");
                }
            }
            return sb.ToString().Trim();
        }

        private static string Cell(string s) => (s ?? "").Replace("|", "\\|");

        private static string FirstLine(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Replace("\r\n", "\n").Split('\n')[0].Trim();
    }
}
