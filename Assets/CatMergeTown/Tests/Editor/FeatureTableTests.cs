using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 남은작업 3-2 기능 해금 표 (features.csv): 미션·상점 V03, 버블 V04, 작은 생산기 V07 (12-11 V06 → V07), 이종머지 V08, 짙은 안개 V10.
    /// 가십하버 FunctionEnableConfig 처럼 기능을 하나씩 연다 (수치 구조만 참고).
    /// </summary>
    public class FeatureTableTests
    {
        private GameConfig _config;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        /// <summary>실제 표 + 초안 V03~V10 줄.</summary>
        private static string Merged(string file)
        {
            string text = Table(file).TrimEnd('\r', '\n');
            for (int n = 3; n <= 10; n++)
            {
                var path = Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", $"V{n:00}", file);
                if (!File.Exists(path)) continue;
                text += "\n" + string.Join("\n", File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0));
            }
            return text + "\n";
        }

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        private static FeatureTable Real()
        {
            var t = FeatureTable.FromCsv(Table(FeatureTable.Table));
            CollectionAssert.IsEmpty(t.Issues, string.Join("\n", t.Issues));
            return t;
        }

        [Test]
        public void RealTable_OpensFeaturesOneByOne()
        {
            var t = Real();
            CollectionAssert.AreEquivalent(FeatureTable.Known, t.Rows.Select(r => r.FeatureId), "모든 기능이 표에 한 줄씩");
            Assert.AreEqual("V01", t.Get(FeatureTable.Merge).VillageId);
            Assert.AreEqual("V03", t.Get(FeatureTable.Mission).VillageId);
            Assert.AreEqual("V02", t.Get(FeatureTable.Shop).VillageId, "12-15 상점 V03→V02 (가십하버 1일째)");
            Assert.AreEqual("V04", t.Get(FeatureTable.Bubble).VillageId);
            Assert.AreEqual("V07", t.Get(FeatureTable.TempGenerator).VillageId);
            Assert.AreEqual("V08", t.Get(FeatureTable.CrossMerge).VillageId);

            Assert.IsFalse(t.IsUnlocked(FeatureTable.Mission, "V02"));
            Assert.IsTrue(t.IsUnlocked(FeatureTable.Mission, "V03"));
            Assert.IsTrue(t.IsUnlocked(FeatureTable.Mission, "V10"), "한 번 열리면 뒤 마을도 열림");
            Assert.IsTrue(FeatureTable.IsUnlocked(null, FeatureTable.Shop, "V01"), "표가 없으면 모두 열림");
            Assert.AreEqual("상점은 마을 2부터 열려요", t.LockedMessage(FeatureTable.Shop));
            Assert.AreEqual("미션은 마을 3부터 열려요", t.LockedMessage(FeatureTable.Mission));
        }

        [Test]
        public void BadRows_AreReported()
        {
            var t = FeatureTable.FromCsv("feature_id,village_id,name,notice\nshop,V03,상점,\nshop,V04,상점,\nflying,V02,날기,\nbubble,X,버블,\n");
            Assert.AreEqual(3, t.Issues.Count, string.Join("\n", t.Issues)); // 두 번·모르는 기능·마을 ID
            Assert.AreEqual(1, t.Rows.Count);
        }

        [Test]
        public void Extras_AreOff_BeforeTheirVillage()
        {
            var db = GameDatabase.FromCsv(_config, Table("items.csv"), Table("generators.csv"), Table("villages.csv"),
                Table("orders.csv"), Table("start_board.csv"));
            db.Extras = LevelExtras.FromCsv(db, Table(LevelExtras.MissionsTable), Table(LevelExtras.BubblesTable), Table(LevelExtras.TempGeneratorsTable));
            Assert.Greater(db.Extras.GetMissions("V01").Count, 0, "표가 없으면 V01 미션 줄이 그대로 켜짐");

            db.Extras.Features = Real();
            CollectionAssert.IsEmpty(db.Extras.GetMissions("V01"), "미션은 V03부터");
            CollectionAssert.IsEmpty(db.Extras.GetMissions("V02"));
            Assert.IsNull(db.Extras.GetBubbleRule("V02", 99), "버블은 V04부터");
            CollectionAssert.IsEmpty(db.Extras.GetTempGenerators("V01"), "작은 생산기는 V07부터");
            Assert.Greater(db.Extras.Missions.Count, 0, "줄은 지우지 않았다 — 표의 마을만 바꾸면 다시 켜진다");
        }

        [Test]
        public void Extras_AppearInEveryVillage_FromTheirUnlock()
        {
            // 12-11 남은 작업 5-3: 버블·미션·소멸형 생산기가 해금 마을부터 V10 까지 마을마다 실제로 나온다 (표대로 등장)
            var db = GameDatabase.FromCsv(_config, Merged("items.csv"), Merged("generators.csv"), Merged("villages.csv"),
                Merged("orders.csv"), Table("start_board.csv"));
            db.Extras = LevelExtras.FromCsv(db, Merged("missions.csv"), Merged("bubbles.csv"), Merged("temp_generators.csv"));
            var t = Real();
            db.Extras.Features = t;
            var missing = new System.Collections.Generic.List<string>();
            for (int n = 1; n <= 10; n++)
            {
                string v = $"V{n:00}";
                if (t.IsUnlocked(FeatureTable.Mission, v) && db.Extras.GetMissions(v).Count == 0) missing.Add($"{v} 미션");
                if (t.IsUnlocked(FeatureTable.Bubble, v) && !db.Extras.GetBubbleRules(v).Any()) missing.Add($"{v} 버블");
                if (t.IsUnlocked(FeatureTable.TempGenerator, v) && db.Extras.GetTempGenerators(v).Count == 0) missing.Add($"{v} 작은 생산기");
            }
            CollectionAssert.IsEmpty(missing, "열린 기능은 그 뒤 마을마다 줄이 있어야 한다");
            Assert.AreEqual(3, db.Extras.GetMissions("V03").Count, "미션이 처음 나오는 V03");
            Assert.IsTrue(db.Extras.GetBubbleRules("V04").Any(), "버블이 처음 나오는 V04");
            Assert.AreEqual(3, db.Extras.GetTempGenerators("V07").Count, "작은 생산기가 처음 나오는 V07 (기믹 마을이라 3개)");
            CollectionAssert.IsEmpty(db.Extras.GetTempGenerators("V06"), "V06 은 쉬는 마을");
        }

        [Test]
        public void Data_MatchesTable_NoRecipeBeforeUnlock()
        {
            var db = GameDatabase.FromCsv(_config, Merged("items.csv"), Merged("generators.csv"), Merged("villages.csv"),
                Merged("orders.csv"), Table("start_board.csv"));
            db.Extras = LevelExtras.FromCsv(db, Merged("missions.csv"), Merged("bubbles.csv"), Merged("temp_generators.csv"));
            db.Recipes = RecipeTable.FromCsv(db, Merged("recipes.csv"));
            var t = Real();
            db.Features = t;
            var issues = t.CheckData(db);
            Assert.IsTrue(issues.All(i => i.Severity == IssueSeverity.Warning), "오류 없음");
            CollectionAssert.IsEmpty(issues.Where(i => i.Table == RecipeTable.Table),
                "이종머지 데이터는 표의 마을부터");
            Assert.IsTrue(issues.All(i => i.Table == LevelExtras.MissionsTable || i.Table == LevelExtras.BubblesTable || i.Table == LevelExtras.TempGeneratorsTable),
                "꺼지는 줄은 미션·버블·작은 생산기뿐");
        }

        [Test]
        public void Notice_ShowsOncePerVillage()
        {
            var db = GameDatabase.FromCsv(_config, Table("items.csv"), Table("generators.csv"), Table("villages.csv"),
                Table("orders.csv"), Table("start_board.csv"));
            db.Features = Real();
            var state = new FeatureNoticeState();
            Assert.IsNull(BoardScreenController.TakeFeatureNotice(db, "V01", state), "V01 은 안내 없음 (튜토리얼)");
            string v02 = BoardScreenController.TakeFeatureNotice(db, "V02", state);
            StringAssert.Contains("상점", v02, "12-15 상점·스타터 번들이 V02 에서 같이 열린다");
            StringAssert.Contains("스타터 번들", v02);
            string v03 = BoardScreenController.TakeFeatureNotice(db, "V03", state);
            StringAssert.Contains("미션", v03);
            StringAssert.DoesNotContain("상점", v03);
            Assert.IsNull(BoardScreenController.TakeFeatureNotice(db, "V03", state), "한 번만");
            CollectionAssert.Contains(state.Clone().featureNoticeVillages, "V03", "저장 복사에도 남는다");
        }

        [Test]
        public void DataSourceAsset_LinksFeatures()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameDataSource>("Assets/CatMergeTown/Data/GameDataSource.asset");
            Assert.IsNotNull(source);
            Assert.IsNotNull(source.features, "GameDataSource.asset 에 features.csv 연결");
            var db = GameDatabase.Load(source);
            Assert.IsNotNull(db.Features);
            Assert.AreSame(db.Features, db.Extras.Features, "부가 표에도 같은 해금 표");
        }
    }
}
