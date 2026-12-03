using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-003 완료 기준: 챕터 1·2 레벨 데이터가 레벨 기획서 §1·§2, 메커닉 §3 과 일치한다.
    /// 기대값은 기획서 표를 그대로 옮긴 것이다 (데이터 테이블을 고치면 이 테스트로 어긋남을 찾는다).
    /// </summary>
    public class LevelDataTests
    {
        private static readonly string[] Villages = { "V01", "V02" };

        private GameConfig _config;

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private GameDatabase Load(string villages = null, string orders = null) =>
            GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villages ?? ReadTable("villages.csv"), orders ?? ReadTable("orders.csv"), ReadTable("augments.csv"));

        private static string ReplaceOnLine(string csv, int line, string oldText, string newText)
        {
            var lines = csv.Replace("\r\n", "\n").Split('\n');
            Assert.That(lines[line - 1], Does.Contain(oldText), $"{line}행에 '{oldText}' 가 없다");
            lines[line - 1] = lines[line - 1].Replace(oldText, newText);
            return string.Join("\n", lines);
        }

        // ───────── 행 수 · 아이템 체인 (레벨 §1) ─────────

        [Test]
        public void RowCounts_MatchVolume()
        {
            var db = Load();
            Assert.AreEqual(32, db.Items.Count, "items");
            Assert.AreEqual(4, db.Generators.Count, "generators");
            Assert.AreEqual(2, db.Villages.Count, "villages");
            Assert.AreEqual(12, db.Orders.Count, "orders");
            Assert.AreEqual(21, db.Augments.Count, "augments");
            foreach (var v in Villages) Assert.AreEqual(6, db.GetOrders(v).Count, $"{v} 주문 수");
        }

        [Test]
        public void ItemChains_MatchLevelTable()
        {
            var expected = new Dictionary<string, string[]>
            {
                { "A", new[] { "밀", "밀가루", "반죽", "식빵", "크림빵", "케이크", "웨딩 케이크", "빵 궁전" } },
                { "B", new[] { "나뭇가지", "판자", "나무 상자", "의자", "테이블", "책장", "옷장", "나무 집" } },
                { "C", new[] { "사과", "사과 주스", "사과 잼", "사과 파이", "과일 타르트", "과일 케이크", "과일 탑", "과일 마차" } },
                { "D", new[] { "실", "천 조각", "리본", "쿠션", "이불", "커튼", "텐트", "열기구" } },
            };
            var gens = new Dictionary<string, (string id, string name)>
            {
                { "A", ("wheat_basket", "밀 바구니") },
                { "B", ("tool_box", "공구 상자") },
                { "C", ("fruit_basket", "과일 바구니") },
                { "D", ("yarn", "실타래") },
            };

            var db = Load();
            foreach (var kv in expected)
            {
                Assert.AreEqual(8, db.GetMaxTier(kv.Key), $"체인 {kv.Key} 최고 단계");
                for (int tier = 1; tier <= 8; tier++)
                {
                    Assert.IsTrue(db.TryGetItem(new ItemRef(kv.Key, tier), out var row), $"{kv.Key}:{tier}");
                    Assert.AreEqual(kv.Value[tier - 1], row.Name, $"{kv.Key}:{tier} 이름");
                }

                var gen = db.GetGenerator(gens[kv.Key].id);
                Assert.IsNotNull(gen, gens[kv.Key].id);
                Assert.AreEqual(kv.Key, gen.ChainId);
                Assert.AreEqual(gens[kv.Key].name, gen.Name);
                // M3 / §3: 생산량 10, 쿨타임 180초
                Assert.AreEqual(10, db.GetCapacity(gen));
                Assert.AreEqual(180, db.GetCooldownSec(gen));
            }
        }

        // ───────── 완료 기준 1: 생산 횟수 58, 복구 100% ─────────

        [Test]
        public void Orders_ProductionsSum58_RestoreSum100()
        {
            var db = Load();
            int[] expectedProductions = { 2, 4, 8, 8, 12, 16 }; // 플레이테스트 2026-12-01: 마지막 주문 크림빵→식빵·이불→쿠션
            int[] expectedRestore = { 10, 15, 15, 15, 20, 25 };
            int[] expectedCumulative = { 10, 25, 40, 55, 75, 100 };

            foreach (var v in Villages)
            {
                var orders = db.GetOrders(v);
                CollectionAssert.AreEqual(expectedProductions, orders.Select(o => GameDatabase.RequiredProductions(o)).ToArray(), $"{v} 주문별 생산 횟수");
                CollectionAssert.AreEqual(expectedRestore, orders.Select(o => o.RestorePct).ToArray(), $"{v} 복구 기여");

                int cum = 0;
                CollectionAssert.AreEqual(expectedCumulative, orders.Select(o => cum += o.RestorePct).ToArray(), $"{v} 누적 복구율");

                Assert.AreEqual(50, db.GetVillageProductions(v), $"{v} 생산 횟수 합 (58 → 50)");
                Assert.AreEqual(100, orders.Sum(o => o.RestorePct), $"{v} 복구 기여 합");
            }
        }

        [Test]
        public void Orders_RequirementsAndNpcs_MatchLevelTable()
        {
            var expected = new Dictionary<string, (string npc, string req)[]>
            {
                // 콘텐츠 §2-2: N01 빵집 주인, N02 항구 선장, N03 목수, N04 마을 이장
                {
                    "V01", new[]
                    {
                        ("N01", "A:2x1"), ("N01", "A:3x1"), ("N02", "A:4x1"),
                        ("N03", "B:2x2;A:3x1"), ("N02", "B:3x1;A:4x1"), ("N04", "B:4x1;A:4x1"),
                    }
                },
                // N05 과수원 할머니, N06 재봉사, N07 우체부, N08 언덕 촌장
                {
                    "V02", new[]
                    {
                        ("N05", "C:2x1"), ("N05", "C:3x1"), ("N06", "D:2x2;C:3x1"),
                        ("N07", "C:4x1"), ("N06", "D:4x1;C:3x1"), ("N08", "D:4x1;C:4x1"),
                    }
                },
            };

            var db = Load();
            foreach (var kv in expected)
            {
                var orders = db.GetOrders(kv.Key);
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    Assert.AreEqual(i + 1, orders[i].OrderNo);
                    Assert.AreEqual(kv.Value[i].npc, orders[i].NpcId, $"{kv.Key}-{i + 1} npc");
                    Assert.AreEqual(kv.Value[i].req, string.Join(";", orders[i].Req.Select(r => r.ToString())), $"{kv.Key}-{i + 1} req");
                }
            }
        }

        // ───────── 완료 기준 2: 골드 115 · 에너지 14 · 스테이지 50/10 ─────────

        [Test]
        public void Rewards_OrderAndStageTotals()
        {
            var db = Load();
            int[] expectedGold = { 10, 15, 15, 20, 25, 30 };
            int[] expectedEnergy = { 2, 2, 3, 3, 4, 5 }; // 마지막 주문도 에너지 5 (플레이테스트)

            foreach (var v in Villages)
            {
                var orders = db.GetOrders(v);
                CollectionAssert.AreEqual(expectedGold, orders.Select(o => o.Gold).ToArray(), $"{v} 주문 골드");
                CollectionAssert.AreEqual(expectedEnergy, orders.Select(o => o.Energy).ToArray(), $"{v} 주문 에너지");
                Assert.AreEqual(115, orders.Sum(o => o.Gold), $"{v} 주문 골드 합");
                Assert.AreEqual(19, orders.Sum(o => o.Energy), $"{v} 주문 에너지 합 (14 → 19)");

                var village = db.GetVillage(v);
                Assert.AreEqual(50, village.StageGold, $"{v} 스테이지 골드");
                Assert.AreEqual(10, village.StageEnergy, $"{v} 스테이지 에너지");
            }
        }

        // ───────── 완료 기준 3: 생산기 해금 ─────────

        [Test]
        public void GeneratorUnlocks_ToolBoxV01Order3_YarnV02Order2()
        {
            var db = Load();

            Assert.AreEqual(3, db.GetUnlockOrder("V01", "tool_box")?.OrderNo, "공구 상자 = 마을 1 주문 3");
            Assert.AreEqual(2, db.GetUnlockOrder("V02", "yarn")?.OrderNo, "실타래 = 마을 2 주문 2");

            // 해금은 각 마을에 하나씩만
            Assert.AreEqual(1, db.GetOrders("V01").Count(o => !string.IsNullOrEmpty(o.UnlockGen)));
            Assert.AreEqual(1, db.GetOrders("V02").Count(o => !string.IsNullOrEmpty(o.UnlockGen)));

            // 시작 배치: 마을 1 = 밀 바구니 + 밀 2개, 마을 2 = 과일 바구니 (해금 생산기는 처음엔 없다)
            var v1 = db.GetVillage("V01");
            CollectionAssert.AreEqual(new[] { "wheat_basket" }, v1.BoardLayout.Select(p => p.GenId).ToArray());
            Assert.AreEqual("A:1x2", string.Join(";", v1.StartItems.Select(s => s.ToString())));

            var v2 = db.GetVillage("V02");
            CollectionAssert.AreEqual(new[] { "fruit_basket" }, v2.BoardLayout.Select(p => p.GenId).ToArray());
            Assert.IsEmpty(v2.StartItems);
        }

        // ───────── 증강 등장 기준 ─────────

        [Test]
        public void AugmentThresholds_TutorialOrEntry_ThenSpecials()
        {
            var db = Load();

            // 12-03: 첫 증강(튜토리얼/입장) 1 + 스페셜 가구·특이 건물 수리마다 1 (마을당 스페셜 2)
            var v1 = db.GetVillage("V01").AugmentThresholds;
            Assert.AreEqual(3, v1.Count, "첫 증강 1 + 스페셜 2");
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, v1[0].Kind, "마을 1 = 튜토리얼(주문 1) 후");
            Assert.AreEqual(1, v1[0].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[1].Kind);
            Assert.AreEqual(1, v1[1].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[2].Kind);
            Assert.AreEqual(2, v1[2].Value);

            var v2 = db.GetVillage("V02").AugmentThresholds;
            Assert.AreEqual(3, v2.Count, "첫 증강 1 + 스페셜 2");
            Assert.AreEqual(AugmentTriggerKind.Entry, v2[0].Kind, "마을 2 = 입장 직후");
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[1].Kind);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[2].Kind);
        }

        // ───────── 완료 기준 4: 증강 21행 ─────────

        private static readonly (string id, string pool, string effect, string target, float value, string valid)[] ExpectedAugments =
        {
            ("A1", "V01", "bonus_output", "wheat_basket", 25, "1-6"),
            ("A2", "V01", "extra_recipe", "tool_box>A", 1, "4-6"),
            ("A3", "V01", "order_discount", "B:2", 1, "4"),
            ("A4", "V01", "return_on_deliver", "B", 2, "4-6"),
            ("A5", "V01", "merge_luck", "A", 10, "1-6"),
            ("A6", "V01", "cooldown_down", "wheat_basket", 30, "1-6"),
            ("A7", "V01", "capacity_up", "tool_box", 4, "4-6"),
            ("A8", "V01", "gold_up", "*", 30, "*"),
            ("B1", "V02", "bonus_output", "fruit_basket", 25, "1-6"),
            ("B2", "V02", "extra_recipe", "yarn>C", 1, "3-6"),
            ("B3", "V02", "order_discount", "D:2", 1, "3"),
            ("B4", "V02", "return_on_deliver", "C", 2, "1-6"),
            ("B5", "V02", "merge_luck", "D", 10, "3-6"),
            ("B6", "V02", "cooldown_down", "yarn", 30, "3-6"),
            ("B7", "V02", "capacity_up", "fruit_basket", 4, "1-6"),
            ("B8", "V02", "stage_gold_up", "*", 50, "6"),
            ("F1", "fallback", "merge_luck", "*", 5, "*"),
            ("F2", "fallback", "bonus_output", "*", 10, "*"),
            ("F3", "fallback", "return_on_deliver", "most_used", 1, "*"),
            ("F4", "fallback", "cooldown_down", "*", 15, "*"),
            ("F5", "fallback", "gold_up", "*", 15, "*"),
        };

        private static List<int> ExpandOrders(string valid)
        {
            var list = new List<int>();
            int dash = valid.IndexOf('-');
            if (dash < 0) list.Add(int.Parse(valid));
            else for (int i = int.Parse(valid.Substring(0, dash)); i <= int.Parse(valid.Substring(dash + 1)); i++) list.Add(i);
            return list;
        }

        [Test]
        public void Augments_MatchLevelTable()
        {
            var db = Load();
            Assert.AreEqual(ExpectedAugments.Length, db.Augments.Count);
            CollectionAssert.AreEqual(ExpectedAugments.Select(e => e.id).ToArray(), db.Augments.Select(a => a.AugId).ToArray(), "ID 순서");

            foreach (var e in ExpectedAugments)
            {
                var a = db.GetAugment(e.id);
                Assert.IsNotNull(a, e.id);
                Assert.AreEqual(e.pool, a.Pool, $"{e.id} pool");
                Assert.AreEqual(e.effect, a.EffectType, $"{e.id} effect_type");
                Assert.AreEqual(e.target, a.Target, $"{e.id} target");
                Assert.AreEqual(e.value, a.Value, 0.0001f, $"{e.id} value");
                if (e.valid == "*")
                    Assert.IsTrue(a.AllOrdersValid, $"{e.id} valid_orders = 전부");
                else
                {
                    Assert.IsFalse(a.AllOrdersValid, $"{e.id} valid_orders");
                    CollectionAssert.AreEqual(ExpandOrders(e.valid), a.ValidOrders, $"{e.id} valid_orders");
                }
            }

            // 갈래 분포: 마을별 효율 5 · 속도 2 · 수익 1, 대체 효율 3 · 속도 1 · 수익 1
            foreach (var v in Villages)
            {
                var pool = db.GetVillageAugments(v);
                Assert.AreEqual(5, pool.Count(a => a.Branch == AugmentBranch.Efficiency), $"{v} 효율");
                Assert.AreEqual(2, pool.Count(a => a.Branch == AugmentBranch.Speed), $"{v} 속도");
                Assert.AreEqual(1, pool.Count(a => a.Branch == AugmentBranch.Profit), $"{v} 수익");
            }
            var fallback = db.GetFallbackAugments();
            Assert.AreEqual(3, fallback.Count(a => a.Branch == AugmentBranch.Efficiency));
            Assert.AreEqual(1, fallback.Count(a => a.Branch == AugmentBranch.Speed));
            Assert.AreEqual(1, fallback.Count(a => a.Branch == AugmentBranch.Profit));
        }

        // ───────── 완료 기준 5: 검증 오류 0건 ─────────

        [Test]
        public void Validator_ProjectData_NoErrors()
        {
            var issues = DataValidator.Validate(Load());
            Assert.IsEmpty(issues, string.Join("\n", issues));

            var source = CatMergeTownDataAssets.EnsureAssets();
            var projectIssues = DataValidator.Validate(GameDatabase.Load(source));
            Assert.IsEmpty(projectIssues, string.Join("\n", projectIssues));
        }

        // ───────── §3 기본값 설정 ─────────

        [Test]
        public void ConfigAsset_HasMechanicsDefaults()
        {
            var c = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            Assert.IsNotNull(c, CatMergeTownDataAssets.GameConfigPath);
            Assert.AreEqual(7, c.boardWidth);
            Assert.AreEqual(7, c.boardHeight, "보드 기본 7×7 (성엽님 결정 11-29)");
            Assert.AreEqual(30, c.energyMax, "플레이테스트 2026-12-01: 자연 회복 상한 5 → 30");
            Assert.AreEqual(120, c.energyRegenSec);
            Assert.AreEqual(20, c.energyStartFirst);
            Assert.AreEqual(10, c.genCapacity);
            Assert.AreEqual(180, c.genCooldownSec);
            Assert.AreEqual(4, c.villageInventoryBase);
            Assert.AreEqual(2, c.openOrdersMax);
            Assert.AreEqual(1, c.rerollPerVillage);
            Assert.AreEqual(2, c.capExtraRecipe);
            Assert.AreEqual(50f, c.capBonusOutputPct);
            Assert.AreEqual(30f, c.capMergeLuckPct);
            Assert.AreEqual(50f, c.capCooldownDownPct);
            Assert.AreEqual(10, c.capCapacityUp);
            Assert.AreEqual(100f, c.capGoldUpPct);
            Assert.AreEqual(5, c.adDailyLimit);
            Assert.AreEqual(10f, c.devTimeScale);
            Assert.AreEqual(2, c.minOrdersAfterLastAugment, "레벨 §2 N=2");
        }

        // ───────── 레벨 규칙 검증 (잘못된 데이터를 잡는지) ─────────

        [Test]
        public void Validator_RestoreSumNot100_Reported()
        {
            // orders.csv 2행 = V01-1, 복구 기여 10 → 5
            var orders = ReplaceOnLine(ReadTable("orders.csv"), 2, "A:2x1,10,2,10,", "A:2x1,10,2,5,");
            var issues = DataValidator.Validate(Load(orders: orders));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.OrdersTable && i.Column == "restore_pct" && i.Message.Contains("V01")),
                string.Join("\n", issues));
        }

        [Test]
        public void Validator_GeneratorUnlockedTooLate_Reported()
        {
            // 공구 상자 해금을 주문 3 → 주문 5 로 옮기면 주문 4(판자)를 만들 수 없다.
            var orders = ReadTable("orders.csv");
            orders = ReplaceOnLine(orders, 4, ",tool_box", ",");
            orders = ReplaceOnLine(orders, 6, "B:3x1;A:4x1,25,4,20,", "B:3x1;A:4x1,25,4,20,tool_box");
            var issues = DataValidator.Validate(Load(orders: orders));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.OrdersTable && i.Line == 5 && i.Column == "req" && i.Message.Contains("B")),
                string.Join("\n", issues));
        }

        [Test]
        public void Validator_UnlockGenAlreadyOnBoard_Reported()
        {
            var villages = ReplaceOnLine(ReadTable("villages.csv"), 2, "V01,wheat_basket,", "V01,wheat_basket;tool_box,");
            var issues = DataValidator.Validate(Load(villages: villages));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.OrdersTable && i.Line == 4 && i.Column == "unlock_gen"),
                string.Join("\n", issues));
        }

        [Test]
        public void Validator_LastAugmentTooLate_Reported()
        {
            // (예전 복구율 규칙) 마을 1 두 번째 증강을 80% 로 두면 주문 6 완료와 동시에 넘어 남는 주문이 0개
            var villages = ReplaceOnLine(ReadTable("villages.csv"), 2, "after_order:1;special:1;special:2", "after_order:1;80");
            var issues = DataValidator.Validate(Load(villages: villages));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.VillagesTable && i.Line == 2 && i.Column == "augment_thresholds"),
                string.Join("\n", issues));
        }
    }
}
