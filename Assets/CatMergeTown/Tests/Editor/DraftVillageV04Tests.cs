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
    /// 12-08 로드맵 4차: 마을 4 레벨 시트 초안 (Data/Drafts/V04). 실제 테이블 뒤에 마을 3 초안, 그 뒤에 마을 4 초안을 붙여
    /// 검증하고 봇으로 시간을 잰다 (생산기 업그레이드 포함). 곡선 표 V04: 새 체인 F, 최고 단계 5, 기믹 버블, 보통 봇 15분, 해금 50골드.
    /// 초안을 Data/Tables 로 옮기면 이 테스트는 지운다.
    /// </summary>
    public class DraftVillageV04Tests
    {
        private const string Village = "V04";
        private static readonly string[] Drafts = { "V03", "V04" };
        private const int Seeds = 5;
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static string DraftPath(string village, string file) =>
            Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", village, file);

        /// <summary>실제 표 + 마을 3 초안 줄 + 마을 4 초안 줄 (초안의 머리줄은 실제 표와 같아야 한다).</summary>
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
            Assert.AreEqual("V04", _db.Villages.Last().VillageId, "마을 3 다음");
            CollectionAssert.AreEquivalent(new[] { "fruit_basket", "seed_pouch" }, village.BoardGens, "12-11 깊어지는 마을: 새 체인 없이 앞 체인 C·E");

            var orders = _db.Orders.Where(o => o.VillageId == Village).ToList();
            Assert.AreEqual(6, orders.SelectMany(o => o.Req).Max(r => r.Item.Tier), "12-11 깊어지는 마을: 앞 체인 E 를 6단계까지 (가십하버식 깊이)");
            Assert.IsTrue(orders.SelectMany(o => o.Req).Any(r => r.Item.ChainId == "E"), "12-11 깊어지는 마을: 앞 체인 E 를 6단계까지 (가십하버식 깊이)");
            Assert.IsTrue(orders.SelectMany(o => o.Req).All(r => r.Item.ChainId == "C" || r.Item.ChainId == "E"),
                "보드에 있는 체인(C·E)만 요구한다");

            var homes = _db.Homes.Rows.Where(h => h.VillageId == Village).ToList();
            var unlock = homes.Single(h => h.Role == HomeTaskRole.Unlock);
            Assert.AreEqual(90, unlock.Cost, "곡선 표: 해금 건물 50골드 × 1.8 (12-11 D1 = 10마을 6~7일)");
            Assert.AreEqual(homes.Max(h => h.Cost), unlock.Cost, "해금 건물이 가장 비싸다");
            Assert.AreEqual(2, homes.Count(h => h.Role == HomeTaskRole.Augment), "증강 건물 2개 (special:1;special:2)");
            Assert.AreEqual(3, extras.Missions.Count(m => m.VillageId == Village), "미션 3개 (마을 3부터 마을마다)");
            Assert.GreaterOrEqual(extras.Bubbles.Count(b => b.VillageId == Village), 3, "곡선 표 기믹: 버블 본격 (주문 1·3·4 뒤)");

            var dialogues = File.ReadAllLines(DraftPath(Village, "order_dialogues.csv")).Skip(1).Where(l => l.Length > 0).ToList();
            Assert.AreEqual(orders.Count, dialogues.Count, "이야기 주문마다 대사");
        }


        [Test]
        public void Draft_NormalBot_FinishesVillage4_NearTarget()
        {
            var minutes = new Dictionary<QaSkill, double>();
            foreach (var skill in new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert })
            {
                double sum = 0;
                for (int seed = 1; seed <= Seeds; seed++)
                {
                    var run = new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(skill, seed));
                    var v4 = run.Villages.SingleOrDefault(v => v.VillageId == Village);
                    Assert.IsNotNull(v4, $"{skill} 시드 {seed}: 마을 4 까지 가지 못했다 — " + string.Join(", ", run.Villages.Select(v => v.FailReason)));
                    Assert.IsTrue(v4.Completed, $"{skill} 시드 {seed} 마을 4 막힘: {v4.FailReason}");
                    TestContext.WriteLine($"[V04 초안] {skill} 시드 {seed}: {v4.TotalGameSec / 60d:0.0}분 (대기 {(v4.EnergyWaitGameSec + v4.CooldownWaitGameSec) / 60d:0.0}분, 골드 {v4.GoldEarned}, 탭 {v4.SuccessfulTaps}, 업그레이드 {string.Join(" ", v4.Upgrades)})");
                    sum += (v4.TotalGameSec - v4.EnergyWaitGameSec) / 60d; // 12-11: 에너지 대기는 나가 있는 시간 → 플레이 시간만
                }
                minutes[skill] = sum / Seeds;
                TestContext.WriteLine($"[V04 초안] {skill}: 평균 {minutes[skill]:0.0}분 (시드 {Seeds}개)");
            }
            Assert.That(minutes[QaSkill.Normal], Is.InRange(24d, 34d), "12-11 D1 (10마을 6~7일): 보통 봇 플레이 29분 (전 15분, ±5분, 35분 상한, 12-11 바이블 4-2 규칙 3: 새 기믹 버블 → V03 과 같게)");
            Assert.Greater(minutes[QaSkill.Beginner], minutes[QaSkill.Expert], "초보가 고수보다 오래 걸린다");
        }
    }
}
