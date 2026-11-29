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
    /// T-028: EditMode 테스트가 끝나면(Test Runner 창·명령줄 -runTests 모두) CatMergeTown 테스트 결과 요약과
    /// AcceptancePlaythroughTests 의 "[T-028]" 출력(실측 수치)을 QA/RunRecords/editmode_summary_latest.md 에 쓰고
    /// 점검표 §5-0 칸을 채운다.
    /// </summary>
    [InitializeOnLoad]
    public static class QaTestRunRecorder
    {
        private const string SummaryPath = CatMergeTownQaMenu.RunRecordsDir + "/editmode_summary_latest.md";

        static QaTestRunRecorder()
        {
            try { ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks()); }
            catch (Exception e) { Debug.LogWarning("[CatMergeTown] 테스트 결과 기록기 등록 실패: " + e.Message); }
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                try { Record(result); }
                catch (Exception e) { Debug.LogWarning("[CatMergeTown] 테스트 결과 기록 실패: " + e.Message); }
            }
        }

        private static IEnumerable<ITestResultAdaptor> Leaves(ITestResultAdaptor r) =>
            r.HasChildren ? r.Children.SelectMany(Leaves) : new[] { r };

        private static void Record(ITestResultAdaptor root)
        {
            var leaves = Leaves(root).Where(l => l.Test.FullName.StartsWith("CatMergeTown.Tests.", StringComparison.Ordinal)).ToList();
            if (leaves.Count == 0) return;

            int passed = leaves.Count(l => l.TestStatus == TestStatus.Passed);
            int failed = leaves.Count(l => l.TestStatus == TestStatus.Failed);
            int skipped = leaves.Count - passed - failed;
            var now = DateTime.UtcNow;
            string stamp = $"{now:yyyy-MM-dd HH:mm} UTC · Unity {Application.unityVersion} · 배치 모드={Application.isBatchMode}";

            var sb = new StringBuilder();
            sb.AppendLine($"**실행 결과** ({stamp})");
            sb.AppendLine();
            sb.AppendLine($"- CatMergeTown EditMode 테스트: 전체 {leaves.Count} / 통과 {passed} / 실패 {failed} / 건너뜀·기타 {skipped}");
            foreach (var f in leaves.Where(l => l.TestStatus == TestStatus.Failed))
                sb.AppendLine($"  - 실패: `{f.Test.FullName}` — {FirstLine(f.Message)}");

            var t028 = leaves.Where(l => l.Test.FullName.Contains(nameof(AcceptancePlaythroughTests))).ToList();
            if (t028.Count > 0)
            {
                sb.AppendLine($"- AcceptancePlaythroughTests: {t028.Count(l => l.TestStatus == TestStatus.Passed)}/{t028.Count} 통과");
                foreach (var l in t028)
                {
                    sb.AppendLine($"  - {(l.TestStatus == TestStatus.Passed ? "통과" : l.TestStatus.ToString())} `{l.Test.Name}`");
                    foreach (var line in (l.Output ?? "").Replace("\r\n", "\n").Split('\n').Where(x => x.StartsWith("[T-028]")))
                        sb.AppendLine($"    - {line}");
                }
            }
            string body = sb.ToString().Trim();

            Directory.CreateDirectory(CatMergeTownQaMenu.RunRecordsDir);
            File.WriteAllText(SummaryPath, "# T-028 EditMode 테스트 실행 기록\n\n" + body.Replace("\r\n", "\n") + "\n");
            CatMergeTownQaMenu.ReplaceBlock(CatMergeTownQaMenu.ChecklistPath, "5-0", body);
        }

        private static string FirstLine(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Replace("\r\n", "\n").Split('\n')[0].Trim();
    }
}
