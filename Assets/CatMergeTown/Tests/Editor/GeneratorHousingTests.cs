using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-08 A안: 마을에 들어갈 때 villages.csv board_gens 에 없는 생산기는 하우징으로 이사하고,
    /// 하우징에 있던 생산기가 board_gens 에 있으면 보드로 돌아온다. board_gens 가 비면 보드 그대로.
    /// </summary>
    public class GeneratorHousingTests
    {
        private GameConfig _config;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        /// <summary>실제 V01·V02 + 시험용 V03(공구 상자를 안 씀)·V04(공구 상자를 다시 씀)·V05(board_gens 비움).</summary>
        private static string TestVillages()
        {
            var lines = ReadTable("villages.csv").Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
            lines.Add("V03,special:1,시험 마을 3,50,10,,dust,2-4,wheat_basket;fruit_basket;yarn");
            lines.Add("V04,special:1,시험 마을 4,50,10,,dust,2-4,tool_box;fruit_basket");
            lines.Add("V05,special:1,시험 마을 5,50,10,,dust,2-4,");
            return string.Join("\n", lines) + "\n";
        }

        private GameDatabase Load(string villagesCsv)
        {
            return GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                villagesCsv, ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        private static List<string> GensOnBoard(BoardModel board) =>
            board.Pieces().Where(p => p.Value.IsGenerator && !p.Value.IsTempGenerator).Select(p => p.Value.GenId).OrderBy(s => s).ToList();

        private static void PlaceAtLayout(GameDatabase db, BoardModel board, string genId) =>
            Assert.IsTrue(BoardSetup.TryPlaceGenerator(board, genId, out _, BoardSetup.LayoutCell(db, genId)));

        [Test]
        public void 실제_데이터_마을1_2는_보드_생산기를_그대로_둔다()
        {
            var db = Load(ReadTable("villages.csv"));
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            CollectionAssert.AreEqual(new[] { "wheat_basket", "tool_box" }, db.GetVillage("V01").BoardGens);
            CollectionAssert.AreEqual(new[] { "wheat_basket", "tool_box", "fruit_basket", "yarn" }, db.GetVillage("V02").BoardGens);

            var board = BoardSetup.CreateStartBoard(db);
            var state = new GeneratorHousingState();
            Assert.IsFalse(GeneratorHousing.Apply(board, db, "V01", state).Changed);

            // 마을 2 건물을 고쳐 과일 바구니·실타래가 생긴 뒤에도 그대로
            PlaceAtLayout(db, board, "fruit_basket");
            PlaceAtLayout(db, board, "yarn");
            Assert.IsFalse(GeneratorHousing.Apply(board, db, "V02", state).Changed);
            CollectionAssert.AreEqual(new[] { "fruit_basket", "tool_box", "wheat_basket", "yarn" }, GensOnBoard(board));
            CollectionAssert.IsEmpty(state.genIds);
        }

        [Test]
        public void 다음_마을에서_안_쓰는_생산기는_하우징으로_이사하고_아이템은_남는다()
        {
            var db = Load(TestVillages());
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join("\n", db.LoadIssues));
            var board = BoardSetup.CreateStartBoard(db);
            PlaceAtLayout(db, board, "fruit_basket");
            PlaceAtLayout(db, board, "yarn");
            int itemsBefore = board.Pieces().Count(p => p.Value.IsItem);

            var state = new GeneratorHousingState();
            var result = GeneratorHousing.Apply(board, db, "V03", state);

            CollectionAssert.AreEqual(new[] { "tool_box" }, result.MovedToHousing);
            CollectionAssert.IsEmpty(result.ReturnedToBoard);
            CollectionAssert.AreEqual(new[] { "tool_box" }, state.genIds);
            CollectionAssert.AreEqual(new[] { "fruit_basket", "wheat_basket", "yarn" }, GensOnBoard(board));
            Assert.AreEqual(itemsBefore, board.Pieces().Count(p => p.Value.IsItem), "그 체인 아이템은 보드에 그대로");

            // 같은 마을에 다시 들어가도(앱 재시작) 바뀌는 것이 없다
            Assert.IsFalse(GeneratorHousing.Apply(board, db, "V03", state).Changed);
            CollectionAssert.AreEqual(new[] { "tool_box" }, state.genIds);
        }

        [Test]
        public void 앞_체인을_다시_쓰는_마을에서는_하우징의_생산기가_정한_자리로_돌아온다()
        {
            var db = Load(TestVillages());
            var board = BoardSetup.CreateStartBoard(db);
            PlaceAtLayout(db, board, "fruit_basket");
            PlaceAtLayout(db, board, "yarn");
            var state = new GeneratorHousingState();
            GeneratorHousing.Apply(board, db, "V03", state);

            var result = GeneratorHousing.Apply(board, db, "V04", state);

            CollectionAssert.AreEquivalent(new[] { "wheat_basket", "yarn" }, result.MovedToHousing);
            CollectionAssert.AreEqual(new[] { "tool_box" }, result.ReturnedToBoard);
            CollectionAssert.AreEqual(new[] { "fruit_basket", "tool_box" }, GensOnBoard(board));
            CollectionAssert.AreEquivalent(new[] { "wheat_basket", "yarn" }, state.genIds);
            var toolCell = board.Pieces().First(p => p.Value.IsGenerator && p.Value.GenId == "tool_box").Key;
            Assert.AreEqual(BoardSetup.LayoutCell(db, "tool_box"), toolCell, "start_board 에 정한 자리 (비어 있으면)");
        }

        [Test]
        public void 아직_얻지_못한_생산기는_새로_놓지_않는다()
        {
            var db = Load(TestVillages());
            var board = BoardSetup.CreateStartBoard(db); // 과일 바구니·실타래는 아직 없음
            var state = new GeneratorHousingState();

            var result = GeneratorHousing.Apply(board, db, "V03", state);

            CollectionAssert.AreEqual(new[] { "tool_box" }, result.MovedToHousing);
            CollectionAssert.AreEqual(new[] { "wheat_basket" }, GensOnBoard(board));
        }

        [Test]
        public void board_gens_가_빈_마을은_아무것도_하지_않는다()
        {
            var db = Load(TestVillages());
            var board = BoardSetup.CreateStartBoard(db);
            var before = GensOnBoard(board);
            var state = new GeneratorHousingState { genIds = new List<string> { "yarn" } };

            Assert.IsFalse(GeneratorHousing.Apply(board, db, "V05", state).Changed);
            CollectionAssert.AreEqual(before, GensOnBoard(board));
            CollectionAssert.AreEqual(new[] { "yarn" }, state.genIds);
        }

        [Test]
        public void 소멸형_생산기는_건드리지_않는다()
        {
            var db = Load(TestVillages());
            var board = BoardSetup.CreateStartBoard(db);
            Assert.IsTrue(board.TryFindNearestEmpty(BoardSetup.CenterCell(board), out var cell));
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateTempGenerator("temp_test", 3), cell));

            GeneratorHousing.Apply(board, db, "V03", new GeneratorHousingState());

            Assert.IsNotNull(board.Get(cell));
            Assert.IsTrue(board.Get(cell).IsTempGenerator);
        }

        [Test]
        public void 빈칸이_없으면_하우징에_남긴다()
        {
            var db = Load(TestVillages());
            var board = BoardSetup.CreateStartBoard(db);
            var state = new GeneratorHousingState { genIds = new List<string> { "tool_box" } };
            // 보드에서 빠질 생산기가 없게(빈칸이 생기지 않게) 공구 상자·밀 바구니를 미리 빼 둔다
            foreach (var pair in board.Pieces().Where(p => p.Value.IsGenerator).ToList()) board.Remove(pair.Key);
            for (int y = 0; y < board.Height; y++)
                for (int x = 0; x < board.Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (board.IsEmpty(c)) board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), c);
                }

            var result = GeneratorHousing.Apply(board, db, "V04", state);

            CollectionAssert.AreEqual(new[] { "tool_box" }, result.NoRoom);
            CollectionAssert.Contains(state.genIds, "tool_box");
        }

        [Test]
        public void 없는_생산기를_적으면_데이터_오류()
        {
            string csv = TestVillages().Replace("V05,special:1,시험 마을 5,50,10,,dust,2-4,", "V05,special:1,시험 마을 5,50,10,,dust,2-4,no_such_gen");
            var db = Load(csv);
            Assert.IsTrue(db.LoadIssues.Any(i => i.ToString().Contains("board_gens")), string.Join("\n", db.LoadIssues));
        }

        [Test]
        public void 안내_문구는_생산기_이름으로()
        {
            var db = Load(ReadTable("villages.csv"));
            Assert.AreEqual("하우징으로 이사했어요: 공구 상자", GeneratorHousing.MovedMessage(db, new[] { "tool_box" }));
            Assert.IsNull(GeneratorHousing.MovedMessage(db, new string[0]));
        }

        [Test]
        public void 메모리_저장소는_복사본을_돌려준다()
        {
            var store = new MemoryGeneratorHousingStore();
            Assert.IsFalse(store.TryLoad(out _));
            var s = new GeneratorHousingState { genIds = new List<string> { "tool_box" } };
            store.Save(s);
            s.genIds.Add("yarn");
            Assert.IsTrue(store.TryLoad(out var loaded));
            CollectionAssert.AreEqual(new[] { "tool_box" }, loaded.genIds);
        }
    }
}
