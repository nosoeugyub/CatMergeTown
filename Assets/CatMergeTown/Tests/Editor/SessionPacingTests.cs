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
        private static readonly string[] Drafts = { }; // 12-14 마을 8~10 도 실제 표로 옮김 (초안 없음)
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
                Merged("orders.csv"), Table("start_board.csv"));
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

        [Test, Explicit("측정용 (12-11 D1 = 10마을 6~7일: 에너지로 접속 끊기 + 마을 분량)")]
        public void Measure_EnergyGate_Sweep()
        {
            // (회복 초, 상한, 랜덤 주문 에너지 기본, 탭당 %, V03~ 건물 비용 배수, 이야기 주문·마을 완료 에너지 배수)
            var combos = new[]
            {
                (90, 30, 1, 50f, 1.0f, 1.0f),
                (180, 40, 0, 25f, 1.6f, 0.4f),
                (180, 35, 0, 25f, 1.6f, 0.4f),
                (180, 40, 0, 25f, 1.7f, 0.3f),
                (150, 35, 0, 25f, 1.7f, 0.3f),
                (180, 35, 0, 25f, 1.8f, 0.4f),
            };
            var baseCost = _db.Homes.Rows.ToDictionary(r => r, r => r.Cost);
            var orders = _db.Villages.SelectMany(v => _db.GetOrders(v.VillageId)).ToList();
            var baseOrderEnergy = orders.ToDictionary(o => o, o => o.Energy);
            var baseStage = _db.Villages.ToDictionary(v => v, v => v.StageEnergy);
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# 에너지로 접속 끊기 + 마을 분량 실험 (12-11, 보통 봇 시드 {Seeds}개, 한 번 20분, 4시간 뒤 재접속)");
            md.AppendLine();
            md.AppendLine("V01·V02 는 그대로, V03~V10 건물 비용에만 배수. 하루 2번이어도 4시간 뒤면 에너지가 다 차서 접속 수는 같다 → 접속 수 ÷ 3, ÷ 2.");
            md.AppendLine();
            md.AppendLine("| 회복(초) | 상한 | 랜덤 주문 에너지 | 비용 배수 | 이야기·완료 에너지 | 접속 수 | 하루 3번 | 하루 2번 | 에너지0 나감 | 플레이 분 | 접속당 분 | 마을별 분 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            try
            {
                foreach (var (regen, max, bas, pct, mul, emul) in combos)
                {
                    _config.energyRegenSec = regen;
                    _config.energyMax = max;
                    _config.randomOrderEnergyBase = bas;
                    _config.randomOrderEnergyPerTapPct = pct;
                    foreach (var kv in baseCost)
                        kv.Key.Cost = kv.Key.VillageId == "V01" || kv.Key.VillageId == "V02" ? kv.Value
                            : (int)System.Math.Round(kv.Value * (kv.Key.VillageId == "V10" ? System.Math.Min(mul, 1.5f) : mul)); // V10 은 35분 상한 때문에 1.5 까지
                    foreach (var kv in baseOrderEnergy) kv.Key.Energy = (int)System.Math.Round(kv.Value * emul);
                    foreach (var kv in baseStage) kv.Key.StageEnergy = (int)System.Math.Round(kv.Value * emul);
                    var runs = Enumerable.Range(1, Seeds).Select(seed =>
                    {
                        var s = QaPlaySettings.ForSkill(QaSkill.Normal, seed);
                        s.SessionPlayGameSec = 20 * 60d;
                        return new QaPlaythrough(_db, _time).PlayAllVillages(s);
                    }).ToList();
                    double breaks = runs.Average(r => r.Villages.Sum(v => (double)v.SessionBreaksByEnergy));
                    double min = runs.Average(r => r.Villages.Sum(v => v.TotalGameSec)) / 60d;
                    var ids = runs[0].Villages.Select(v => v.VillageId).ToList();
                    string per = string.Join(" ", ids.Select(id => $"{runs.Average(r => r.Villages.Where(v => v.VillageId == id).Sum(v => v.TotalGameSec)) / 60d:0}"));
                    double ses = runs.Average(r => (double)r.Villages.Last().SessionAtEnd);
                    int stuck = runs.Count(r => !r.AllCompleted || r.Villages.Last().VillageId != "V10");
                    string warn = stuck > 0 ? $" ⚠{stuck}" : "";
                    string line = $"| {regen} | {max} | {bas}+{pct:0}% | ×{mul:0.0#} | ×{emul:0.0#} | {ses:0.0} | {ses / 3:0.0}일{warn} | {ses / 2:0.0}일 | {breaks:0.0} | {min:0} | {min / ses:0.0} | {per} |";
                    md.AppendLine(line);
                    TestContext.WriteLine(line);
                }
            }
            finally
            {
                foreach (var kv in baseCost) kv.Key.Cost = kv.Value;
                foreach (var kv in baseOrderEnergy) kv.Key.Energy = kv.Value;
                foreach (var kv in baseStage) kv.Key.StageEnergy = kv.Value;
            }
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "energy_gate_sweep.md"), md.ToString());
        }

        private (double sessions, double min, int stuck, List<(string id, double end, double min, double taps, double orders)> per, double free) RunDays(
            int seeds, int perDay, bool free, double sessionMin = 20d, System.Action<QaPlaySettings> extra = null)
        {
            var runs = Enumerable.Range(1, seeds).Select(seed =>
            {
                var s = QaPlaySettings.ForSkill(QaSkill.Normal, seed);
                s.SessionPlayGameSec = sessionMin * 60d;
                s.SessionsPerDay = perDay;
                s.SessionGapGameSec = 12d / perDay * 3600d; // 깨어 있는 12시간을 나눠 접속 (하루 3번 = 4시간)
                s.UseFreeEnergy = free;
                if (free) s.GoldRefillsPerDay = 1; // 값이 두 배가 되면 버는 것보다 비싸 첫 번째만 이득
                extra?.Invoke(s);
                var play = new QaPlaythrough(_db, _time);
                return (c: play.PlayAllVillages(s), free: play.FreeEnergyGained);
            }).ToList();
            var ids = runs[0].c.Villages.Select(v => v.VillageId).ToList();
            var per = ids.Select(id =>
            {
                var vs = runs.Select(r => r.c.Villages.FirstOrDefault(v => v.VillageId == id)).Where(v => v != null).ToList();
                return (id, vs.Average(v => (double)v.SessionAtEnd) / perDay, vs.Average(v => v.TotalGameSec) / 60d, vs.Average(v => (double)v.SuccessfulTaps), vs.Average(v => (double)v.CompletionOrder.Count));
            }).ToList();
            foreach (var r in runs) foreach (var v in r.c.Villages) if (!v.Completed) TestContext.WriteLine($"막힘 {v.VillageId}: {v.FailReason}");
            return (runs.Average(r => (double)r.c.Villages.Last().SessionAtEnd), runs.Average(r => r.c.Villages.Sum(v => v.TotalGameSec)) / 60d,
                runs.Count(r => !r.c.AllCompleted || r.c.Villages.Last().VillageId != "V10"), per, runs.Average(r => (double)r.free));
        }

        /// <summary>가장 열심히 하는 유저는 에너지를 다 쓸 때까지 한다 (실제로는 에너지가 먼저 떨어져 하루 1시간 반쯤).</summary>
        private const double HardestSessionMin = 60d;

        private static readonly (string name, int perDay, bool free, double min)[] Players =
        {
            ("하루 2번 · 20분 · 공짜 에너지 안 씀", 2, false, 20d),
            ("하루 3번 · 20분 · 공짜 에너지 안 씀", 3, false, 20d),
            ("하루 3번 · 20분 · 광고·다이아·골드 충전", 3, true, 20d),
            ("하루 6번 · 20분 · 공짜 에너지 안 씀", 6, false, 20d),
            ("하루 6번 · 20분 · 광고·다이아·골드 충전", 6, true, 20d),
            ("하루 6번 · 에너지 다 쓸 때까지 · 광고·다이아·골드 충전", 6, true, HardestSessionMin),
        };

        private void PlayersTable(System.Text.StringBuilder md, int seeds)
        {
            md.AppendLine("| 유저 | 마을별 끝낸 날 (V01 → V10) | 플레이 분 | 받은 공짜 에너지 | 10마을 |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (var (name, perDay, free, min) in Players)
            {
                var r = RunDays(seeds, perDay, free, min);
                md.AppendLine($"| {name} | {string.Join(" · ", r.per.Select(p => p.end.ToString("0.0")))} | {r.min:0} | {r.free:0} | **{r.sessions / perDay:0.0}일**{(r.stuck > 0 ? $" ⚠{r.stuck}" : "")} |");
            }
        }

        /// <summary>보기 좋은 값으로: 100 미만 5 단위, 그 위는 10 단위.</summary>
        private static int RoundCost(double v) => v < 100 ? (int)System.Math.Round(v / 5) * 5 : (int)System.Math.Round(v / 10) * 10;

        private static void WriteReport(string file, string text)
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, file), text);
            TestContext.WriteLine(text);
        }

        /// <summary>
        /// 12-14 성엽님 결정: 돈을 안 쓰는 유저 중 가장 열심히 하는 유저(하루 6번, 에너지를 다 쓸 때까지 + 광고·다이아·골드 충전)가 마을 1~10 을 33일에 끝낸다.
        /// 마을 길이는 짧고 긴 마을이 섞인다 (1·2·4·3·5·2·4·4·3·5일). 비용·단계를 바꾸면 Measure_33Days_Search 로 다시 맞춘다.
        /// </summary>
        [Test]
        public void HardestPlayer_Takes33Days_For10Villages()
        {
            var want = new[] { 1d / 6d, 2d, 4d, 3d, 5d, 2d, 4d, 4d, 3d, 5d };
            var r = RunDays(2, 6, true, HardestSessionMin);
            Assert.AreEqual(0, r.stuck, "막힌 판 없음");
            Assert.AreEqual(10, r.per.Count);
            // Building completion grants remove part of a session; compare elapsed whole launch days.
            Assert.That(System.Math.Round(r.sessions / 6d, System.MidpointRounding.AwayFromZero), Is.InRange(31d, 35d), "10마을 33일 (±2일, 일 단위)");
            double prev = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double len = r.per[i].end - prev;
                prev = r.per[i].end;
                TestContext.WriteLine($"{r.per[i].id}: {len:0.0}일 (목표 {want[i]:0}), 납품 {r.per[i].orders:0}");
                if (i == 0) Assert.That(len, Is.InRange(1d / 6d - 0.001, 0.5d), "V01 completes in one to three early sessions");
                else Assert.That(len, Is.InRange(want[i] - 0.8, want[i] + 0.8), $"{r.per[i].id} 길이(일)");
            }
        }

        // ───────── 12-14 돈 쓰는 유저 (가십하버 비율) ─────────
        // 가십하버에서 같은 돈으로 늘어나는 "하루치 에너지" 비율을 우리 게임에 옮긴다. 계산은 QA/BM밸런스_결제와진행날짜.md
        private static readonly (string name, int won, double dia, double energy, int refills)[] Payers =
        {
            // (이름, 한 달 원, 하루 다이아, 하루 묶음 에너지, 하루 다이아 충전 최대)
            // 12-15 시즌 패스(6,900원 · 에너지 85)는 첫 출시에서 뺐다 → 그 돈으로 다이아 한 줌을 더 산다고 본다 (가십하버 비율 표의 패스 몫)
            ("돈 안 씀", 0, 0, 0, 1),
            ("적게 씀", 6300, (20 + 20) / 30d, 400 / 30d, 1),
            ("보통 씀", 52200, (240 + 20) / 30d, 10 * 400 / 30d, 2),
            ("많이 씀", 238200, (2400 + 20) / 30d, 30 * 400 / 30d, 4),
        };

        /// <summary>돈을 쓰면 빨라지되 가십하버 비율(적게 ×1.07 · 보통 ×1.6 · 많이 ×3.1 이하)을 넘지 않는다.</summary>
        [Test]
        public void Payers_SpeedUp_LikeGossipHarborRatio()
        {
            var want = new[] { (0.97, 1.03), (1.02, 1.15), (1.4, 1.8), (2.3, 3.2) };
            double baseDays = 0;
            for (int i = 0; i < Payers.Length; i++)
            {
                var p = Payers[i];
                var r = RunDays(1, 6, true, HardestSessionMin, s => { s.PaidDiamondsPerDay = p.dia; s.PaidEnergyPerDay = p.energy; s.DiamondRefillsPerDay = p.refills; });
                Assert.AreEqual(0, r.stuck, $"{p.name} 막힘");
                if (i == 0) baseDays = r.sessions;
                TestContext.WriteLine($"{p.name}: {r.sessions / 6d:0.0}일 ×{baseDays / r.sessions:0.00}");
                Assert.That(baseDays / r.sessions, Is.InRange(want[i].Item1, want[i].Item2), p.name);
            }
        }

        [Test, Explicit("측정용 (12-14 돈 쓰는 유저별 10마을 날수)")]
        public void Measure_Payers()
        {
            var md = new System.Text.StringBuilder("# 돈 쓰는 유저별 10마을 (12-15, 시즌 패스 제외 · 하루 6번 + 광고 + 골드 충전 1번)\n\n| 한 번 | 유저 | 한 달 | 10마을 | 안 쓴 유저 대비 | 플레이 분/일 | 탭/일 | 채운 에너지/일 | 마을별 | 막힘 |\n|---|---|---|---|---|---|---|---|---|---|\n");
            foreach (double min in new[] { 20d, 60d })
            {
                double baseDays = 0;
                foreach (var p in Payers)
                {
                    var r = RunDays(2, 6, true, min, s => { s.PaidDiamondsPerDay = p.dia; s.PaidEnergyPerDay = p.energy; s.DiamondRefillsPerDay = p.refills; });
                    double days = r.sessions / 6d;
                    if (p.won == 0) baseDays = days;
                    md.AppendLine($"| {min:0}분 | {p.name} | {p.won:N0}원 | {days:0.0}일 | ×{baseDays / days:0.00} | {r.min / days:0} | {r.per.Sum(v => v.taps) / days:0} | {r.free / days:0} | {string.Join(" · ", r.per.Select(v => v.end.ToString("0.0")))} | {r.stuck} |");
                }
            }
            WriteReport("payers.md", md.ToString());
        }

        [Test, Explicit("측정용 (12-14 손님 3명/10명 × 주문 고르는 방식)")]
        public void Measure_OrderLine()
        {
            int shipped = _config.openOrdersMax;
            var md = new System.Text.StringBuilder("# 손님 줄과 주문 고르기 (12-14, 기준 유저)\n\n| 손님 최대 | 주문 고르기 | 10마을 | 마을별 길이 | 탭 | 납품 | 막힘 |\n|---|---|---|---|---|---|---|\n");
            foreach (int slots in new[] { 3, shipped })
                foreach (var (name, policy) in new[] { ("들어온 순서", QaOrderPolicy.LowestFirst), ("쉬운 것부터", QaOrderPolicy.EasiestFirst) })
                {
                    _config.openOrdersMax = slots;
                    var r = RunDays(Seeds, 6, true, HardestSessionMin, s => s.OrderPolicy = policy);
                    double prev = 0;
                    var lens = r.per.Select(p => { double l = p.end - prev; prev = p.end; return l.ToString("0.0"); }).ToList();
                    md.AppendLine($"| {slots} | {name} | {r.sessions / 6d:0.0}일 | {string.Join(" · ", lens)} | {r.per.Sum(p => p.taps):0} | {r.per.Sum(p => p.orders):0} | {r.stuck} |");
                }
            _config.openOrdersMax = shipped;
            WriteReport("order_line.md", md.ToString());
        }

        [Test, Explicit("측정용 (12-14 살수록 두 배: 하루 몇 번 사는 게 가장 빠른가)")]
        public void Measure_RefillLadder()
        {
            var md = new System.Text.StringBuilder("# 살수록 두 배 (12-14, 하루 6번 + 광고·다이아)\n\n| 한 번 | 골드 충전/일 | 다이아 충전/일 | 10마을 | 플레이 분/일 | 탭/일 | 공짜 에너지/일 | 막힘 |\n|---|---|---|---|---|---|---|---|\n");
            foreach (double min in new[] { 20d, 60d })
                foreach (var (g, d) in new[] { (0, 1), (1, 1), (2, 1), (3, 1), (1, 2), (99, 99) })
                {
                    var r = RunDays(1, 6, true, min, s => { s.GoldRefillsPerDay = g; s.DiamondRefillsPerDay = d; });
                    double days = r.sessions / 6d;
                    md.AppendLine($"| {min:0}분 | {g} | {d} | {days:0.0}일 | {r.min / days:0} | {r.per.Sum(p => p.taps) / days:0} | {r.free / days:0} | {r.stuck} |");
                }
            WriteReport("refill_ladder.md", md.ToString());
        }

        [Test, Explicit("측정용 (12-14 유저 종류별 날수: 광고·다이아·자주 접속)")]
        public void Measure_PlayerTypes_Now()
        {
            var md = new System.Text.StringBuilder("# 유저 종류별 10마을 날수 — 지금 표 (12-14)\n\n");
            PlayersTable(md, Seeds);
            WriteReport("player_types_now.md", md.ToString());
        }

        [Test, Explicit("측정용 (12-14 목표: 10마을 33일)")]
        public void Measure_33Days_Search()
        {
            // 마을별 목표 길이(일): 짧고 긴 마을을 섞고 구간 결말(V05·V10)을 가장 길게
            var target = new Dictionary<string, double> { ["V01"] = 1, ["V02"] = 2, ["V03"] = 4, ["V04"] = 3, ["V05"] = 5, ["V06"] = 2, ["V07"] = 4, ["V08"] = 4, ["V09"] = 3, ["V10"] = 5 };
            // 랜덤 주문 단계: 깊어질수록 같은 시간에 납품 수가 줄어 덜 반복된다
            var tiers = new Dictionary<string, (int, int)> { ["V03"] = (2, 5), ["V04"] = (2, 5), ["V05"] = (3, 6), ["V06"] = (2, 5), ["V07"] = (3, 6), ["V08"] = (3, 6), ["V09"] = (3, 6), ["V10"] = (4, 7) };
            var md = new System.Text.StringBuilder("# 10마을 33일 찾기 (12-14, 가장 열심히 하는 유저 = 하루 6번, 에너지 다 쓸 때까지 + 광고·다이아·골드 충전, 건물 한 채 3단계)\n");
            var baseCost = _db.Homes.Rows.ToDictionary(r => r, r => r.Cost);
            foreach (bool deep in new[] { true })
            {
                if (deep) foreach (var v in _db.Villages) if (tiers.TryGetValue(v.VillageId, out var t)) { v.RandomTierMin = t.Item1; v.RandomTierMax = t.Item2; }
                var mul = target.Keys.ToDictionary(k => k, k => 1d); // 지금 표에서 시작
                List<(string id, double end, double min, double taps, double orders)> per = null;
                double total = 0; int stuck = 0;
                for (int it = 0; it < 6; it++)
                {
                    foreach (var kv in baseCost) kv.Key.Cost = kv.Key.TaskId == "roof" ? 80 : RoundCost(kv.Value * mul[kv.Key.VillageId]); // 빵집 첫 단계 = 20 골드 (첫 복구 안내)
                    var r = RunDays(2, 6, true, HardestSessionMin);
                    per = r.per; total = r.sessions / 6d; stuck = r.stuck;
                    TestContext.WriteLine($"deep={deep} it={it} {total:0.0}일 막힘 {stuck} " + string.Join(" ", per.Select(p => $"{p.id}:{p.end:0.0}(x{mul[p.id]:0.0})")));
                    if (stuck > 0 || it == 5) break;
                    double prev = 0;
                    foreach (var p in per)
                    {
                        double len = System.Math.Max(0.2, p.end - prev); prev = p.end;
                        mul[p.id] *= System.Math.Max(0.4, System.Math.Min(2.5, target[p.id] / len));
                    }
                }
                md.AppendLine($"\n## 랜덤 주문 단계 {(deep ? "깊게 (V03~ 5, V05·V07~ 6, V10 7)" : "지금 그대로")}\n");
                md.AppendLine($"**{total:0.0}일**{(stuck > 0 ? " ⚠막힘" : "")}\n\n| 마을 | 목표 길이 | 잰 길이 | 비용 배수 | 비용 합 | 탭 | 납품 | 건물당 납품 |\n|---|---|---|---|---|---|---|---|");
                double before = 0;
                foreach (var p in per)
                {
                    var rows = baseCost.Keys.Where(k => k.VillageId == p.id).ToList();
                    md.AppendLine($"| {p.id} | {target[p.id]} | {p.end - before:0.0} | ×{mul[p.id]:0.0} | {rows.Sum(k => k.Cost)} | {p.taps:0} | {p.orders:0} | {p.orders / rows.Count:0.0} |");
                    before = p.end;
                }
                md.AppendLine("\n유저 종류별:\n");
                if (stuck == 0) PlayersTable(md, 2);
            }
            WriteReport("days33_search.md", md.ToString());
            // 표에 옮길 값
            WriteReport("days33_costs.csv", string.Join("\n", baseCost.Keys.Select(k => $"{k.VillageId},{k.TaskId},{k.Cost}")));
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
            md.AppendLine($"봇이 한 번 앉아서 정한 분만큼 하고 나간다. 에너지가 0 이면 기다리지 않고 바로 나간다. 다시 들어오기까지 4시간 (에너지·쿨타임이 다 찬다). 광고 없음, 생산기 업그레이드 있음, 시드 {Seeds}개 평균. 실제 표 (마을 1~10, 12-14).");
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
