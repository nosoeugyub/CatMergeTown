using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Playtest;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 레벨 기획 개선안 A (`QA/레벨기획_개선안_가십하버참고.md`): 소프트 런칭 10마을이 "며칠" 분량인지 잰다.
    /// 봇이 하루 N번 접속해 한 번에 M분씩 하고, 에너지가 0 이면 기다리지 않고 나간다. 나가 있는 4시간 동안 에너지·쿨타임이 돈다.
    /// 실제 표 + 마을 3~10 초안을 붙여 돌리고 결과표를 Logs/BalanceSim/session_days.md 에 남긴다.
    /// 측정용이라 [Explicit] — 이름으로 골라 돌린다. 초안을 Data/Tables 로 옮기면 Merged 를 Table 로 바꾼다.
    /// </summary>
    public class SessionPacingTests
    {
        private static readonly string[] Drafts = { "V03", "V04", "V05", "V06", "V07", "V08", "V09", "V10" };
        private const int Seeds = 3;
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static string Merged(string file)
        {
            string text = Table(file).TrimEnd('\r', '\n');
            foreach (var v in Drafts)
            {
                var path = Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", v, file);
                if (!File.Exists(path)) continue;
                text += "\n" + string.Join("\n", File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0));
            }
            return text + "\n";
        }

        [SetUp]
        public void SetUp()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped, "GameConfig.asset");
            _config = Object.Instantiate(shipped);
            _time = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _db = GameDatabase.FromCsv(_config, Merged("items.csv"), Merged("generators.csv"), Merged("villages.csv"),
                Merged("orders.csv"), Merged("augments.csv"), Table("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, Merged("homes.csv"));
            _db.NpcOrders = NpcOrderTable.FromCsv(_db, Merged("npc_pool.csv"), Merged("npc_lines.csv"));
            _db.Recipes = RecipeTable.FromCsv(_db, Merged("recipes.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_time);
        }

        private sealed class Scenario
        {
            public string Name;
            public QaSkill Skill;
            public int SessionsPerDay;
            public double SessionMin;

            /// <summary>-1 이면 GameConfig 값 그대로. 랜덤 주문 에너지 보상 = base + 탭 × pct%.</summary>
            public float OrderEnergyPerTapPct = -1f;
            public int OrderEnergyBase = -1;
        }

        [Test, Explicit("측정용 (12-10 접속 세션 시나리오)")]
        public void Measure_SoftLaunch10Villages_DaysBySessionScenario()
        {
            var scenarios = new[]
            {
                new Scenario { Name = "보통 · 하루 3번 · 20분", Skill = QaSkill.Normal, SessionsPerDay = 3, SessionMin = 20 },
                new Scenario { Name = "보통 · 하루 3번 · 15분", Skill = QaSkill.Normal, SessionsPerDay = 3, SessionMin = 15 },
                new Scenario { Name = "보통 · 하루 2번 · 20분", Skill = QaSkill.Normal, SessionsPerDay = 2, SessionMin = 20 },
                new Scenario { Name = "초보 · 하루 3번 · 20분", Skill = QaSkill.Beginner, SessionsPerDay = 3, SessionMin = 20 },
                // 에너지가 막는 힘을 보려고 랜덤 주문 에너지 보상만 바꿔 본다 (게임 값: base 1 + 탭 50%)
                new Scenario { Name = "보통 · 하루 3번 · 20분 · 랜덤 주문 에너지 탭 25%", Skill = QaSkill.Normal, SessionsPerDay = 3, SessionMin = 20, OrderEnergyPerTapPct = 25f },
                new Scenario { Name = "보통 · 하루 3번 · 20분 · 랜덤 주문 에너지 1개 고정", Skill = QaSkill.Normal, SessionsPerDay = 3, SessionMin = 20, OrderEnergyPerTapPct = 0f },
                new Scenario { Name = "보통 · 하루 3번 · 20분 · 랜덤 주문 에너지 0", Skill = QaSkill.Normal, SessionsPerDay = 3, SessionMin = 20, OrderEnergyPerTapPct = 0f, OrderEnergyBase = 0 },
            };
            float basePct = _config.randomOrderEnergyPerTapPct;
            int baseBase = _config.randomOrderEnergyBase;

            var md = new System.Text.StringBuilder();
            md.AppendLine("# 접속 세션 시나리오 — 소프트 런칭 10마을은 며칠인가 (12-10)");
            md.AppendLine();
            md.AppendLine($"봇이 한 번 앉아서 정한 분만큼 하고 나간다. 에너지가 0 이면 기다리지 않고 바로 나간다. 다시 들어오기까지 4시간 (에너지·쿨타임이 다 찬다). 증강·광고 없음, 생산기 업그레이드 있음, 시드 {Seeds}개 평균. 실제 표 + Drafts V03~V10.");
            md.AppendLine();

            foreach (var sc in scenarios)
            {
                _config.randomOrderEnergyPerTapPct = sc.OrderEnergyPerTapPct >= 0f ? sc.OrderEnergyPerTapPct : basePct;
                _config.randomOrderEnergyBase = sc.OrderEnergyBase >= 0 ? sc.OrderEnergyBase : baseBase;
                var runs = Enumerable.Range(1, Seeds).Select(seed =>
                {
                    var s = QaPlaySettings.ForSkill(sc.Skill, seed);
                    s.SessionPlayGameSec = sc.SessionMin * 60d;
                    return new QaPlaythrough(_db, _time).PlayAllVillages(s);
                }).ToList();

                md.AppendLine($"## {sc.Name}");
                md.AppendLine();
                md.AppendLine("| 마을 | 끝낸 시드 | 플레이 시간(분) | 끝낸 접속 번호 | 끝낸 날 | 이 마을에서 나간 횟수 | 그중 에너지 0 | 탭 |");
                md.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (string vid in runs[0].Villages.Select(v => v.VillageId))
                {
                    var vs = runs.Select(r => r.Villages.FirstOrDefault(v => v.VillageId == vid)).Where(v => v != null).ToList();
                    double session = vs.Average(v => (double)v.SessionAtEnd);
                    string line = $"| {vid} | {vs.Count(v => v.Completed)}/{Seeds} | {vs.Average(v => v.TotalGameSec) / 60d:0.0} | {session:0.0} | " +
                                  $"{session / sc.SessionsPerDay:0.0}일째 | {vs.Average(v => (double)v.SessionBreaks):0.0} | {vs.Average(v => (double)v.SessionBreaksByEnergy):0.0} | {vs.Average(v => (double)v.SuccessfulTaps):0} |";
                    md.AppendLine(line);
                    TestContext.WriteLine($"[{sc.Name}] {line}");
                    foreach (var v in vs) if (!v.Completed) TestContext.WriteLine($"  막힘 {vid}: {v.FailReason}");
                }
                double totalMin = runs.Average(r => r.Villages.Sum(v => v.TotalGameSec)) / 60d;
                double sessions = runs.Average(r => (double)r.Villages.Last().SessionAtEnd);
                md.AppendLine();
                int stuck = runs.Count(r => !r.AllCompleted || r.Villages.Last().VillageId != "V10");
                md.AppendLine($"**합계**: 플레이 {totalMin:0}분, 접속 {sessions:0.0}번 = **{sessions / sc.SessionsPerDay:0.0}일**" + (stuck > 0 ? $" (⚠ {stuck}개 시드가 V10까지 못 감)" : ""));
                md.AppendLine();
                TestContext.WriteLine($"[{sc.Name}] 합계 플레이 {totalMin:0}분, 접속 {sessions:0.0}번 = {sessions / sc.SessionsPerDay:0.0}일");
            }

            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "session_days.md"), md.ToString());
        }
    }
}
