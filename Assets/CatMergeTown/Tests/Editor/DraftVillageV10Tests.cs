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
    /// 12-09 로드맵 4차: 마을 10 레벨 시트 초안 (Data/Drafts/V10). 실제 테이블 뒤에 마을 3~9 초안, 그 뒤에 마을 10 초안을 붙여
    /// 검증하고 봇으로 시간을 잰다 (생산기 업그레이드 포함). 곡선 표 V10: 새 체인 L, 최고 단계 6 (12-09 이야기 주문 가볍게 → 5), 새 레시피 2개 (K·L), 새 기믹 짙은 안개 칸 (옆 머지 두 번에 열림), 보통 봇 25분, 해금 95골드. 소프트 런칭 마지막 마을.
    /// 초안을 Data/Tables 로 옮기면 이 테스트는 지운다.
    /// </summary>
    public class DraftVillageV10Tests
    {
        private const string Village = "V10";
        private static readonly string[] Drafts = { "V03", "V04", "V05", "V06", "V07", "V08", "V09", "V10" };
        private const int Seeds = 5;
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static string DraftPath(string village, string file) =>
            Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", village, file);

        /// <summary>실제 표 + 마을 3~10 초안 줄 (초안의 머리줄은 실제 표와 같아야 한다).</summary>
        private static string Merged(string file)
        {
            string text = Table(file).TrimEnd('\r', '\n');
            string baseHeader = text.Split('\n')[0].TrimEnd('\r');
            foreach (var v in Drafts)
            {
                var path = DraftPath(v, file);
                if (!File.Exists(path)) continue;
                var draft = File.ReadAllLines(path);
                Assert.AreEqual(baseHeader, draft[0], $"{v}/{file} 머리줄이 실제 표와 다르다");
                text += "\n" + string.Join("\n", draft.Skip(1).Where(l => l.Length > 0));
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

        [Test]
        public void Draft_LoadsWithoutIssues_AndFollowsCurveRow()
        {
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join("\n", _db.Homes.Issues));
            CollectionAssert.IsEmpty(_db.NpcOrders.Issues, string.Join("\n", _db.NpcOrders.Issues));
            CollectionAssert.IsEmpty(_db.Recipes.Issues, string.Join("\n", _db.Recipes.Issues));
            var levelIssues = DataValidator.Validate(_db).Where(i => i.Severity == IssueSeverity.Error && i.Table == GameDatabase.OrdersTable).ToList();
            CollectionAssert.IsEmpty(levelIssues, "주문 검증 (특제품은 레시피 두 재료의 생산기): " + string.Join("\n", levelIssues));
            var extras = LevelExtras.FromCsv(_db, Merged("missions.csv"), Merged("bubbles.csv"), Merged("temp_generators.csv"));
            CollectionAssert.IsEmpty(extras.Issues, string.Join("\n", extras.Issues));

            var village = _db.GetVillage(Village);
            Assert.IsNotNull(village);
            Assert.AreEqual("V10", _db.Villages.Last().VillageId, "마을 9 다음");
            CollectionAssert.AreEquivalent(new[] { "cacao_basket", "snow_box" }, village.BoardGens, "새 체인 L + 앞 체인 J 재사용 (12-11 K 뺌)");

            var orders = _db.Orders.Where(o => o.VillageId == Village).ToList();
            Assert.AreEqual(5, orders.SelectMany(o => o.Req).Where(r => r.Item.ChainId != "R").Max(r => r.Item.Tier), "12-09 이야기 주문 가볍게 (곡선 표 6 → 5): 요구 최고 단계 (특제품 R 의 단계는 번호라 빼고 센다)");
            Assert.IsTrue(orders.SelectMany(o => o.Req).Any(r => r.Item.ChainId == "L"), "새 체인 L + 앞 체인 J + 특제품 (12-11 K 뺌)");
            Assert.IsTrue(orders.SelectMany(o => o.Req).All(r => r.Item.ChainId == "J" || r.Item.ChainId == "L" || r.Item.ChainId == "R"),
                "보드에 있는 체인(J·L·R)만 요구한다");
            // 이종머지 세 번째 마을 — 새 레시피 2개 (K·L), 미션 "꿀 빙수 만들기", 마지막 이야기 주문에서 한 번 더
            var recipes = _db.Recipes.GetVillageRecipes(Village);
            Assert.AreEqual(2, recipes.Count, "마을당 레시피 2개 (기획 초안)");
            Assert.IsTrue(recipes.All(r => new[] { r.InA.ChainId, r.InB.ChainId }.OrderBy(c => c).SequenceEqual(new[] { "J", "L" })), "마을 두 체인으로 만든다");
            var finaleOrder = orders.OrderBy(o => o.OrderNo).Last();
            Assert.IsTrue(finaleOrder.Req.Any(r => r.Item.ChainId == "R"), "마지막 이야기 주문에서 특제품을 한 번 더 쓴다");
            Assert.AreEqual(2, orders.SelectMany(o => o.Req).Count(r => r.Item.ChainId == "R"), "이종 주문 2개");

            var homes = _db.Homes.Rows.Where(h => h.VillageId == Village).ToList();
            var unlock = homes.Single(h => h.Role == HomeTaskRole.Unlock);
            Assert.AreEqual(133, unlock.Cost, "곡선 표: 해금 건물 95골드 × 1.4 (12-11 D1 = 10마을 6~7일)");
            Assert.AreEqual(3, village.ThickFog.Count, "새 기믹: 짙은 안개 칸 3개 (4개면 초보 봇이 보드가 막힌다) (마을에 처음 들어갈 때 깐다)");
            Assert.AreEqual(homes.Max(h => h.Cost), unlock.Cost, "해금 건물이 가장 비싸다");
            Assert.AreEqual(2, homes.Count(h => h.Role == HomeTaskRole.Augment), "증강 건물 2개 (special:1;special:2)");
            Assert.AreEqual(3, extras.Missions.Count(m => m.VillageId == Village), "미션 3개 (마을 3부터 마을마다)");
            Assert.IsTrue(extras.Missions.Any(m => m.VillageId == Village && m.Goal == MissionGoal.Make && m.Target.StartsWith("R:")), "미션 '꿀 빙수 만들기'");

            var dialogues = File.ReadAllLines(DraftPath(Village, "order_dialogues.csv")).Skip(1).Where(l => l.Length > 0).ToList();
            Assert.AreEqual(orders.Count, dialogues.Count, "이야기 주문마다 대사");
        }


        [Test]
        public void Draft_NormalBot_FinishesVillage10_NearTarget()
        {
            var minutes = new Dictionary<QaSkill, double>();
            foreach (var skill in new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert })
            {
                double sum = 0;
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var run = new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(skill, seed));
                    var v10 = run.Villages.SingleOrDefault(v => v.VillageId == Village);
                    Assert.IsNotNull(v10, $"{skill} 시드 {seed}: 마을 10 까지 가지 못했다 — " + string.Join(", ", run.Villages.Select(v => v.FailReason)));
                    Assert.IsTrue(v10.Completed, $"{skill} 시드 {seed} 마을 10 막힘: {v10.FailReason}");
                    TestContext.WriteLine($"[V10 초안] {skill} 시드 {seed}: {v10.TotalGameSec / 60d:0.0}분 (대기 에너지 {v10.EnergyWaitGameSec / 60d:0.0}·쿨타임 {v10.CooldownWaitGameSec / 60d:0.0}분, 시작 에너지 {v10.StartEnergy}, 골드 {v10.GoldEarned}, 탭 {v10.SuccessfulTaps}, 업그레이드 {string.Join(" ", v10.Upgrades)}, 칸 비우기 머지 {v10.FreedByMerge}·버림 {v10.Discarded}, 이종머지 {v10.CrossMerges}, 짙은 안개 {v10.ThickFogPlaced}칸 중 {v10.ThickFogOpened}칸 열림, 납품 순서 {string.Join(",", v10.CompletionOrder)})");
                    if (skill == QaSkill.Normal) // 보통 봇은 이야기 주문을 번호 순서로 한다. 초보·고수는 손님 주문 골드로 먼저 끝낼 수 있다
                        Assert.GreaterOrEqual(v10.CrossMerges, 1, "보통 봇이 이종머지로 특제품을 만든다");
                    if (skill == QaSkill.Normal)
                        Assert.Greater(v10.ThickFogPlaced, 0, "짙은 안개 칸이 깔린다 (마을 10 기믹)");
                    sum += (v10.TotalGameSec - v10.EnergyWaitGameSec) / 60d; // 12-11: 에너지 대기는 나가 있는 시간 → 플레이 시간만
                }
                minutes[skill] = sum / Seeds;
                TestContext.WriteLine($"[V10 초안] {skill}: 평균 {minutes[skill]:0.0}분 (시드 {Seeds}개)");
            }
            Assert.That(minutes[QaSkill.Normal], Is.InRange(29d, 36d), "12-11 D1 (10마을 6~7일): 보통 봇 플레이 34분 (전 25분, ±5분, 35분 상한)");
            Assert.Greater(minutes[QaSkill.Beginner], minutes[QaSkill.Expert], "초보가 고수보다 오래 걸린다");
        }
    }
}
