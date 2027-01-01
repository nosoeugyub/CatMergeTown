using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Dialogue;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using CatMergeTown.Playtest;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-028 통합 플레이 테스트와 수용 기준 점검 (레벨 §6·콘텐츠 §6·볼륨 §5).
    /// 실제 데이터 테이블로 두 마을을 처음부터 끝까지 자동 플레이한다 (QaPlaythrough: 화면 없이 실제 서비스,
    /// 시간 배율 10배 GameTimeService, 테스트 로그 연결, 광고 없음).
    /// 결과 수치는 TestContext 출력과 에디터 메뉴 CatMergeTown/QA/Run Acceptance Playthrough (T-028) 보고서에 남는다.
    /// 점검표: Assets/CatMergeTown/QA/T-028_수용기준_점검표.md
    /// </summary>
    public class AcceptancePlaythroughTests
    {
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;
        private readonly List<Object> _cleanup = new List<Object>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _time = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _cleanup.Add(_config);
            _cleanup.Add(_time);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            // 12-04: 섬 홈 과제 표 — 자동 플레이가 골드로 집·스페셜 건물·해금 건물을 고쳐 마을을 끝낸다
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            _db.Recipes = RecipeTable.FromCsv(_db, ReadTable("recipes.csv")); // 12-14 마을 8~10 특제품 (이종머지) 레시피
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join("\n", _db.Homes.Issues));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        private static void Report(string line) => TestContext.WriteLine("[T-028] " + line);

        [Test]
        public void V01_ShippedPacing_FirstOrderFundsFirstRepair_AndNoAdsCompletes()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped);
            var db = GameDatabase.FromCsv(shipped, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            db.Homes = HomeTable.FromCsv(db, ReadTable("homes.csv"));
            db.NpcOrders = NpcOrderTable.FromCsv(db, ReadTable("npc_pool.csv"), ReadTable("npc_lines.csv"));
            db.Recipes = RecipeTable.FromCsv(db, ReadTable("recipes.csv"));
            var repairs = db.Homes.GetVillage("V01");
            Assert.AreEqual(420, repairs.Sum(r => r.Cost));
            var layout = AssetDatabase.LoadAssetAtPath<CatMergeTown.Lobby.LobbyLayout>("Assets/CatMergeTown/Data/LobbyLayout.asset");
            Assert.IsNotNull(layout);
            var actualHome = layout.GetHome("V01");
            Assert.AreEqual(420, actualHome.tasks.Sum(t => t.cost));
            foreach (var row in repairs)
                Assert.AreEqual(row.Cost, actualHome.tasks.Single(t => t.taskId == row.TaskId).cost, row.TaskId);
            Assert.LessOrEqual(repairs.Single(r => r.TaskId == "roof").Cost, db.GetOrder("V01", 1).Gold);
            foreach (var skill in new[] { QaSkill.Beginner, QaSkill.Normal })
                for (int seed = 1; seed <= 3; seed++)
                {
                    var settings = QaPlaySettings.ForSkill(skill, seed);
                    settings.SessionPlayGameSec = 1200d;
                    var v = new QaPlaythrough(db, _time).PlayVillage("V01", settings);
                    Report($"FTUE {skill}/{seed}: completed={v.Completed}; sessions={v.SessionAtEnd}; first={v.FirstDeliveryGameSec:0}s; taps={v.SuccessfulTaps}; mins={v.TotalGameSec/60d:0.0}; energy0={v.SessionBreaksByEnergy}; gold={v.GoldEarned}");
                    Assert.IsTrue(v.Completed, v.FailReason);
                    Assert.AreEqual(0, v.Log.cooldowns.Sum(c => c.adSkipCount));
                    Assert.Contains("roof", v.HomeRepairs);
                    Assert.GreaterOrEqual(v.FirstDeliveryGameSec,0d);
                    Assert.Less(v.FirstDeliveryGameSec, 120d);
                    Assert.LessOrEqual(v.SessionAtEnd,4, "V01 must not become a multi-day grind.");
                }
        }

        // ───────── 시간 배율 10배 개발·QA 빌드 ─────────

        [Test]
        public void QaBuild_TimeScale_Is10x()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<TimeScaleConfig>("Assets/CatMergeTown/Resources/CatMergeTown/TimeScaleConfig.asset");
            Assert.IsNotNull(shipped, "TimeScaleConfig 에셋");
            Assert.AreEqual(10f, shipped.devDefaultScale, "개발·QA 빌드 기본 10배 (볼륨 §2)");
            var play = new QaPlaythrough(_db, _time);
            Assert.AreEqual(10f, play.Time.Scale);
            double g0 = play.Time.Now;
            play.Clock.UtcNowSeconds += 12d;
            Assert.AreEqual(120d, play.Time.Now - g0, 1e-6, "실제 12초 = 게임 120초 = 에너지 1 회복");
        }

        // ───────── 레벨 §6-1: 광고 없이 모든 마을 끝까지 ─────────

        [Test]
        public void Level6_1_NoAds_AllVillagesCompleteToEnd()
        {
            var campaign = QaAcceptanceScenarios.NoAds(_db, _time);

            Assert.AreEqual(10, campaign.Villages.Count, "마을 10개 (12-14 달콤 숲·윙윙 꿀벌·소복 눈꽃 마을)");
            foreach (var v in campaign.Villages)
            {
                Report($"{v.VillageId}: 완료={v.Completed} 순서={string.Join("→", v.CompletionOrder)} " +
                       $"로그 생산={v.LoggedProductions} (레벨 표 {QaAcceptanceScenarios.SpecProductionCount(_db, v.VillageId)}, 시작 아이템 {v.StartItemProductionEquivalent}회분) " +
                       $"에너지 {v.StartEnergy}→{v.EndEnergy} 에너지 대기 {v.EnergyWaitGameSec:0}s 쿨타임 대기 {v.CooldownWaitGameSec:0}s " +
                       $"실제 대기(10배) {v.WaitRealSec:0.0}s 로그 에너지0 {v.Log.energyZeroSec:0}s 섬 홈 {string.Join("→", v.HomeRepairs)} 다음={v.NextVillageId}");

                Assert.IsTrue(v.Completed, $"{v.VillageId} 막힘: {v.FailReason}");
                Assert.AreEqual(0, v.Log.cooldowns.Sum(c => c.adSkipCount), "광고 없음");
                Assert.IsTrue(v.Log.completed, "테스트 로그에 완료 기록");
                // 12-04: 골드만으로 섬 홈을 고쳐 해금 건물(가장 비싼 건물)까지 — 마지막 수리 = 해금 건물
                Assert.AreEqual(_db.Homes.UnlockTask(v.VillageId).TaskId, v.HomeRepairs.Last(), "해금 건물을 고쳐 마을 완료");
                // 해금 건물은 모든 과제 뒤에 열린다 → 모든 집(주민)을 고쳤다. 늦게 온 주민 주문은 못 받고 끝날 수도 있다 (주문은 반복).
                Assert.AreEqual(_db.Homes.GetVillage(v.VillageId).Count, v.HomeRepairs.Count, "섬 홈 과제를 모두 고쳤다");
                Assert.Contains(1, v.CompletionOrder);
                Assert.AreEqual(v.SuccessfulTaps, v.LoggedProductions, "로그 생산 횟수 = 실제 탭 성공");
                Assert.AreEqual(_db.GetVillage(v.VillageId).StageGold, v.StageGoldGranted);
                Assert.AreEqual(_db.GetVillage(v.VillageId).StageEnergy, v.StageEnergyGranted);
            }

            var v1 = campaign.Villages[0];
            var v2 = campaign.Villages[1];
            Assert.AreEqual("V01", v1.VillageId);
            Assert.AreEqual(_config.energyStartFirst, v1.StartEnergy, "첫 마을 시작 에너지 20");
            Assert.AreEqual("V02", v1.NextVillageId, "마을 1 완료 → 마을 2 해금");
            Assert.AreEqual(v1.EndEnergy, v2.StartEnergy, "마을 2 시작 에너지 = 마을 1 남은 에너지 + 스테이지 보상 (유지)");
            Assert.AreEqual("V03", v2.NextVillageId, "마을 2 완료 → 마을 3 해금");
            Assert.AreEqual("V04", campaign.Villages[2].NextVillageId, "마을 3 완료 → 마을 4 해금");
            Assert.AreEqual("V05", campaign.Villages[3].NextVillageId, "마을 4 완료 → 마을 5 해금");
            Assert.AreEqual("V06", campaign.Villages[4].NextVillageId, "마을 5 완료 → 마을 6 해금");
            Assert.AreEqual("V07", campaign.Villages[5].NextVillageId, "마을 6 완료 → 마을 7 해금");
            Assert.AreEqual("V08", campaign.Villages[6].NextVillageId, "마을 7 완료 → 마을 8 해금");
            Assert.AreEqual("V09", campaign.Villages[7].NextVillageId, "마을 8 완료 → 마을 9 해금");
            Assert.AreEqual("V10", campaign.Villages[8].NextVillageId, "마을 9 완료 → 마을 10 해금");
            Assert.IsTrue(string.IsNullOrEmpty(campaign.Villages[9].NextVillageId), "마을 10 완료 → 다음 마을 준비 중 (소프트 런칭 마지막)");
            // 12-05: 봉인 아이템 칸(머지하면 한 단계 위 아이템)·손님 3명으로 에너지 여유가 생겨 에너지 대기 대신 생산기 쿨타임 대기가 생긴다
            Assert.Greater(v1.EnergyWaitGameSec + v2.EnergyWaitGameSec + v1.CooldownWaitGameSec + v2.CooldownWaitGameSec, 0d, "기다림(에너지 또는 쿨타임)이 생긴다 (레벨 §3)");
            Assert.AreEqual((v1.EnergyWaitGameSec + v1.CooldownWaitGameSec) / 10d, v1.WaitRealSec, 1e-6, "10배 빌드 실제 대기");
        }

        // ───────── 12-05 실력별 봇 (초보·보통·고수) — 결과표는 Logs/BalanceSim/skill_bots.md ─────────

        /// <summary>
        /// 실력별 봇 시간 재기용: 게임에 실린 GameConfig.asset 값(에너지 최대·회복 등)과
        /// 12-06 4단계 주민 랜덤 주문을 쓴다 (기본 GameConfig 는 코드 기본값이라 게임과 다르다).
        /// </summary>
        private void UseNpcOrders()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped, "GameConfig.asset");
            _config = Object.Instantiate(shipped);
            _cleanup.Add(_config);
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            _db.Recipes = RecipeTable.FromCsv(_db, ReadTable("recipes.csv")); // 12-14 마을 8~10 특제품 (이종머지) 레시피
            _db.NpcOrders = NpcOrderTable.FromCsv(_db, ReadTable("npc_pool.csv"), ReadTable("npc_lines.csv"));
            CollectionAssert.IsEmpty(_db.NpcOrders.Issues, string.Join("\n", _db.NpcOrders.Issues));
        }

        private const int BalanceSeeds = 2;

        /// <summary>실력별 마을마다 걸린 시간(게임 분) 평균. 모두 끝내야 한다.</summary>
        private Dictionary<string, double> AverageVillageMinutes(QaSkill skill)
        {
            var sum = new Dictionary<string, double>();
            for (int seed = 1; seed <= BalanceSeeds; seed++)
            {
                var s = QaPlaySettings.ForSkill(skill, seed);
                var run = new QaPlaythrough(_db, _time).PlayAllVillages(s);
                foreach (var v in run.Villages)
                {
                    Assert.IsTrue(v.Completed, $"{skill} 시드 {seed} {v.VillageId} 막힘: {v.FailReason}");
                    sum[v.VillageId] = (sum.TryGetValue(v.VillageId, out var t) ? t : 0d) + (v.TotalGameSec - v.EnergyWaitGameSec) / 60d / BalanceSeeds; // 12-11 D1: 에너지 대기는 나가 있는 시간 → 플레이 시간만
                }
            }
            return sum;
        }

        // ───────── 12-06 5단계: 마을 시간 목표 ─────────

        [Test]
        public void SkillBots_BeginnerNotTooFarBehind()
        {
            UseNpcOrders();
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };
            var problems = new List<string>();
            var all = new Dictionary<(QaSkill, string), double>();
            foreach (var skill in new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert })
            {
                var minutes = AverageVillageMinutes(skill);
                foreach (var vid in minutes.Keys)
                {
                    Report($"| {names[skill]} | {vid} | {minutes[vid]:0.0}분 |");
                    all[(skill, vid)] = minutes[vid];
                }
            }
            // 12-14: 마을 길이는 날수로 정한다 (SessionPacingTests.HardestPlayer_Takes33Days_For10Villages).
            // 여기서는 초보가 보통보다 너무 뒤처지지 않는지만 본다 (같은 건물에 2배 넘게 걸리면 그만둔다)
            foreach (var vid in all.Keys.Where(k => k.Item1 == QaSkill.Normal).Select(k => k.Item2).ToList())
                if (all[(QaSkill.Beginner, vid)] > all[(QaSkill.Normal, vid)] * 2d)
                    problems.Add($"초보 {vid} {all[(QaSkill.Beginner, vid)]:0}분 > 보통 {all[(QaSkill.Normal, vid)]:0}분의 2배");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void SkillBots_BeginnerNormalExpert_AllComplete_AndExpertIsFastest()
        {
            UseNpcOrders();
            const int seeds = 2; // 12-14: 마을이 길어져 한 판이 오래 걸린다 (5 → 2)
            var skills = new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert };
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };
            var total = new Dictionary<QaSkill, double>();
            var taps = new Dictionary<QaSkill, double>();
            var wasted = new Dictionary<QaSkill, double>();
            var md = new System.Text.StringBuilder();
            md.AppendLine("# 실력별 봇 시뮬레이션 (광고 없음, 시드 " + seeds + "개 평균)");
            md.AppendLine();
            md.AppendLine("| 봇 | 마을 | 끝낸 시드 | 걸린 시간(분) | 행동 | 에너지 대기 | 쿨타임 대기 | 탭 | 낭비 탭 | 회색 칸 연 수 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var skill in skills)
            {
                var runs = Enumerable.Range(1, seeds)
                    .Select(seed => new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(skill, seed)))
                    .ToList();
                foreach (string vid in runs[0].Villages.Select(v => v.VillageId))
                {
                    var vs = runs.Select(r => r.Villages.First(v => v.VillageId == vid)).ToList();
                    System.Func<System.Func<QaVillageResult, double>, double> avg = f => vs.Average(f);
                    string line = $"| {names[skill]} | {vid} | {vs.Count(v => v.Completed)}/{seeds} | {avg(v => v.TotalGameSec) / 60d:0.0} | " +
                                  $"{avg(v => v.ActionGameSec) / 60d:0.0}분 | {avg(v => v.EnergyWaitGameSec) / 60d:0.0}분 | {avg(v => v.CooldownWaitGameSec) / 60d:0.0}분 | " +
                                  $"{avg(v => v.SuccessfulTaps):0} | {avg(v => v.WastedTaps):0} | {avg(v => v.SealedOpened):0.0} |";
                    md.AppendLine(line);
                    Report(line);
                    foreach (var v in vs) Assert.IsTrue(v.Completed, $"{names[skill]} {vid} 막힘: {v.FailReason}");
                }
                total[skill] = runs.Average(r => r.Villages.Sum(v => v.TotalGameSec));
                taps[skill] = runs.Average(r => r.Villages.Sum(v => v.SuccessfulTaps));
                wasted[skill] = runs.Average(r => r.Villages.Sum(v => v.WastedTaps));
            }
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "skill_bots.md"), md.ToString());

            // 12-13 마을 7: 보통 봇은 번호 낮은 주문만 고집해 뒤 마을에서 초보(아무 주문)보다 탭이 많을 수 있다 (20판 평균 689 > 675) → 낭비 탭과 고수 비교로 본다
            Assert.Greater(wasted[QaSkill.Beginner], 0d, "초보는 낭비 탭이 있다");
            Assert.AreEqual(0d, wasted[QaSkill.Normal] + wasted[QaSkill.Expert], "보통·고수는 낭비 탭이 없다");
            Assert.Greater(taps[QaSkill.Beginner], taps[QaSkill.Expert], "초보는 고수보다 탭이 많다");
            Assert.LessOrEqual(taps[QaSkill.Expert], taps[QaSkill.Normal], "고수는 탭이 가장 적다");
            Assert.Greater(total[QaSkill.Beginner], total[QaSkill.Expert], "초보가 고수보다 오래 걸린다");
        }

        // ───────── 레벨 §6-2: 주문 순서를 바꿔도 끝낼 수 있다 ─────────

        [Test]
        public void Level6_2_Village1_TwoDifferentOrderSequences_BothComplete()
        {
            var low = QaAcceptanceScenarios.PlaySingle(_db, _time, "V01", QaOrderPolicy.LowestFirst);
            var high = QaAcceptanceScenarios.PlaySingle(_db, _time, "V01", QaOrderPolicy.HighestFirst);

            foreach (var r in new[] { low, high })
            {
                Assert.IsTrue(r.Completed, r.FailReason);
                Report($"V01 순서 {string.Join("→", r.CompletionOrder)}");
            }
            CollectionAssert.AreNotEqual(low.CompletionOrder, high.CompletionOrder, "주문 완료 순서 2가지");
        }

        /// <summary>열린 주문 중 무엇을 먼저 끝내든 가능한 모든 순서를 전부 확인한다 (아이템은 보드에 직접 놓는다).</summary>
        [TestCase("V01")]
        [TestCase("V02")]
        public void Level6_2_EveryPossibleOrderSequence_CompletesAllOrders(string village)
        {
            var sequences = new List<List<int>>();
            Explore(village, new List<int>(), sequences);
            Assert.GreaterOrEqual(sequences.Count, 2, "가능한 주문 순서가 2가지 이상");
            Report($"{village}: 가능한 주문 완료 순서 {sequences.Count}가지 — {string.Join(" / ", sequences.Select(s => string.Join("", s)))}");

            foreach (var seq in sequences)
            {
                var state = Replay(village, seq);
                Assert.IsTrue(state.Progress.AllCompleted);
            }
        }

        private void Explore(string village, List<int> prefix, List<List<int>> results)
        {
            var orders = Replay(village, prefix);
            if (orders.Progress.AllCompleted)
            {
                results.Add(new List<int>(prefix));
                return;
            }
            foreach (int no in orders.Progress.OpenOrderNos.Where(n => !prefix.Contains(n))) // 한 바퀴 (다시 열린 주문 제외)
                Explore(village, new List<int>(prefix) { no }, results);
        }

        /// <summary>순서대로 납품한다.</summary>
        private OrderService Replay(string village, List<int> sequence)
        {
            double now = 1_800_000_000d;
            var board = BoardSetup.CreateStartBoard(_db);
            var energy = new EnergyService(_config, () => now, new MemoryEnergyStateStore());
            var orders = new OrderService(_db, village, board, energy, new GoldWallet());
            orders.StartVillage();
            foreach (int no in sequence)
            {
                foreach (var r in orders.GetRequirements(orders.Progress.GetOrder(no)))
                    for (int i = 0; i < r.Count; i++)
                    {
                        Assert.IsTrue(board.TryFindNearestEmpty(Vector2Int.zero, out var cell));
                        Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(r.Item), cell));
                    }
                Assert.AreEqual(DeliverResult.Delivered, orders.TryDeliver(no), $"주문 {no}");
                // 다음 납품 전에 남은 아이템을 치워 다른 주문이 실수로 채워지지 않게 한다.
                foreach (var cell in board.Pieces().Where(p => p.Value.IsItem).Select(p => p.Key).ToList()) board.Remove(cell);
            }
            return orders;
        }

        // ───────── 완료 기준 2·3 묶음 실행 (메뉴·배치·자동 실행과 같은 코드) ─────────

        [Test]
        public void RunAll_CompletionCriteria2to3_AllPass_AndChecklistHasAutoFillBlocks()
        {
            var run = QaAcceptanceScenarios.RunAll(_db, _time);
            string report = QaAcceptanceScenarios.BuildReport(run, System.DateTime.UtcNow);
            foreach (var line in report.Replace("\r\n", "\n").Split('\n').Where(l => l.StartsWith("|") || l.StartsWith("- 자동 판정") || l.StartsWith("- 시드별")))
                Report(line);

            Assert.IsTrue(run.PassNoAds, "완료 기준 2: 광고 없이 모든 마을");
            Assert.IsTrue(run.PassOrderSequences, "완료 기준 3: 주문 순서 2가지 모두 끝까지");

            string checklist = File.ReadAllText(CatMergeTown.EditorTools.CatMergeTownQaMenu.ChecklistPath);
            foreach (var key in new[] { "STATUS", "5-0", "5-1", "5-2" })
            {
                StringAssert.Contains($"<!-- QA-AUTO:{key} -->", checklist, key);
                StringAssert.Contains($"<!-- /QA-AUTO:{key} -->", checklist, key);
            }
        }

        // ───────── 12-04 T-105: 마을 완료 = 해금 건물, 주문은 계속 ─────────

        [Test]
        public void Level6_6_VillageEndsByUnlockBuilding_NotByOrders()
        {
            var campaign = QaAcceptanceScenarios.NoAds(_db, _time);
            foreach (var v in campaign.Villages)
            {
                var unlock = _db.Homes.UnlockTask(v.VillageId);
                Assert.AreEqual(1, v.HomeRepairs.Count(t => t == unlock.TaskId), $"{v.VillageId}: 해금 건물 1번");
                foreach (var req in unlock.Requires)
                    Assert.Less(v.HomeRepairs.IndexOf(req), v.HomeRepairs.IndexOf(unlock.TaskId), $"{v.VillageId}: 선행 {req} 먼저");
                Assert.Greater(v.CompletionOrder.Count, _db.GetOrders(v.VillageId).Count, $"{v.VillageId}: 주문이 한 바퀴보다 더 나온다");
            }
        }

        // ───────── 콘텐츠 §6 (빌드로 확인 가능한 3개) ─────────

        [Test]
        public void Content6_1_EveryOrderPlayed_HasRequestAndThanksLine()
        {
            var dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
            CollectionAssert.IsEmpty(dialogue.Issues, string.Join("\n", dialogue.Issues));
            var campaign = QaAcceptanceScenarios.NoAds(_db, _time);
            int lines = 0;
            foreach (var v in campaign.Villages)
            foreach (int no in _db.GetOrders(v.VillageId).Select(o => o.OrderNo)) // 12-04: 주문은 반복된다 → 주문 표 기준
            {
                var row = dialogue.GetDialogue(v.VillageId, no);
                Assert.IsNotNull(row, $"{v.VillageId}-{no} 대사");
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.Request), $"{v.VillageId}-{no} 요청");
                Assert.IsFalse(string.IsNullOrWhiteSpace(row.Thanks), $"{v.VillageId}-{no} 감사");
                lines++;
            }
            Assert.AreEqual(40, lines, "대사 데이터 40줄 (12-06: 이야기 주문 마을당 4개, 나머지는 랜덤 주문 대사 npc_lines.csv)");
        }

        [Test]
        public void Content6_2_OpeningRestoreCompleteLobby_AreSkippable()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped, "GameConfig 에셋");
            Assert.IsTrue(shipped.openingSkippable, "오프닝 스킵");
            Assert.IsTrue(shipped.restoreCompleteSkippable, "복구 완료 스킵");
            Assert.IsTrue(shipped.lobbyCameraSkippable, "로비 카메라 스킵");
            Assert.IsFalse(shipped.restoreStageSkippable, "복구 2단계 전환은 스킵 없음 (콘텐츠 §2-5 '—')");
        }

        [Test]
        public void Content6_3_Village1Complete_NextIsVillage2_LobbyTarget()
        {
            var campaign = QaAcceptanceScenarios.NoAds(_db, _time);
            Assert.AreEqual("V02", campaign.Villages[0].NextVillageId, "로비 카메라 목표 = 마을 2 (LobbyTests 가 카메라 이동 3초를 확인)");
            // 마을 1 완료 대사가 마을 2를 예고하는지는 데이터로 기록만 남긴다 — 점검표 실패 항목 F-01.
            var dialogue = DialogueDatabase.FromCsv(ReadTable("npcs.csv"), ReadTable("order_dialogues.csv"));
            int lastNo = _db.GetOrders("V01").Max(o => o.OrderNo);
            var last = dialogue.GetDialogue("V01", lastNo);
            Assert.IsNotNull(last);
            Report($"V01-{lastNo} 감사 대사: \"{last.Thanks}\" (과수원 언급: {last.Thanks.Contains("과수원")})");
        }
    }
}
