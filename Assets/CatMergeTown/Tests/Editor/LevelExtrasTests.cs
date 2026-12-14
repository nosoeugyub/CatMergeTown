using System.IO;
using System.Linq;
using CatMergeTown.Data;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-03 레벨 부가 요소 — 미션(보드 안 목표형)·버블(고단계 머지 확률)·소멸형 생산기(머지 확률 드롭, 5회 생산 뒤 사라짐)의
    /// 등장 타이밍 테이블. 기대값은 기획서 §레벨 부가 요소 표와 같다.
    /// </summary>
    public class LevelExtrasTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv")); // 12-04: 마을별 집 생산기
            _db.Recipes = RecipeTable.FromCsv(_db, ReadTable("recipes.csv")); // 12-14 마을 8~10 특제품 (이종머지) 레시피
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        private LevelExtras Load(string missions = null, string bubbles = null, string temps = null) =>
            LevelExtras.FromCsv(_db, missions ?? ReadTable(LevelExtras.MissionsTable),
                bubbles ?? ReadTable(LevelExtras.BubblesTable), temps ?? ReadTable(LevelExtras.TempGeneratorsTable));

        [Test]
        public void ShippedTables_LoadWithoutIssues()
        {
            var x = Load();
            CollectionAssert.IsEmpty(x.Issues, string.Join("\n", x.Issues));
            foreach (var v in new[] { "V01", "V02", "V03", "V04", "V05", "V06", "V07", "V08", "V09", "V10" })
            {
                Assert.AreEqual(3, x.GetMissions(v).Count, $"{v} 미션 3개");
                int steps = v == "V04" ? 3 : 2; // 버블이 처음 열리는 마을 4 는 3번에 나눠 늘린다
                Assert.AreEqual(steps, x.Bubbles.Count(b => b.VillageId == v), $"{v} 버블 단계 {steps}개");
                Assert.AreEqual(v == "V06" ? 0 : v == "V07" ? 3 : 2, x.GetTempGenerators(v).Count, $"{v} 소멸형 생산기 (마을 6 은 쉬는 마을이라 없음, 마을 7 은 처음 나오는 마을이라 3개)");
            }
        }

        [Test]
        public void Missions_OpenInLevelOrder()
        {
            var x = Load();
            CollectionAssert.AreEqual(new[] { 1, 3, 4 }, x.GetMissions("V01").Select(m => m.AfterOrder).ToArray(),
                "V01: 튜토리얼 뒤 / 공구 상자 해금 뒤 / 주문 4 뒤");
            CollectionAssert.AreEqual(new[] { 0, 2, 4 }, x.GetMissions("V02").Select(m => m.AfterOrder).ToArray(),
                "V02: 입장 / 실타래 해금 뒤 / 주문 4 뒤");
            foreach (var v in x.Missions.GroupBy(m => m.VillageId)) Assert.LessOrEqual(v.Sum(m => m.RewardGold), _db.GetVillage(v.Key).GoldPct / 10, v.Key + " 미션 골드는 작게 — 스페셜 수리 타이밍을 크게 당기지 않는다");
        }

        [Test]
        public void Bubbles_StartAfterTutorial_AndGetRicherLater()
        {
            var x = Load();
            Assert.IsNull(x.GetBubbleRule("V01", 1), "V01 튜토리얼 동안 버블 없음");
            Assert.AreEqual(3, x.GetBubbleRule("V01", 2).MinTier);
            Assert.AreEqual(5, x.GetBubbleRule("V01", 3).ChancePct);
            Assert.AreEqual(8, x.GetBubbleRule("V01", 6).ChancePct, "주문 4 뒤 더 자주 (4단계 이상)");
            Assert.AreEqual(4, x.GetBubbleRule("V01", 6).MinTier);
        }

        [Test]
        public void TempGenerators_FiveSummons_DropOnlyAfterChainIsOnBoard()
        {
            var x = Load();
            foreach (var t in x.TempGenerators)
            {
                Assert.AreEqual(LevelExtras.DefaultSummons, t.Summons, $"{t.TempGenId}: 5번 생산하면 사라진다");
                Assert.IsTrue(LevelExtras.ChainProducibleAfter(_db, _db.GetVillage(t.VillageId), t.DropFrom.ChainId, t.FromOrder), t.TempGenId);
            }
        }

        [Test]
        public void Validator_LateOrUnproducibleEntries_Reported()
        {
            // V01 주문 5 뒤 미션 = 이야기 주문(4개)에 없는 번호 → 늦다 (12-06). 마을 1 에는 실(D) 생산기가 없다 (실타래 = 마을 2 재봉소).
            string missions = "village_id,mission_no,after_order,goal,target,count,reward_gold,reward_energy,name\n" +
                              "V01,1,1,make,D:2,1,0,1,x\nV01,2,5,produce,wheat_basket,3,0,1,y\n";
            string bubbles = "village_id,from_order,min_tier,chance_pct,life_sec,expire_gold\nV01,0,1,50,5,0\n";
            string temps = "temp_gen_id,village_id,chain_id,summons,output_tier,drop_from,drop_chance_pct,from_order,max_per_village,name\n" +
                           "wheat_basket,V01,B,5,1,D:3,10,0,1,z\n";
            var x = Load(missions, bubbles, temps);
            string all = string.Join("\n", x.Issues);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.MissionsTable && i.Column == "target"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.MissionsTable && i.Column == "after_order"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.BubblesTable && i.Column == "min_tier"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.BubblesTable && i.Column == "chance_pct"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.BubblesTable && i.Column == "life_sec"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.TempGeneratorsTable && i.Column == "temp_gen_id"), all);
            Assert.IsTrue(x.Issues.Any(i => i.Table == LevelExtras.TempGeneratorsTable && i.Column == "drop_from"), all);
        }
    }
}
