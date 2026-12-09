using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-09 마을 10 기믹 "짙은 안개 칸": 옆 칸에서 머지하면 옅은 안개(보통 안개 칸)가 되고, 한 번 더 머지하면 열린다.
    /// 보드는 게임 전체 1개라 villages.csv thick_fog 칸을 그 마을에 처음 들어갈 때 한 번 깐다 (VillageFog).
    /// </summary>
    public class ThickFogTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        /// <summary>실제 V01·V02 + 시험용 V03 (짙은 안개 3칸, 그중 (3,3)은 생산기 자리와 겹치게).</summary>
        private static string TestVillages()
        {
            var lines = ReadTable("villages.csv").Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
            lines.Add("V03,special:1,시험 마을 3,50,10,,dust,2-4,,\"2,2;4,2;3,3\"");
            return string.Join("\n", lines) + "\n";
        }

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                TestVillages(), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        private BoardModel Empty() => new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };

        private static void MergeA1(BoardModel board, Vector2Int from, Vector2Int to)
        {
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), from);
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), to);
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(from, to));
            board.Remove(to);
        }

        [Test]
        public void ThickFog_OpensAfterTwoAdjacentMerges()
        {
            var board = Empty();
            Assert.IsTrue(board.LockThick(V(3, 0)));
            Assert.IsTrue(board.IsLocked(V(3, 0)) && board.IsThickFog(V(3, 0)));
            Assert.IsFalse(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 0)), "잠긴 칸에는 놓을 수 없다");

            int thinned = 0, opened = 0;
            board.FogThinned += _ => thinned++;
            board.CellUnlocked += _ => opened++;

            MergeA1(board, V(2, 1), V(3, 1));
            Assert.AreEqual(1, thinned, "첫 머지: 옅어진다");
            Assert.AreEqual(0, opened);
            Assert.IsTrue(board.IsLocked(V(3, 0)), "아직 잠김");
            Assert.IsFalse(board.IsThickFog(V(3, 0)), "옅은 안개 = 보통 안개 칸");

            MergeA1(board, V(2, 1), V(3, 1));
            Assert.AreEqual(1, opened, "두 번째 머지: 열린다");
            Assert.IsFalse(board.IsLocked(V(3, 0)));
        }

        [Test]
        public void ThickFog_PlainFogNextToItStillOpensInOne()
        {
            var board = Empty();
            board.Lock(V(2, 0));
            board.LockThick(V(4, 0));
            MergeA1(board, V(3, 2), V(3, 1)); // (3,1) 옆이 아님 — 아무 일 없다
            Assert.IsTrue(board.IsLocked(V(2, 0)) && board.IsThickFog(V(4, 0)));
            MergeA1(board, V(2, 2), V(2, 1));
            Assert.IsFalse(board.IsLocked(V(2, 0)), "보통 안개는 한 번에");
            MergeA1(board, V(4, 2), V(4, 1));
            Assert.IsTrue(board.IsLocked(V(4, 0)), "짙은 안개는 한 번으로는 안 열린다");
        }

        [Test]
        public void ThickFog_CannotCoverPieceOrSeal()
        {
            var board = Empty();
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 1));
            board.Seal(V(2, 2), new ItemRef("A", 1));
            Assert.IsFalse(board.LockThick(V(1, 1)));
            Assert.IsFalse(board.LockThick(V(2, 2)));
            Assert.IsFalse(board.LockThick(V(9, 9)));
        }

        [Test]
        public void ThickFog_SurvivesSaveRestore()
        {
            var board = Empty();
            board.LockThick(V(0, 0));
            board.Lock(V(6, 6));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V03", board);
            var restored = save.RestoreBoard(_db, "V03");
            Assert.IsTrue(restored.IsThickFog(V(0, 0)), "짙은 안개 그대로");
            Assert.IsTrue(restored.IsLocked(V(6, 6)) && !restored.IsThickFog(V(6, 6)), "보통 안개 그대로");
            Assert.AreEqual(2, restored.LockedCount);
        }

        [Test]
        public void VillageFog_AppliesOncePerVillage_MovesOffOccupiedCells()
        {
            Assert.AreEqual(3, _db.GetVillage("V03").ThickFog.Count);
            var board = Empty();
            board.TryPlace(BoardPiece.CreateGenerator("wheat_basket"), V(3, 3));
            var state = new GeneratorHousingState();

            Assert.AreEqual(0, VillageFog.Apply(board, _db, "V02", state), "thick_fog 없는 마을은 그대로");
            Assert.AreEqual(3, VillageFog.Apply(board, _db, "V03", state));
            Assert.IsTrue(board.IsThickFog(V(2, 2)) && board.IsThickFog(V(4, 2)));
            Assert.IsTrue(board.Get(V(3, 3)).IsGenerator, "생산기는 그대로");
            Assert.AreEqual(3, board.ThickFogCells().Count(), "차 있던 칸 대신 가까운 빈칸에");
            CollectionAssert.Contains(state.thickFogVillages, "V03");

            Assert.AreEqual(0, VillageFog.Apply(board, _db, "V03", state), "다시 들어와도 또 깔지 않는다");
            Assert.AreEqual(3, board.ThickFogCells().Count());
        }

        [Test]
        public void VillageFog_KeepsMinimumFreeCells()
        {
            var board = Empty();
            int fill = board.EmptyCount - VillageFog.MinFreeCells - 1; // 깔 수 있는 자리 1칸만 남긴다
            foreach (var c in board.AllCells().ToList())
            {
                if (fill <= 0) break;
                if (c == V(2, 2)) continue;
                board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), c);
                fill--;
            }
            Assert.AreEqual(1, VillageFog.Apply(board, _db, "V03", new GeneratorHousingState()), "빈칸 8개는 남긴다");
            Assert.AreEqual(VillageFog.MinFreeCells, board.EmptyCount);
        }
    }
}
