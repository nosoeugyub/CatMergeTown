using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CatMergeTown.Data;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-002 완료 기준:
    /// 1) 테스트 데이터 1세트 → 5종 테이블 모든 행 로드, 행 수 = 원본
    /// 2) orders.req·unlock_gen / augments.target·valid_orders 가 없는 ID 를 가리키면 행 번호와 함께 오류 출력
    /// 3) 설정 데이터 값을 바꾸면 코드 수정 없이 런타임 값이 바뀐다 (보드 크기)
    /// </summary>
    public class DataTableTests
    {
        private static string TablePath(string file) =>
            Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file);

        private static string ReadTable(string file) => File.ReadAllText(TablePath(file));

        /// <summary>원본 CSV 의 데이터 행 수 (비어 있지 않은 줄 − 머리글 1줄). 로더와 별도로 센다.</summary>
        private static int SourceRowCount(string text) =>
            text.Split('\n').Count(l => l.Trim().Trim(',').Length > 0) - 1;

        private GameConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        private GameDatabase LoadTestSet(string items = null, string generators = null, string villages = null,
            string orders = null, string augments = null)
        {
            return GameDatabase.FromCsv(_config,
                items ?? ReadTable("items.csv"),
                generators ?? ReadTable("generators.csv"),
                villages ?? ReadTable("villages.csv"),
                orders ?? ReadTable("orders.csv"),
                augments ?? ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        /// <summary>CSV 의 n번째 줄(1부터)에서 old 를 new 로 바꾼다.</summary>
        private static string ReplaceOnLine(string csv, int line, string oldText, string newText)
        {
            var lines = csv.Replace("\r\n", "\n").Split('\n');
            Assert.That(lines[line - 1], Does.Contain(oldText), $"{line}행에 '{oldText}' 가 없다");
            lines[line - 1] = lines[line - 1].Replace(oldText, newText);
            return string.Join("\n", lines);
        }

        // ───────── 완료 기준 1 ─────────

        [Test]
        public void TestDataSet_AllRowsLoaded_CountMatchesSource()
        {
            var db = LoadTestSet();

            Assert.AreEqual(SourceRowCount(ReadTable("items.csv")), db.Items.Count, "items");
            Assert.AreEqual(SourceRowCount(ReadTable("generators.csv")), db.Generators.Count, "generators");
            Assert.AreEqual(SourceRowCount(ReadTable("villages.csv")), db.Villages.Count, "villages");
            Assert.AreEqual(SourceRowCount(ReadTable("orders.csv")), db.Orders.Count, "orders");
            Assert.AreEqual(SourceRowCount(ReadTable("augments.csv")), db.Augments.Count, "augments");

            // 볼륨 기획서 §2 / 레벨 §2 수량: 아이템 5×8, 생산기 5, 마을 3 (12-13), 이야기 주문 12 (12-06: 마을당 4 + 랜덤 주문), 증강 29
            Assert.AreEqual(40, db.Items.Count);
            Assert.AreEqual(5, db.Generators.Count);
            Assert.AreEqual(3, db.Villages.Count);
            Assert.AreEqual(12, db.Orders.Count);
            Assert.AreEqual(29, db.Augments.Count);

            var issues = DataValidator.Validate(db);
            Assert.IsEmpty(issues, string.Join("\n", issues));
        }

        [Test]
        public void TestDataSet_ValuesParsedFromTables()
        {
            var db = LoadTestSet();

            var o4 = db.GetOrder("V01", 4);
            Assert.IsNotNull(o4);
            Assert.AreEqual("N03", o4.NpcId);
            Assert.AreEqual(2, o4.Req.Count);
            Assert.AreEqual(new ItemRef("B", 2), o4.Req[0].Item);
            Assert.AreEqual(2, o4.Req[0].Count);
            Assert.AreEqual(20, o4.Gold);
            Assert.AreEqual(3, o4.Energy);
            Assert.IsTrue(db.GetOrders("V01").All(o => string.IsNullOrEmpty(o.UnlockGen)), "12-04: 생산기는 섬 홈 집 건물이 준다 (homes.csv)");

            var v1 = db.GetVillage("V01");
            Assert.AreEqual("wheat_basket", db.StartBoard.BoardLayout.Single().GenId);
            Assert.AreEqual(new ItemRef("A", 1), db.StartBoard.StartItems.Single().Item);
            Assert.AreEqual(2, db.StartBoard.StartItems.Single().Count);
            Assert.AreEqual(AugmentTriggerKind.AfterOrder, v1.AugmentThresholds[0].Kind);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, v1.AugmentThresholds[1].Kind);
            Assert.AreEqual(1, v1.AugmentThresholds[1].Value);
            Assert.AreEqual(AugmentTriggerKind.SpecialRepair, db.GetVillage("V02").AugmentThresholds[0].Kind); // 12-06: 입장 증강 삭제

            var a1 = db.GetAugment("A1");
            Assert.AreEqual(20f, a1.Value, "12-06 5단계: 25 → 20");
            Assert.AreEqual(AugmentBranch.Efficiency, a1.Branch);
            Assert.IsTrue(a1.AllOrdersValid, "12-06: 증강은 주문 번호가 아니라 체인 기준");
            Assert.AreEqual(AugmentBranch.Speed, db.GetAugment("A6").Branch);
            Assert.AreEqual(AugmentBranch.Profit, db.GetAugment("A8").Branch);
            Assert.IsTrue(db.GetAugment("A8").AllOrdersValid);
            Assert.AreEqual(8, db.GetVillageAugments("V01").Count);
            Assert.AreEqual(8, db.GetVillageAugments("V02").Count);
            Assert.AreEqual(5, db.GetFallbackAugments().Count);

            Assert.AreEqual(8, db.GetMaxTier("A"));
            Assert.AreEqual("밀가루", db.Items.First(i => i.ChainId == "A" && i.Tier == 2).Name);
        }

        // ───────── 완료 기준 2 ─────────

        [Test]
        public void Validator_MissingIdReferences_ReportedWithLineNumbers()
        {
            string orders = ReadTable("orders.csv");
            orders = ReplaceOnLine(orders, 2, "A:2x1", "Z:9x1");         // V01-1 req → 없는 아이템
            orders = ReplaceOnLine(orders, 4, "A:4x1,15,3,", "A:4x1,15,3,ghost_gen");  // V01-3 unlock_gen → 없는 생산기

            string augments = ReadTable("augments.csv");
            augments = ReplaceOnLine(augments, 2, "wheat_basket", "no_such_gen"); // A1 target → 없는 생산기
            augments = ReplaceOnLine(augments, 4, ",*,", ",99,");                 // A3 valid_orders → 없는 주문

            var db = LoadTestSet(orders: orders, augments: augments);
            var issues = DataValidator.Validate(db);

            AssertIssue(issues, GameDatabase.OrdersTable, 2, "req", "Z:9");
            AssertIssue(issues, GameDatabase.OrdersTable, 4, "unlock_gen", "ghost_gen");
            AssertIssue(issues, GameDatabase.AugmentsTable, 2, "target", "no_such_gen");
            AssertIssue(issues, GameDatabase.AugmentsTable, 4, "valid_orders", "99");

            // 콘솔 출력에도 행 번호가 나온다.
            LogAssert.ignoreFailingMessages = true;
            LogAssert.Expect(LogType.Error, new Regex(@"orders\.csv 2행 \[req\].*Z:9"));
            LogAssert.Expect(LogType.Error, new Regex(@"orders\.csv 4행 \[unlock_gen\].*ghost_gen"));
            LogAssert.Expect(LogType.Error, new Regex(@"augments\.csv 2행 \[target\].*no_such_gen"));
            LogAssert.Expect(LogType.Error, new Regex(@"augments\.csv 4행 \[valid_orders\].*99"));
            int errors = DataValidator.ValidateAndLog(db);
            Assert.GreaterOrEqual(errors, 4);
        }

        [Test]
        public void Validator_ExtraRecipeTargetAndPool_Checked()
        {
            string augments = ReadTable("augments.csv");
            augments = ReplaceOnLine(augments, 3, "tool_box>A", "tool_box>Q"); // A2 → 없는 체인
            augments = ReplaceOnLine(augments, 10, "B1,V02", "B1,V99");        // B1 pool → 없는 마을

            var issues = DataValidator.Validate(LoadTestSet(augments: augments));
            AssertIssue(issues, GameDatabase.AugmentsTable, 3, "target", "Q");
            AssertIssue(issues, GameDatabase.AugmentsTable, 10, "pool", "V99");
        }

        [Test]
        public void Validator_DuplicateIds_Reported()
        {
            string generators = ReadTable("generators.csv").TrimEnd() + "\ntool_box,B,10,180,공구 상자 2\n";
            string augments = ReadTable("augments.csv").TrimEnd() + "\nA1,V01,gold_up,*,10,gold_up,*,복제,복제\n";
            string orders = ReadTable("orders.csv").TrimEnd() + "\nV02,4,N08,C:1x1,0,0,0,\n";

            var issues = DataValidator.Validate(LoadTestSet(generators: generators, orders: orders, augments: augments));
            AssertIssue(issues, GameDatabase.GeneratorsTable, 7, "gen_id", "tool_box");
            AssertIssue(issues, GameDatabase.AugmentsTable, 31, "aug_id", "A1");
            AssertIssue(issues, GameDatabase.OrdersTable, 14, "village_id,order_no", "V02-4");
        }

        [Test]
        public void Loader_FormatErrors_ReportedWithLineNumbers()
        {
            string orders = ReplaceOnLine(ReadTable("orders.csv"), 3, ",15,2,", ",many,2,");
            var db = LoadTestSet(orders: orders);
            Assert.AreEqual(12, db.Orders.Count, "형식 오류가 있어도 행은 모두 읽는다");
            AssertIssue(DataValidator.Validate(db), GameDatabase.OrdersTable, 3, "gold", "many");
        }

        [Test]
        public void Loader_MissingRequiredColumn_Reported()
        {
            var db = LoadTestSet(generators: "gen_id,chain_id,capacity\nwheat_basket,A,10\n");
            Assert.IsTrue(db.LoadIssues.Any(i => i.Table == GameDatabase.GeneratorsTable && i.Message.Contains("cooldown_sec")));
        }

        // ───────── 완료 기준 3 ─────────

        [Test]
        public void Config_BoardSizeChange_ReflectedAtRuntimeWithoutReload()
        {
            var db = LoadTestSet();
            Assert.AreEqual(new Vector2Int(7, 7), db.BoardSize, "기본값 7×7 (성엽님 결정 11-29)");
            Assert.AreEqual(49, db.Config.BoardCellCount);

            // 12-05 A안: 생산기가 양쪽 테두리(x=0, x=6)에 있으므로 폭은 7 그대로 두고 높이만 바꾼다
            _config.boardWidth = 7;
            _config.boardHeight = 8;

            Assert.AreEqual(new Vector2Int(7, 8), db.BoardSize);
            Assert.AreEqual(56, db.Config.BoardCellCount);
            Assert.IsEmpty(DataValidator.Validate(db));
        }

        [Test]
        public void Config_GeneratorDefaults_UsedWhenCsvCellEmpty()
        {
            var db = LoadTestSet(generators: "gen_id,chain_id,capacity,cooldown_sec\nwheat_basket,A,,\ntool_box,B,12,90\nfruit_basket,C,,\nyarn,D,,\n");
            var wheat = db.GetGenerator("wheat_basket");
            Assert.AreEqual(10, db.GetCapacity(wheat));
            Assert.AreEqual(180, db.GetCooldownSec(wheat));

            _config.genCapacity = 14;
            _config.genCooldownSec = 120;
            Assert.AreEqual(14, db.GetCapacity(wheat));
            Assert.AreEqual(120, db.GetCooldownSec(wheat));

            var tool = db.GetGenerator("tool_box");
            Assert.AreEqual(12, db.GetCapacity(tool), "CSV 값이 있으면 CSV 우선");
            Assert.AreEqual(90, db.GetCooldownSec(tool));
        }

        [Test]
        public void Config_OutOfRange_ReportedByValidator()
        {
            _config.boardWidth = 12; // §3 범위 6~7
            var issues = DataValidator.Validate(LoadTestSet());
            Assert.IsTrue(issues.Any(i => i.Table == "GameConfig" && i.Column == "boardWidth"), string.Join("\n", issues));
        }

        [Test]
        public void ProjectAssets_LoadAndFollowConfigAsset()
        {
            var source = CatMergeTownDataAssets.EnsureAssets();
            Assert.IsNotNull(source, "GameDataSource.asset");
            Assert.IsNotNull(source.config, "GameConfig 연결");
            Assert.IsNotNull(source.items, "items.csv 연결");
            Assert.IsNotNull(source.augments, "augments.csv 연결");

            var db = GameDatabase.Load(source);
            Assert.IsEmpty(DataValidator.Validate(db), "프로젝트 데이터에 오류가 없어야 한다");
            Assert.AreEqual(40, db.Items.Count);
            Assert.AreEqual(29, db.Augments.Count);

            // 에셋 값을 바꾸면 런타임 값이 바뀐다 (저장하지 않고 원래 값으로 되돌림).
            var config = source.config;
            int oldW = config.boardWidth, oldH = config.boardHeight;
            try
            {
                config.boardWidth = oldW == 7 ? 6 : 7;
                config.boardHeight = 8;
                Assert.AreEqual(new Vector2Int(config.boardWidth, 8), db.BoardSize);
            }
            finally
            {
                config.boardWidth = oldW;
                config.boardHeight = oldH;
            }
            Assert.AreEqual(AssetDatabase.GetAssetPath(config), CatMergeTownDataAssets.GameConfigPath);
        }

        // ───────── CSV 파서 ─────────

        [Test]
        public void Csv_QuotesBomCrlfBlankLines_Handled()
        {
            string text = "﻿a,b\r\n\r\n1,\"x, \"\"y\"\"\"\r\n2,\"멀티\n라인\"\r\n3,z\r\n";
            var t = CsvTable.Parse("t.csv", text);
            Assert.AreEqual(3, t.Rows.Count);
            Assert.AreEqual("x, \"y\"", t.Rows[0].Get("b"));
            Assert.AreEqual(3, t.Rows[0].Line);
            Assert.AreEqual("멀티\n라인", t.Rows[1].Get("b"));
            Assert.AreEqual(4, t.Rows[1].Line);
            Assert.AreEqual(6, t.Rows[2].Line);
        }

        private static void AssertIssue(System.Collections.Generic.List<DataIssue> issues, string table, int line,
            string column, string contains)
        {
            bool found = issues.Any(i => i.Severity == IssueSeverity.Error && i.Table == table && i.Line == line &&
                                         i.Column == column && i.Message.Contains(contains));
            Assert.IsTrue(found, $"{table} {line}행 [{column}] '{contains}' 오류가 없다. 실제:\n" + string.Join("\n", issues));
        }
    }
}
