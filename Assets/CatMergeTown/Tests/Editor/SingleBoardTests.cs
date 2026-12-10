using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Inventory;
using CatMergeTown.Save;
using CatMergeTown.Villages;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-06 보드 하나로 통합: 보드는 게임 전체 1개. 마을이 바뀌어도 보드·잠긴 칸·생산기·인벤토리가 이어진다.
    /// 시작 생산기·시작 아이템·잠긴 칸은 맨 처음 한 번만, 마을 2 생산기는 마을 2 건물을 고쳐야 보드에 생긴다.
    /// </summary>
    public class SingleBoardTests
    {
        private GameConfig _config;
        private GameDatabase _db;
        private readonly Dictionary<string, HashSet<string>> _done = new Dictionary<string, HashSet<string>>();

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            CollectionAssert.IsEmpty(_db.LoadIssues, string.Join("\n", _db.LoadIssues));
            CollectionAssert.IsEmpty(_db.Homes.Issues, string.Join("\n", _db.Homes.Issues));
            _done.Clear();
            HomeProgress.BoardSource = v => _done.TryGetValue(v, out var s) ? s : new HashSet<string>();
        }

        [TearDown]
        public void TearDown()
        {
            HomeProgress.BoardSource = null;
            Object.DestroyImmediate(_config);
        }

        private EnergyService NewEnergy() => new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());

        [Test]
        public void VillagesTable_HasNoBoardColumns()
        {
            string header = ReadTable("villages.csv").Split('\n')[0];
            foreach (var col in new[] { "board_layout", "start_items", "locked_rows", "locked_cells", "lock_keys", "locked_gen_layout", "preview_orders" })
                StringAssert.DoesNotContain(col, header, "12-06: 마을별 보드 기획 삭제 → start_board.csv");
        }

        [Test]
        public void Save_SwitchingVillage_KeepsBoardGeneratorsInventory_ResetsOrders()
        {
            var save = new GameSaveService(new MemorySaveStorage());
            var board = TestBoards.Ready(_db);
            Assert.IsFalse(board.IsLocked(V(0, 6)), "테스트 보드는 안개를 열어 둔다");
            board.Remove(V(3, 3)); // 12-10: 시작 밀 자리
            Assert.IsTrue(board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 3)), V(3, 3)));
            save.SaveBoard("V01", board);
            save.GeneratorStore.Save("V01", new List<GeneratorState> { new GeneratorState { genId = "wheat_basket", remaining = 3, unlocked = true } });
            save.OrderStore.Save("V01", new List<int> { 1, 2, 3, 4, 5, 6 }, new List<int>());
            var inv = new VillageInventory(_config);
            save.BindInventory(inv, "V01", _db);
            inv.TryAdd(BoardPiece.CreateItem(new ItemRef("B", 2)));
            save.UnbindInventory();

            save.ClearVillage("V01"); // 마을 1 완료 → 로비
            save.EnsureVillage("V02");

            var restored = save.RestoreBoard(_db, "V02");
            Assert.IsNotNull(restored, "보드는 마을 2로 이어진다");
            Assert.AreEqual(new ItemRef("A", 3), restored.Get(V(3, 3))?.Item);
            Assert.IsFalse(restored.IsLocked(V(0, 6)), "연 칸은 열린 채");
            Assert.AreEqual(board.LockedCount, restored.LockedCount);
            Assert.IsTrue(save.GeneratorStore.TryLoad(GeneratorService.StoreKey, out var gens));
            Assert.AreEqual(3, gens.Single(g => g.genId == "wheat_basket").remaining, "생산기 상태도 이어진다");
            Assert.IsFalse(save.OrderStore.TryLoad("V02", out _, out _), "주문은 마을마다 새로");

            var inv2 = new VillageInventory(_config);
            save.BindInventory(inv2, "V02", _db);
            Assert.AreEqual(1, inv2.Count, "인벤토리 내용물도 이어진다");
        }

        [Test]
        public void Village2Generators_AppearOnlyAfterVillage2Building_AtTheirSpot()
        {
            var board = TestBoards.Ready(_db);
            var store = new MemoryGeneratorStateStore();
            var gs = new GeneratorService(_db, board, NewEnergy(), () => 0d, "V02", store);
            var gens = board.Pieces().Where(p => p.Value.IsGenerator).Select(p => p.Value.GenId).ToList();
            CollectionAssert.AreEquivalent(new[] { "wheat_basket", "tool_box" }, gens, "마을 2에 들어가도 마을 2 생산기는 아직 없다");
            Assert.IsTrue(gs.Has("fruit_basket"));
            Assert.IsFalse(gs.IsUnlocked("fruit_basket"));

            Assert.IsTrue(gs.Unlock("fruit_basket"), "사과 할멈 집을 고침");
            Assert.AreEqual("fruit_basket", board.Get(V(6, 2))?.GenId, "gen_spots 자리");
            gs.Dispose();

            // 다음 연결(앱 재시작·마을 이동)에도 풀린 상태가 이어진다
            var gs2 = new GeneratorService(_db, board, NewEnergy(), () => 0d, "V03", store);
            Assert.IsTrue(gs2.IsUnlocked("fruit_basket"));
            Assert.AreEqual(1, board.Pieces().Count(p => p.Value.IsGenerator && p.Value.GenId == "fruit_basket"));
            gs2.Dispose();
        }

        [Test]
        public void Village2Generator_UnlockedFromHomeRecord_OnNextConnect()
        {
            var board = TestBoards.Ready(_db);
            _done["V02"] = new HashSet<string> { "apple" };
            var gs = new GeneratorService(_db, board, NewEnergy(), () => 0d, "V02");
            Assert.IsTrue(gs.IsUnlocked("fruit_basket"));
            Assert.AreEqual("fruit_basket", board.Get(V(6, 2))?.GenId);
            gs.Dispose();
        }

        [Test]
        public void LeavingVillage_KeepsBoardAndInventory()
        {
            var board = TestBoards.Ready(_db);
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 2)), V(3, 3));
            int pieces = board.Pieces().Count();
            var inv = new VillageInventory(_config);
            inv.TryAdd(BoardPiece.CreateItem(new ItemRef("A", 1)));
            var gs = new GeneratorService(_db, board, NewEnergy(), () => 0d, "V01");

            VillageDataCleaner.Clear(new VillageDataRefs { VillageId = "V01", Board = board, Inventory = inv, Generators = gs });

            Assert.AreEqual(pieces, board.Pieces().Count(), "보드 내용물 유지");
            Assert.AreEqual(1, inv.Count, "인벤토리 유지");
        }

        [Test]
        public void V02Orders_FirstOrdersUseCarriedChains_ThenOrchard()
        {
            // 마을 2에 막 들어오면 과일 바구니가 없다 → 첫 주문은 이어 온 밀·나무로 골드를 번다.
            var o1 = _db.GetOrder("V02", 1);
            Assert.IsTrue(o1.Req.All(r => r.Item.ChainId == "A" || r.Item.ChainId == "B"));
            Assert.IsTrue(HomeProgress.IsOrderEligible(_db, "V02", o1, new HashSet<string>()));
            var o4 = _db.GetOrder("V02", 4); // 촌장 잔치 (실 + 사과)
            Assert.IsFalse(HomeProgress.IsOrderEligible(_db, "V02", o4, new HashSet<string> { "apple" }), "실 주문은 재봉소(실타래)를 고친 뒤");
            Assert.IsTrue(HomeProgress.IsOrderEligible(_db, "V02", o4, new HashSet<string> { "apple", "sew" }));
        }
    }
}
