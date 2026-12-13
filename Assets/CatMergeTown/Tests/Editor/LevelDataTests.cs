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
                villages ?? ReadTable("villages.csv"), orders ?? ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));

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
            Assert.AreEqual(48, db.Items.Count, "items");
            Assert.AreEqual(6, db.Generators.Count, "generators");
            Assert.AreEqual(5, db.Villages.Count, "villages");
            Assert.AreEqual(20, db.Orders.Count, "orders");
            Assert.AreEqual(45, db.Augments.Count, "augments");
            foreach (var v in Villages) Assert.AreEqual(4, db.GetOrders(v).Count, $"{v} 이야기 주문 수 (12-06: 나머지는 랜덤 주문)");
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
                { "E", new[] { "씨앗", "새싹", "들꽃", "꽃다발", "꽃바구니", "화분 정원", "꽃 아치", "온실" } },
                { "G", new[] { "모래", "유리 구슬", "유리병", "등잔", "유리 등불", "샹들리에", "유리 온실", "등대 렌즈" } },
            };
            var gens = new Dictionary<string, (string id, string name)>
            {
                { "A", ("wheat_basket", "밀 바구니") },
                { "B", ("tool_box", "공구 상자") },
                { "C", ("fruit_basket", "과일 바구니") },
                { "D", ("yarn", "실타래") },
                { "E", ("seed_pouch", "씨앗 주머니") },
                { "G", ("sand_sieve", "모래 체") },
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
                // M3 / §3: 생산량 10, 쿨타임 150초 (12-06 5단계: 180 → 150)
                Assert.AreEqual(10, db.GetCapacity(gen));
                Assert.AreEqual(150, db.GetCooldownSec(gen));
            }
        }

        // ───────── 완료 기준 1: 생산 횟수 58, 복구 100% ─────────

        [Test]
        public void Orders_ProductionsSum50_NoRestorePct()
        {
            var db = Load();
            // 플레이테스트 2026-12-01: 마지막 주문 크림빵→식빵·이불→쿠션. 12-06: 마을 2 첫 주문 2개는 이어 온 보드의 밀·나무로.
            var expected = new Dictionary<string, int[]>
            {
                { "V01", new[] { 2, 4, 8, 8 } },
                { "V02", new[] { 4, 4, 8, 12 } }, // 12-06: 이야기 주문 4개 (마을 2 마지막 = 촌장 잔치). 12-09: 마지막 주문 천 4→3단계 (이야기 주문 가볍게)
            };
            foreach (var v in Villages)
            {
                var orders = db.GetOrders(v);
                CollectionAssert.AreEqual(expected[v], orders.Select(o => GameDatabase.RequiredProductions(o)).ToArray(), $"{v} 주문별 생산 횟수");
                Assert.AreEqual(expected[v].Sum(), db.GetVillageProductions(v), $"{v} 생산 횟수 합");
            }
            StringAssert.DoesNotContain("restore_pct", ReadTable("orders.csv"), "12-04: 복구율 없음");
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
                        ("N03", "B:2x2;A:3x1"),
                    }
                },
                // N05 과수원 할머니, N06 재봉사, N07 우체부, N08 언덕 촌장
                {
                    "V02", new[]
                    {
                        ("N05", "A:3x1"), ("N05", "B:2x2"), ("N06", "D:2x2;C:3x1"),
                        ("N08", "D:3x1;C:4x1"), // 12-09 이야기 주문 가볍게
                    }
                },
            };

            var db = Load();
            foreach (var kv in expected)
            {
                var orders = db.GetOrders(kv.Key);
                Assert.AreEqual(kv.Value.Length, orders.Count, kv.Key);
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
            // 12-06: 이야기 주문 4개. 그 뒤는 랜덤 주문 (골드·에너지는 GameConfig randomOrder* 공식)
            var expectedGold = new Dictionary<string, int[]> { { "V01", new[] { 10, 15, 15, 20 } }, { "V02", new[] { 10, 15, 15, 30 } } };
            var expectedEnergy = new Dictionary<string, int[]> { { "V01", new[] { 2, 2, 3, 3 } }, { "V02", new[] { 2, 2, 3, 5 } } };

            foreach (var v in Villages)
            {
                var orders = db.GetOrders(v);
                CollectionAssert.AreEqual(expectedGold[v], orders.Select(o => o.Gold).ToArray(), $"{v} 주문 골드");
                CollectionAssert.AreEqual(expectedEnergy[v], orders.Select(o => o.Energy).ToArray(), $"{v} 주문 에너지");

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

            // 12-04: 생산기는 주문이 아니라 섬 홈 집 건물을 고치면 생긴다 (homes.csv gen_id)
            var homes = HomeTable.FromCsv(db, ReadTable("homes.csv"));
            CollectionAssert.IsEmpty(homes.Issues, string.Join(";", homes.Issues));
            Assert.AreEqual("tool_box", homes.Get("V01", "carp").GenId, "공구 상자 = 마을 1 목공소");
            Assert.AreEqual("yarn", homes.Get("V02", "sew").GenId, "실타래 = 마을 2 재봉소");
            CollectionAssert.AreEqual(new[] { "tool_box" }, homes.AllHouseGenerators("V01"));
            CollectionAssert.AreEqual(new[] { "fruit_basket", "yarn" }, homes.AllHouseGenerators("V02"), "12-06: 과일 바구니 = 사과 할멈 집");
            Assert.IsNull(db.GetUnlockOrder("V01", "tool_box"), "주문으로 여는 생산기 없음");
            Assert.IsNull(db.GetUnlockOrder("V02", "yarn"));

            // 12-06: 처음 시작 보드 1개 = 밀 바구니 + 밀 2개 (+ 잠긴 공구 상자). 마을 2는 보드를 이어 쓴다.
            var start = db.StartBoard;
            CollectionAssert.AreEqual(new[] { "wheat_basket" }, start.BoardLayout.Select(p => p.GenId).ToArray());
            CollectionAssert.AreEqual(new[] { "tool_box" }, start.LockedGenLayout.Select(p => p.GenId).ToArray());
            Assert.AreEqual("A:1x2", string.Join(";", start.StartItems.Select(s => s.ToString())));
        }

        // ───────── 증강 등장 기준 ─────────

        [Test]
        public void AugmentThresholds_TutorialOrEntry_ThenSpecials()
        {
            var db = Load();

            // 12-06: 마을 1 = 튜토리얼(주문 1) + 증강 건물 1, 마을 2 = 증강 건물 2 (입장 증강 삭제)
            var v1 = db.GetVillage("V01").AugmentThresholds;
            Assert.AreEqual(2, v1.Count, "튜토리얼 1 + 증강 건물 1");
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, v1[0].Kind, "마을 1 = 튜토리얼(주문 1) 후");
            Assert.AreEqual(1, v1[0].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1[1].Kind);
            Assert.AreEqual(1, v1[1].Value);

            var v2 = db.GetVillage("V02").AugmentThresholds;
            Assert.AreEqual(2, v2.Count, "증강 건물 2");
            Assert.IsFalse(v2.Any(t => t.Kind == AugmentTriggerKind.Entry), "입장 증강 없음");
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[0].Kind);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v2[1].Kind);
        }

        // ───────── 완료 기준 4: 증강 21행 ─────────

        private static readonly (string id, string pool, string effect, string target, float value, string valid)[] ExpectedAugments =
        {
            ("A1", "V01", "bonus_output", "wheat_basket", 20, "*"), // 12-06 5단계: 증강이 마을 시간을 30% 넘게 줄이지 않게 낮춤
            ("A2", "V01", "extra_recipe", "tool_box>A", 1, "*"),
            ("A3", "V01", "order_discount", "B:2", 1, "*"),
            ("A4", "V01", "return_on_deliver", "B", 2, "*"),
            ("A5", "V01", "merge_luck", "A", 10, "*"),
            ("A6", "V01", "cooldown_down", "wheat_basket", 20, "*"),
            ("A7", "V01", "capacity_up", "tool_box", 2, "*"),
            ("A8", "V01", "gold_up", "*", 15, "*"),
            ("B1", "V02", "bonus_output", "fruit_basket", 20, "*"),
            ("B2", "V02", "extra_recipe", "yarn>C", 1, "*"),
            ("B3", "V02", "order_discount", "D:2", 1, "*"),
            ("B4", "V02", "return_on_deliver", "C", 2, "*"),
            ("B5", "V02", "merge_luck", "D", 10, "*"),
            ("B6", "V02", "cooldown_down", "yarn", 20, "*"),
            ("B7", "V02", "capacity_up", "fruit_basket", 2, "*"),
            ("B8", "V02", "stage_gold_up", "*", 50, "*"),
            ("F1", "fallback", "merge_luck", "*", 5, "*"),
            ("F2", "fallback", "bonus_output", "*", 10, "*"),
            ("F3", "fallback", "return_on_deliver", "most_used", 1, "*"),
            ("F4", "fallback", "cooldown_down", "*", 10, "*"),
            ("F5", "fallback", "gold_up", "*", 10, "*"),
            ("C1", "V03", "bonus_output", "seed_pouch", 20, "*"), // 12-13 마을 3
            ("C2", "V03", "extra_recipe", "yarn>E", 1, "*"),
            ("C3", "V03", "order_discount", "E:2", 1, "*"),
            ("C4", "V03", "return_on_deliver", "E", 2, "*"),
            ("C5", "V03", "merge_luck", "E", 10, "*"),
            ("C6", "V03", "cooldown_down", "seed_pouch", 20, "*"),
            ("C7", "V03", "capacity_up", "seed_pouch", 2, "*"),
            ("C8", "V03", "gold_up", "*", 20, "*"),
            ("D1", "V04", "bonus_output", "seed_pouch", 20, "*"), // 12-13 마을 4
            ("D2", "V04", "extra_recipe", "fruit_basket>E", 1, "*"),
            ("D3", "V04", "order_discount", "E:3", 1, "*"),
            ("D4", "V04", "return_on_deliver", "E", 2, "*"),
            ("D5", "V04", "merge_luck", "E", 10, "*"),
            ("D6", "V04", "cooldown_down", "seed_pouch", 20, "*"),
            ("D7", "V04", "capacity_up", "seed_pouch", 2, "*"),
            ("D8", "V04", "gold_up", "*", 20, "*"),
            ("E1", "V05", "bonus_output", "sand_sieve", 20, "*"), // 12-13 마을 5
            ("E2", "V05", "extra_recipe", "seed_pouch>G", 1, "*"),
            ("E3", "V05", "order_discount", "G:2", 1, "*"),
            ("E4", "V05", "return_on_deliver", "G", 2, "*"),
            ("E5", "V05", "merge_luck", "G", 10, "*"),
            ("E6", "V05", "cooldown_down", "sand_sieve", 20, "*"),
            ("E7", "V05", "capacity_up", "sand_sieve", 2, "*"),
            ("E8", "V05", "gold_up", "*", 20, "*"),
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
            Assert.AreEqual(35, c.energyMax, "플레이테스트 2026-12-01: 자연 회복 상한 5 → 30 → 12-11 D1 (10마을 6~7일) 35");
            Assert.AreEqual(180, c.energyRegenSec, "12-05 1분 30초 → 12-11 D1: 3분 (에너지가 접속을 끝낸다, 가십하버식)");
            Assert.AreEqual(35, c.energyStartFirst, "12-11: 첫 접속에 마을 1 을 끝낸다");
            Assert.AreEqual(10, c.genCapacity);
            Assert.AreEqual(150, c.genCooldownSec, "12-06 5단계 실력별 봇");
            Assert.AreEqual(4, c.villageInventoryBase);
            Assert.AreEqual(3, c.openOrdersMax); // 12-05: 손님 최대 3명
            Assert.AreEqual(1, c.rerollPerVillage);
            Assert.AreEqual(2, c.capExtraRecipe);
            Assert.AreEqual(50f, c.capBonusOutputPct);
            Assert.AreEqual(30f, c.capMergeLuckPct);
            Assert.AreEqual(40f, c.capCooldownDownPct, "12-06: 쿨타임 감소 상한 40%");
            Assert.AreEqual(3, c.augmentEquipSlots, "12-06: 증강 장착 칸 3");
            Assert.AreEqual(10, c.capCapacityUp);
            Assert.AreEqual(100f, c.capGoldUpPct);
            Assert.AreEqual(5, c.adDailyLimit);
            Assert.AreEqual(10f, c.devTimeScale);
            Assert.AreEqual(2, c.minOrdersAfterLastAugment, "레벨 §2 N=2");
        }

        // ───────── 레벨 규칙 검증 (잘못된 데이터를 잡는지) ─────────

        [Test]
        public void LobbyLayoutAsset_MatchesHomesCsv()
        {
            // 12-06: 섬 홈 레이아웃 에셋에 예전 비용·증강 건물이 남아 있던 일 — homes.csv 를 바꾸면
            // 메뉴 CatMergeTown/Data/Apply homes.csv to LobbyLayout 로 에셋에도 넣는다.
            var layout = AssetDatabase.LoadAssetAtPath<CatMergeTown.Lobby.LobbyLayout>(CatMergeTownLobbySceneSetup.LayoutPath);
            Assert.IsNotNull(layout);
            var table = HomeTable.FromCsv(null, ReadTable("homes.csv"));
            var problems = new List<string>();
            foreach (var home in layout.homes)
                foreach (var t in home.tasks)
                {
                    var row = table.Get(home.villageId, t.taskId);
                    if (row == null) continue;
                    if (t.cost != row.Cost) problems.Add($"{home.villageId}/{t.taskId} 비용 {t.cost} ≠ {row.Cost}");
                    if (t.special != (row.Role == HomeTaskRole.Augment)) problems.Add($"{home.villageId}/{t.taskId} 증강 건물 {t.special}");
                    if (t.unlockNext != (row.Role == HomeTaskRole.Unlock)) problems.Add($"{home.villageId}/{t.taskId} 해금 {t.unlockNext}");
                    if (!t.requires.SequenceEqual(row.Requires)) problems.Add($"{home.villageId}/{t.taskId} 선행 {string.Join(";", t.requires)} ≠ {string.Join(";", row.Requires)}");
                }
            CollectionAssert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void HomeTable_UnlockNotMostExpensive_Reported()
        {
            var csv = ReadTable("homes.csv").Replace("V01,capt,선장집,40,", "V01,capt,선장집,5,");
            var table = HomeTable.FromCsv(Load(), csv);
            Assert.IsTrue(table.Issues.Any(i => i.Message.Contains("V01")), "해금 건물은 가장 비싸야 한다");
        }

        [Test]
        public void Validator_GeneratorUnlockedTooLate_Reported()
        {
            // 12-04: 목공소(집)에서 공구 상자를 빼면 B(판자) 주문을 만들 수 없다.
            var db = Load();
            db.Homes = HomeTable.FromCsv(db, ReadTable("homes.csv").Replace("N03,tool_box,", "N03,,"));
            var issues = DataValidator.Validate(db);
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.OrdersTable && i.Line == 5 && i.Column == "req" && i.Message.Contains("B")),
                string.Join("\n", issues));
        }

        [Test]
        public void Validator_UnlockGenAlreadyOnBoard_Reported()
        {
            // 12-06: 시작 보드(start_board.csv)에 이미 있는 생산기를 주문이 또 해금하면 오류
            var orders = ReplaceOnLine(ReadTable("orders.csv"), 4, "A:4x1,15,3,", "A:4x1,15,3,wheat_basket"); // 옛 방식 unlock_gen
            var issues = DataValidator.Validate(Load(orders: orders));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.OrdersTable && i.Line == 4 && i.Column == "unlock_gen"),
                string.Join("\n", issues));
        }

        [Test]
        public void Validator_LastAugmentTooLate_Reported()
        {
            // (예전 복구율 규칙) 마을 1 두 번째 증강을 80% 로 두면 주문 6 완료와 동시에 넘어 남는 주문이 0개
            var villages = ReplaceOnLine(ReadTable("villages.csv"), 2, "after_order:1;special:1", "after_order:1;80");
            var issues = DataValidator.Validate(Load(villages: villages));
            Assert.IsTrue(issues.Any(i => i.Table == GameDatabase.VillagesTable && i.Line == 2 && i.Column == "augment_thresholds"),
                string.Join("\n", issues));
        }
    }
}
