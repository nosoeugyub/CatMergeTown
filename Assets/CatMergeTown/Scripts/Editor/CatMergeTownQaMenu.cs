using System;
using System.IO;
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
    /// 실행 기록(마크다운)과 테스트 로그(JSON·CSV)를 {persistentDataPath}/CatMergeTown/qa/ 에 쓴다.
    /// 결과 표는 Assets/CatMergeTown/QA/T-028_수용기준_점검표.md 의 "실행 기록" 칸에 붙여 넣는다.
    /// </summary>
    public static class CatMergeTownQaMenu
    {
        private const string GameConfigPath = "Assets/CatMergeTown/Data/GameConfig.asset";
        private const string TablesDir = "Assets/CatMergeTown/Data/Tables";

        [MenuItem("CatMergeTown/QA/Run Acceptance Playthrough (T-028)")]
        public static void Run() => RunTo(Path.Combine(Application.persistentDataPath, "CatMergeTown", "qa"), true);

        /// <summary>
        /// 배치 모드 실행용: Unity.exe -batchmode -quit -executeMethod CatMergeTown.EditorTools.CatMergeTownQaMenu.RunBatch -qaOut &lt;dir&gt;
        /// -qaOut 이 없으면 저장소 안 Assets/CatMergeTown/QA/RunRecords/ 에 써서 실행 기록이 커밋되게 한다.
        /// </summary>
        public static void RunBatch()
        {
            string dir = RunRecordsDir;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-qaOut") dir = args[i + 1];
            RunTo(dir, false);
            AssetDatabase.Refresh();
        }

        private const string RunRecordsDir = "Assets/CatMergeTown/QA/RunRecords";

        private static void RunTo(string dir, bool reveal)
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            bool tempConfig = config == null;
            if (tempConfig) config = ScriptableObject.CreateInstance<GameConfig>();
            var time = Resources.Load<TimeScaleConfig>("CatMergeTown/TimeScaleConfig");
            bool tempTime = time == null;
            if (tempTime) time = ScriptableObject.CreateInstance<TimeScaleConfig>();

            try
            {
                var db = GameDatabase.FromCsv(config, Read("items.csv"), Read("generators.csv"), Read("villages.csv"),
                    Read("orders.csv"), Read("augments.csv"));
                if (db.LoadIssues.Count > 0)
                    Debug.LogWarning("[CatMergeTown] 데이터 문제:\n" + string.Join("\n", db.LoadIssues));

                var now = DateTime.UtcNow;
                string report = QaAcceptanceScenarios.BuildReport(db, time, now);
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"qa_T-028_{now:yyyyMMdd_HHmmss}.md");
                File.WriteAllText(path, report);

                // 증강·광고 없는 두 마을 플레이의 테스트 로그도 같이 내보낸다.
                var campaign = QaAcceptanceScenarios.NoAugmentNoAd(db, time);
                var exported = PlaytestLogExporter.Export(campaign.LogData, dir, now);

                Debug.Log($"[CatMergeTown] T-028 QA 실행 기록: {path}\n테스트 로그: {exported.JsonPath}\n{report}");
                if (reveal) EditorUtility.RevealInFinder(path);
            }
            finally
            {
                if (tempConfig) UnityEngine.Object.DestroyImmediate(config);
                if (tempTime) UnityEngine.Object.DestroyImmediate(time);
            }
        }

        private static string Read(string file) => File.ReadAllText(Path.Combine(TablesDir, file));
    }
}
