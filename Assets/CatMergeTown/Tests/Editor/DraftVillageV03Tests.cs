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
    /// 12-08 로드맵 3차: 마을 3 레벨 시트 초안 (Data/Drafts/V03). 게임 테이블에는 아직 넣지 않고(로비·복구 그림이 없다),
    /// 실제 테이블 뒤에 초안 줄을 붙여 검증하고 봇으로 시간을 잰다. 곡선 표 V03: 새 체인 E, 최고 단계 5, 보통 봇 15분, 해금 45골드.
    /// 4차에 초안을 Data/Tables 로 옮기면 이 테스트는 지운다.
    /// </summary>
    public class DraftVillageV03Tests
    {
        private const string Village = "V03";
        private const int Seeds = 5;
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static string DraftPath(string file) =>
            Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", Village, file);

        /// <summary>실제 표 + 초안 줄 (초안의 머리줄은 실제 표와 같아야 한다).</summary>
        private static string Merged(string file)
        {
            string baseText = Table(file);
            var draft = File.ReadAllLines(DraftPath(file));
            string baseHeader = baseText.Split('\n')[0].TrimEnd('\r');
            Assert.AreEqual(baseHeader, draft[0], $"{file} 머리줄이 실제 표와 다르다");
            return baseText.TrimEnd('\r', '\n') + "\n" + string.Join("\n", draft.Skip(1)) + "\n";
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
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_time);
        }

        [Test]
        public void Draft_LoadsWithoutIssues_AndFollowsCurveRow()
        {
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join("\n", _db.Homes.Issues));
            CollectionAssert.IsEmpty(_db.NpcOrders.Issues, string.Join("\n", _db.NpcOrders.Issues));
            var extras = LevelExtras.FromCsv(_db, Merged("missions.csv"), Merged("bubbles.csv"), Merged("temp_generators.csv"));
            CollectionAssert.IsEmpty(extras.Issues, string.Join("\n", extras.Issues));

            var village = _db.GetVillage(Village);
            Assert.IsNotNull(village);
            Assert.AreEqual("V03", _db.Villages.Last().VillageId, "마을 2 다음");
            CollectionAssert.AreEquivalent(new[] { "yarn", "seed_pouch" }, village.BoardGens, "새 체인 E + 앞 체인 D 재사용");

            var orders = _db.Orders.Where(o => o.VillageId == Village).ToList();
            int top = orders.SelectMany(o => o.Req).Max(r => r.Item.Tier);
            Assert.AreEqual(5, top, "곡선 표: 요구 최고 단계 5");
            Assert.IsTrue(orders.SelectMany(o => o.Req).Any(r => r.Item.ChainId == "E"), "새 체인 E 주문");
            Assert.IsTrue(orders.SelectMany(o => o.Req).All(r => r.Item.ChainId == "E" || r.Item.ChainId == "D"),
                "보드에 있는 체인(D·E)만 요구한다");

            var homes = _db.Homes.Rows.Where(h => h.VillageId == Village).ToList();
            var unlock = homes.Single(h => h.Role == HomeTaskRole.Unlock);
            Assert.AreEqual(81, unlock.Cost, "곡선 표: 해금 건물 45골드 × 1.8 (12-11 D1 = 10마을 6~7일)");
            Assert.AreEqual(homes.Max(h => h.Cost), unlock.Cost, "해금 건물이 가장 비싸다");
            Assert.AreEqual(2, homes.Count(h => h.Role == HomeTaskRole.Augment), "증강 건물 2개 (special:1;special:2)");
            Assert.AreEqual(3, extras.Missions.Count(m => m.VillageId == Village), "곡선 표: 미션 3개");

            var dialogues = File.ReadAllLines(DraftPath("order_dialogues.csv")).Skip(1).Where(l => l.Length > 0).ToList();
            Assert.AreEqual(orders.Count, dialogues.Count, "이야기 주문마다 대사");
        }


        [Test]
        public void Draft_NormalBot_FinishesVillage3_NearTarget()
        {
            var minutes = new Dictionary<QaSkill, double>();
            foreach (var skill in new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert })
            {
                double sum = 0;
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var run = new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(skill, seed));
                    foreach (var v in run.Villages)
                        TestContext.WriteLine($"[V03 초안] {skill} 시드 {seed} {v.VillageId}: {v.TotalGameSec / 60d:0.0}분 (대기 {(v.EnergyWaitGameSec + v.CooldownWaitGameSec) / 60d:0.0}분, 골드 {v.GoldEarned}, 탭 {v.SuccessfulTaps})");
                    var v3 = run.Villages.SingleOrDefault(v => v.VillageId == Village);
                    Assert.IsNotNull(v3, $"{skill} 시드 {seed}: 마을 3 까지 가지 못했다");
                    Assert.IsTrue(v3.Completed, $"{skill} 시드 {seed} 마을 3 막힘: {v3.FailReason}");
                    sum += (v3.TotalGameSec - v3.EnergyWaitGameSec) / 60d; // 12-11: 에너지 대기는 나가 있는 시간 → 플레이 시간만
                }
                minutes[skill] = sum / Seeds;
                TestContext.WriteLine($"[V03 초안] {skill}: 평균 {minutes[skill]:0.0}분 (시드 {Seeds}개)");
            }
            Assert.That(minutes[QaSkill.Normal], Is.InRange(19d, 29d), "12-11 D1 (10마을 6~7일): 보통 봇 플레이 24분 (전 15분, ±5분, 35분 상한)");
            Assert.Greater(minutes[QaSkill.Beginner], minutes[QaSkill.Expert], "초보가 고수보다 오래 걸린다");
        }

        /// <summary>
        /// 4차: 보물상자 조각으로 생산기를 올리는 봇 vs 올리지 않는 봇 (보통, 시드 5개 평균).
        /// 업그레이드는 마을을 느리게 만들면 안 되고, 마을 2~3 에서는 실제로 레벨이 올라 있어야 한다. 마을별 시간은 로그로 남긴다.
        /// </summary>
        [Test]
        public void Draft_GeneratorUpgrades_SpeedUpLaterVillages()
        {
            var avg = new Dictionary<(bool, string), double>();
            int upgrades = 0;
            foreach (bool up in new[] { false, true })
            {
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var settings = QaPlaySettings.ForSkill(QaSkill.Normal, seed);
                    settings.UpgradeGenerators = up;
                    var run = new QaPlaythrough(_db, _time).PlayAllVillages(settings);
                    Assert.IsTrue(run.AllCompleted, $"업그레이드 {up} 시드 {seed}: " + string.Join(", ", run.Villages.Select(v => v.FailReason)));
                    foreach (var v in run.Villages)
                    {
                        avg.TryGetValue((up, v.VillageId), out double m);
                        avg[(up, v.VillageId)] = m + v.TotalGameSec / 60d / Seeds;
                        if (up) upgrades += v.Upgrades.Count;
                        if (up && seed == 1)
                            TestContext.WriteLine($"[업그레이드] {v.VillageId}: 조각 +{v.ChestPieces}, 올림 {string.Join(" ", v.Upgrades)}");
                    }
                }
            }
            foreach (var vid in avg.Keys.Select(k => k.Item2).Distinct())
                TestContext.WriteLine($"[업그레이드] {vid}: 없음 {avg[(false, vid)]:0.0}분 → 있음 {avg[(true, vid)]:0.0}분");
            Assert.Greater(upgrades, 0, "상자 조각으로 생산기를 한 번 이상 올린다");
            foreach (var vid in avg.Keys.Select(k => k.Item2).Distinct())
                Assert.LessOrEqual(avg[(true, vid)], avg[(false, vid)] * 1.05d + 0.2d, $"{vid}: 업그레이드가 마을을 느리게 만들면 안 된다");
        }
    }
}
