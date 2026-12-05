using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-006 완료 기준: 머지 규칙(M2). 같은 체인·단계 2 → 다음 단계 1, 다르면 자리 바꾸기,
    /// 최고 단계(items.csv 기준 8) 머지 불가, 생산기끼리 머지 불가, 1단계 2^(N-1)개 → N단계 1개.
    /// </summary>
    public class MergeTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private BoardModel NewBoard() => new BoardModel(_db.BoardSize) { MergeRules = new MergeRules(_db) };

        private static BoardPiece Item(string chain, int tier) => BoardPiece.CreateItem(new ItemRef(chain, tier));

        // ───────── 완료 기준 1: 같은 체인·단계 2개 → 놓은 칸에 다음 단계 1개 ─────────

        [Test]
        public void SameChainSameTier_Merges_IntoDroppedCell()
        {
            var board = NewBoard();
            var a = Item("A", 1);
            var b = Item("A", 1);
            board.TryPlace(a, V(0, 0));
            board.TryPlace(b, V(4, 5));
            int before = board.EmptyCount;

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(0, 0), V(4, 5)));

            Assert.IsTrue(board.IsEmpty(V(0, 0)), "끌어 온 칸은 비어야 한다");
            var result = board.Get(V(4, 5));
            Assert.IsNotNull(result);
            Assert.AreEqual(new ItemRef("A", 2), result.Item);
            Assert.IsTrue(result.IsItem);
            Assert.IsFalse(board.TryFind(a, out _));
            Assert.IsFalse(board.TryFind(b, out _));
            Assert.AreEqual(before + 1, board.EmptyCount);
            Assert.AreEqual(1, board.Pieces().Count());
            Assert.AreNotEqual(0, result.Id);
            Assert.AreNotEqual(a.Id, result.Id);
            Assert.AreNotEqual(b.Id, result.Id);
        }

        [Test]
        public void Merge_RaisesMergedEvent_BeforeChanged()
        {
            var board = NewBoard();
            var a = Item("C", 3);
            var b = Item("C", 3);
            board.TryPlace(a, V(1, 1));
            board.TryPlace(b, V(2, 1));

            var log = new List<string>();
            MergeEvent got = default;
            board.Merged += e => { got = e; log.Add("merged"); };
            board.Changed += () => log.Add("changed");

            board.Drop(V(1, 1), V(2, 1));

            CollectionAssert.AreEqual(new[] { "merged", "changed" }, log);
            Assert.AreEqual(V(1, 1), got.FromCell);
            Assert.AreEqual(V(2, 1), got.Cell);
            Assert.AreSame(a, got.Dragged);
            Assert.AreSame(b, got.Target);
            Assert.AreSame(board.Get(V(2, 1)), got.Result);
            Assert.AreEqual(new ItemRef("C", 3), got.Source);
            Assert.AreEqual(new ItemRef("C", 4), got.Result.Item);
        }

        [Test]
        public void Village1_StartWheat_Merges()
        {
            // 마을 1 시작 배치(밀 바구니 + 밀 2)에 BoardSetup 이 머지 규칙을 붙인다.
            var board = BoardSetup.CreateStartBoard(_db);
            Assert.IsNotNull(board.MergeRules);
            var wheat = board.Pieces().Where(p => p.Value.IsItem && p.Value.Item.Equals(new ItemRef("A", 1)))
                .Select(p => p.Key).ToList();
            Assert.AreEqual(2, wheat.Count);
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(wheat[0], wheat[1]));
            Assert.AreEqual(new ItemRef("A", 2), board.Get(wheat[1]).Item);
        }

        // ───────── 완료 기준 2: 체인 또는 단계가 다르면 자리 바꾸기 ─────────

        [TestCase("A", 2, "B", 2)]
        [TestCase("A", 2, "A", 3)]
        [TestCase("D", 1, "C", 4)]
        public void DifferentChainOrTier_Swaps(string c1, int t1, string c2, int t2)
        {
            var board = NewBoard();
            var a = Item(c1, t1);
            var b = Item(c2, t2);
            board.TryPlace(a, V(0, 0));
            board.TryPlace(b, V(3, 3));
            int merged = 0;
            board.Merged += _ => merged++;

            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(0, 0), V(3, 3)));
            Assert.AreSame(b, board.Get(V(0, 0)));
            Assert.AreSame(a, board.Get(V(3, 3)));
            Assert.AreEqual(0, merged);
        }

        [Test]
        public void Check_ReportsReason()
        {
            var rules = new MergeRules(_db);
            Assert.AreEqual(MergeBlockReason.DifferentChain, rules.Check(Item("A", 1), Item("B", 1), out _));
            Assert.AreEqual(MergeBlockReason.DifferentTier, rules.Check(Item("A", 1), Item("A", 2), out _));
            Assert.AreEqual(MergeBlockReason.MaxTier, rules.Check(Item("A", 8), Item("A", 8), out _));
            Assert.AreEqual(MergeBlockReason.Generator,
                rules.Check(BoardPiece.CreateGenerator("wheat_basket"), BoardPiece.CreateGenerator("wheat_basket"), out _));
            Assert.AreEqual(MergeBlockReason.None, rules.Check(Item("B", 7), Item("B", 7), out var r));
            Assert.AreEqual(new ItemRef("B", 8), r);
        }

        // ───────── 완료 기준 3: 8단계(최고 단계) 2개는 머지되지 않는다 ─────────

        [TestCase("A")]
        [TestCase("B")]
        [TestCase("C")]
        [TestCase("D")]
        public void MaxTier_DoesNotMerge(string chain)
        {
            Assert.AreEqual(8, _db.GetMaxTier(chain), "items.csv 체인 최고 단계 = 8 (M2)");
            var board = NewBoard();
            var a = Item(chain, 8);
            var b = Item(chain, 8);
            board.TryPlace(a, V(0, 0));
            board.TryPlace(b, V(1, 0));

            Assert.AreNotEqual(BoardMoveResult.Merged, board.Drop(V(0, 0), V(1, 0)));
            Assert.AreEqual(2, board.Pieces().Count());
            Assert.IsTrue(board.Pieces().All(p => p.Value.Item.Tier == 8));
        }

        // ───────── 완료 기준 4: 생산기 2개는 머지되지 않는다 ─────────

        [Test]
        public void Generators_DoNotMerge()
        {
            var genId = _db.Generators[0].GenId;
            var board = NewBoard();
            var g1 = BoardPiece.CreateGenerator(genId);
            var g2 = BoardPiece.CreateGenerator(genId);
            board.TryPlace(g1, V(0, 0));
            board.TryPlace(g2, V(1, 0));

            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(0, 0), V(1, 0)));
            Assert.AreSame(g2, board.Get(V(0, 0)));
            Assert.AreSame(g1, board.Get(V(1, 0)));
        }

        [Test]
        public void ItemOnGenerator_DoesNotMerge()
        {
            var board = NewBoard();
            board.TryPlace(Item("A", 1), V(0, 0));
            board.TryPlace(BoardPiece.CreateGenerator(_db.Generators[0].GenId), V(1, 0));
            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(0, 0), V(1, 0)));
        }

        [Test]
        public void NoRules_OnlySwaps()
        {
            var board = new BoardModel(7, 9);
            board.TryPlace(Item("A", 1), V(0, 0));
            board.TryPlace(Item("A", 1), V(1, 0));
            Assert.AreEqual(BoardMoveResult.Swapped, board.Drop(V(0, 0), V(1, 0)));
        }

        // ───────── 완료 기준 5: 1단계 2^(N-1)개 → N단계 1개 (N = 1~5) ─────────

        [Test]
        public void PowerOfTwo_Tier1_Becomes_TierN([Values(1, 2, 3, 4, 5)] int n, [Values("A", "B", "C", "D")] string chain)
        {
            var board = NewBoard();
            int count = 1 << (n - 1);
            Assert.LessOrEqual(count, board.CellCount);

            var cells = board.AllCells().Take(count).ToList();
            foreach (var c in cells) Assert.IsTrue(board.TryPlace(Item(chain, 1), c));

            int merges = 0;
            board.Merged += _ => merges++;

            // 같은 단계끼리 짝지어 계속 머지 (보드 위 드래그만 사용)
            bool progressed = true;
            while (progressed)
            {
                progressed = false;
                var groups = board.Pieces().GroupBy(p => p.Value.Item.Tier);
                foreach (var g in groups)
                {
                    var list = g.ToList();
                    if (list.Count < 2) continue;
                    Assert.AreEqual(BoardMoveResult.Merged, board.Drop(list[0].Key, list[1].Key));
                    progressed = true;
                    break;
                }
            }

            var left = board.Pieces().ToList();
            Assert.AreEqual(1, left.Count, $"N={n}: 1개만 남아야 한다");
            Assert.AreEqual(new ItemRef(chain, n), left[0].Value.Item);
            Assert.AreEqual(count - 1, merges, "머지 횟수 = 2^(N-1) - 1");
            Assert.AreEqual(GameDatabase.RequiredProductions(new ItemCount(new ItemRef(chain, n), 1)), count,
                "M2 표: N단계 = 생산 2^(N-1)회");
        }
    }
}
