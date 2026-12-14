using System.IO;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Save;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-04 T-112: 보드 7x7 은 그대로, 아래 줄(locked_rows)을 잠그고 시작한다.
    /// 잠긴 칸에는 놓거나 옮길 수 없고, 바로 옆(상하좌우) 칸에서 머지하면 열린다 (머지 맨션·가십하버 방식).
    /// </summary>
    public class BoardLockTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join(";", _db.LoadIssues));
        }

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void StartBoard_StartsWithCornerLocks_7x7()
        {
            // 12-05 A안 구석 상자형 (머지 맨션 이벤트 보드 참고): 네 구석에 안개 칸, 구석 안쪽에 회색 아이템 칸.
            // 12-06: 보드는 게임 전체 1개 — 잠긴 칸은 처음 시작 보드(start_board.csv)에만 있다.
            // 12-10: 위쪽 구석 6칸은 구역 잠금(Z1·Z2), 안개 칸은 아래 구석 4칸
            // 12-10 테두리 잔해 링 (가십하버 보드 참고): 위·아래 가운데 잔해 6 + 좌우 아래 2 + 회색 칸 2 추가 → 빈칸 31 → 21
            // 12-10 가십하버식 초반: 가운데 십자(x=3 또는 y=3) 밖 빈칸도 안개 칸으로 → 안개 28
            Assert.AreEqual(28, _db.StartBoard.LockedCells.Count);
            Assert.AreEqual(6, _db.StartBoard.Zones.Sum(z => z.Cells.Count));
            var board = BoardSetup.CreateStartBoard(_db);
            Assert.AreEqual(7, board.Width);
            Assert.AreEqual(7, board.Height);
            Assert.AreEqual(40, board.LockedCount, "구역 6 + 안개 28 + 회색 아이템 6");
            Assert.IsTrue(board.AllCells().Where(c => !board.IsLocked(c)).All(c => c.x == 3 || c.y == 3), "열린 칸은 가운데 십자에만");
            Assert.IsFalse(board.Pieces().Any(p => board.IsLocked(p.Key)), "생산기·시작 아이템은 열린 칸에");
            Assert.AreEqual(49 - 40 - board.Pieces().Count(), board.EmptyCount, "잠긴 칸은 빈칸으로 세지 않는다");
        }

        [Test]
        public void LockedCell_CannotPlaceOrMoveInto()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.Lock(V(0, 6)));
            Assert.IsFalse(board.IsEmpty(V(0, 6)));
            Assert.IsFalse(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 6)), "놓을 수 없다");
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 4));
            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(0, 4), V(0, 6)), "옮길 수 없다");
            Assert.IsNotNull(board.Get(V(0, 4)));
            Assert.IsTrue(board.TryFindNearestEmpty(V(0, 6), out var near));
            Assert.IsFalse(board.IsLocked(near), "가까운 빈칸 찾기는 잠긴 칸을 건너뛴다");
        }

        [Test]
        public void MergeNextToLockedCell_UnlocksOnlyNeighbors()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            for (int y = 5; y < 7; y++)
                for (int x = 0; x < 7; x++)
                    board.Lock(V(x, y));
            var opened = new System.Collections.Generic.List<Vector2Int>();
            board.CellUnlocked += opened.Add;
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(2, 4));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(2, 4), V(3, 4)));
            CollectionAssert.AreEqual(new[] { V(3, 5) }, opened, "머지한 칸 바로 아래 1칸만");
            Assert.IsFalse(board.IsLocked(V(3, 5)));
            Assert.IsTrue(board.IsLocked(V(3, 6)), "한 줄 더 아래는 그대로");
            Assert.AreEqual(13, board.LockedCount);

            // 열린 칸에서 다시 머지하면 그 아래도 열린다
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 5));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(4, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(4, 4), V(3, 5)));
            Assert.IsFalse(board.IsLocked(V(3, 6)));
            Assert.IsFalse(board.IsLocked(V(2, 5)));
            Assert.IsFalse(board.IsLocked(V(4, 5)));
        }

        [Test]
        public void UnlockedCells_SurviveSaveAndRestore()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            Assert.IsTrue(board.Unlock(V(0, 6)));
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            Assert.AreEqual(39, restored.LockedCount); // 40 - 연 칸 1 (12-10 가십하버식 초반)
            Assert.IsFalse(restored.IsLocked(V(0, 6)), "열린 칸 유지");
            Assert.IsTrue(restored.IsLocked(V(1, 6)));
        }

        [Test]
        public void OldSaveWithoutLocks_RestoresUnlocked()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            save.GetVillage("V01").hasLocks = false; // 12-04 이전 저장본
            Assert.AreEqual(0, save.RestoreBoard(_db, "V01").LockedCount, "옛 저장본은 막지 않는다");
        }

        // ───────── 12-05 잠긴 칸 레벨디자인: 봉인 아이템 칸 + 안개 칸 ─────────

        [Test]
        public void StartBoard_HasSealedItemCells_InsideEachCorner()
        {
            const string chain = "A";
            var board = BoardSetup.CreateStartBoard(_db);
            var sealedCells = board.SealedCells().ToList();
            Assert.AreEqual(6, sealedCells.Count, "봉인 아이템 칸 6개 (구석 4 + 위·아래 가운데 2)");
            CollectionAssert.AreEquivalent(new[] { V(1, 1), V(5, 1), V(1, 5), V(5, 5), V(3, 1), V(3, 5) }, sealedCells.Select(kv => kv.Key), "구석 안쪽 칸 + 가운데");
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            Assert.IsTrue(sealedCells.All(kv => dirs.Any(d => board.IsLocked(kv.Key + d) && !board.TryGetKey(kv.Key + d, out _))),
                "회색 아이템 칸을 열면 붙어 있는 구석 안개 칸도 열린다");
            Assert.IsTrue(sealedCells.All(kv => kv.Value.ChainId == chain && kv.Value.Tier <= 3), "처음 체인(밀) 1~3단계");
            Assert.AreEqual(40, board.LockedCount, "나머지 34칸은 안개 칸 28 + 구역 칸 6 (12-10)");
        }

        [Test]
        public void SealedCell_OpensOnlyByMergingSameItem_AndOpensFogAround()
        {
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(_db) };
            Assert.IsTrue(board.Seal(V(1, 5), new ItemRef("A", 1)));
            Assert.IsTrue(board.Lock(V(0, 5)));
            Assert.IsTrue(board.Lock(V(1, 6)));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), V(1, 3));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(2, 3));

            Assert.AreEqual(BoardMoveResult.Returned, board.Drop(V(1, 3), V(1, 5)), "다른 아이템은 못 연다");
            Assert.IsTrue(board.IsLocked(V(1, 5)));

            // 옆 칸 머지로는 봉인 칸이 열리지 않는다
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(1, 4));
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 4));
            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(0, 4), V(1, 4)));
            Assert.IsTrue(board.IsLocked(V(1, 5)), "봉인 칸은 옆 머지로 안 열림");

            Assert.AreEqual(BoardMoveResult.Merged, board.Drop(V(2, 3), V(1, 5)), "같은 아이템 → 머지");
            Assert.IsFalse(board.IsLocked(V(1, 5)));
            Assert.AreEqual(new ItemRef("A", 2), board.Get(V(1, 5)).Item, "한 단계 위 아이템이 그 칸에");
            Assert.IsNull(board.Get(V(2, 3)), "끌어온 아이템은 없어진다");
            Assert.IsFalse(board.IsLocked(V(0, 5)), "옆 안개 칸도 열림");
            Assert.IsFalse(board.IsLocked(V(1, 6)), "아래 안개 칸도 열림");
            Assert.IsFalse(board.TryGetKey(V(1, 5), out _));
        }

        [Test]
        public void StartBoard_OpeningAllFourSealedCells_UnlocksEveryCornerCell()
        {
            // 12-06: 맨 모서리 칸(0,0 등)은 봉인 칸의 대각선 → 봉인 칸을 열 때 대각선까지 열어야 모서리 묶음이 다 풀린다
            var board = BoardSetup.CreateStartBoard(_db);
            board.MergeRules = new MergeRules(_db);
            foreach (var kv in board.SealedCells().ToList())
            {
                var empty = Enumerable.Range(0, 49).Select(i => V(i % 7, i / 7)).First(c => board.IsEmpty(c));
                Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(kv.Value), empty));
                Assert.AreEqual(BoardMoveResult.Merged, board.Drop(empty, kv.Key), $"{kv.Key} 봉인 칸 열기");
            }
            // 12-10: 위쪽 구석은 구역 잠금이라 봉인 칸을 열어도 남는다 (섬 홈 건물을 고쳐야 열림).
            // 12-10 가십하버식 초반: 봉인 칸에서 먼 안개 칸(가운데 줄)은 옆 머지로 따로 연다.
            var seals = new[] { V(1, 1), V(5, 1), V(1, 5), V(5, 5), V(3, 1), V(3, 5) };
            // 12-10 가십하버식: 안개가 열려도 묶인 재료는 회색 칸(봉인)으로 남는다 — 안개만 센다.
            var sealedNow = new HashSet<Vector2Int>(board.SealedCells().Select(k => k.Key));
            Assert.IsTrue(board.LockedCells().Where(c => !sealedNow.Contains(c)).All(c => board.ZoneOf(c) != null || !seals.Any(s => Mathf.Abs(s.x - c.x) <= 1 && Mathf.Abs(s.y - c.y) <= 1)),
                "봉인 칸 둘레 안개 칸은 다 열린다");
            Assert.AreEqual(6, board.LockedCells().Count(c => board.ZoneOf(c) != null), "구역 칸 6개는 남는다");
            board.UnlockZone("Z1");
            board.UnlockZone("Z2");
            Assert.IsTrue(board.LockedCells().All(c => board.ZoneOf(c) == null));
        }

        [Test]
        public void SealedCells_SavedAndRestored()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            var save = new GameSaveService(new MemorySaveStorage());
            save.SaveBoard("V01", board);
            var restored = save.RestoreBoard(_db, "V01");
            CollectionAssert.AreEquivalent(board.SealedCells().ToList(), restored.SealedCells().ToList());
            Assert.AreEqual(board.LockedCount, restored.LockedCount);
        }

        [Test]
        public void LockedGeneratorMessage_NamesBuilding()
        {
            var homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            Assert.AreEqual("목공소를 복구하세요", homes.LockedGeneratorMessage("V01", "tool_box"));
            Assert.AreEqual("재봉소를 복구하세요", homes.LockedGeneratorMessage("V02", "yarn"));
            Assert.AreEqual("섬 홈에서 건물을 복구하세요", homes.LockedGeneratorMessage("V01", "nope"));
            Assert.AreEqual("을", KoreanJosa.EulReul("선장집"));
            Assert.AreEqual("을", KoreanJosa.EulReul("광장 우물"), "받침 ㄹ → 을");
            Assert.AreEqual("를", KoreanJosa.EulReul("빵집 모카네"), "받침 없음 → 를");
        }

        // ───────── 12-12: 보드는 마을이 바뀌어도 똑같다 ─────────

        [Test]
        public void Board_LooksSame_InEveryVillage()
        {
            foreach (bool sealedCell in new[] { true, false })
            {
                string key = BoardView.CoverKey(sealedCell);
                Assert.IsTrue(File.Exists(Path.Combine(Application.dataPath, "CatMergeTown", "Art", "Backgrounds", key + ".png")), key + " 그림");
            }
            foreach (var dir in new[] { "Tables" }) // 12-14 Drafts 폴더 삭제 (마을 8~10 이 실제 표로 옮겨감)
                foreach (var file in Directory.GetFiles(Path.Combine(Application.dataPath, "CatMergeTown", "Data", dir), "villages.csv", SearchOption.AllDirectories))
                {
                    string header = File.ReadLines(file).First();
                    foreach (var column in new[] { "cell_colors", "unlock_fx", "thick_fog", "preview_fog", "seal_keys", "board_gens" })
                        StringAssert.DoesNotContain(column, header, file + ": 마을별 보드 모양·배치 열은 없다");
                }
        }

        // ───────── 12-05 생산기 배치 레벨디자인 ─────────

        [Test]
        public void Generators_OnSideEdges_MainSideSealsAreTier1()
        {
            const string main = "wheat_basket", locked = "tool_box";
            const int mainX = 0, lockedX = 6;
            // 12-05 A안: 생산기는 테두리 가운데 줄 (Gossip Harbor 참고), 잠긴 생산기는 맞은편. 마을마다 좌우를 바꾼다.
            var board = BoardSetup.CreateStartBoard(_db);
            Assert.AreEqual(main, board.Get(V(mainX, 3))?.GenId, "주 생산기는 한쪽 테두리 가운데");
            Assert.AreEqual(locked, board.Get(V(lockedX, 3))?.GenId, "잠긴 생산기는 맞은편 테두리 가운데");
            int sealX = mainX == 0 ? 1 : 5;
            foreach (int y in new[] { 1, 5 })
            {
                Assert.IsTrue(board.TryGetKey(V(sealX, y), out var key), $"주 생산기 쪽 회색 아이템 칸 ({sealX},{y})");
                Assert.AreEqual(1, key.Tier, "주 생산기 쪽은 1단계 → 처음 만든 아이템으로 바로 열 수 있다");
            }
        }

        [Test]
        public void LockedGenerator_RePlacedAtItsDesignedCell()
        {
            var board = BoardSetup.CreateStartBoard(_db);
            Assert.IsTrue(board.Remove(V(6, 3)) != null);
            Assert.IsTrue(BoardSetup.TryPlaceGenerator(board, "tool_box", out var cell, BoardSetup.LayoutCell(_db, "tool_box")));
            Assert.AreEqual(V(6, 3), cell);
        }
    }
}
