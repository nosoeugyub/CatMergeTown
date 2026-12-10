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
    /// 12-10 남은작업 4-8: 마을에 처음 들어갈 때 안개 칸 속에 다음 마을 체인 아이템을 숨겨 예고한다 (villages.csv preview_fog).
    /// 가십하버 시작 보드 끝 행 = 먼 체인 예고 구조를 참고. 다음 마을 표가 아직 없으면 건너뛴다.
    /// </summary>
    public class PreviewFogTests
    {
        private GameConfig _config;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        /// <summary>실제 V01·V02 + 시험용 V03 (예고 2칸: C 체인 1단계, 그중 (0,0)은 차 있게 둔다).</summary>
        private GameDatabase Load(string v03Preview, string v03Seals = "")
        {
            var lines = ReadTable("villages.csv").Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
            lines.Add($"V03,special:1,시험 마을 3,50,10,,dust,2-4,,,\"{v03Preview}\",\"{v03Seals}\"");
            return GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                string.Join("\n", lines) + "\n", ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<GameConfig>();

        [TearDown]
        public void TearDown()
        {
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void Preview_HidesNextChainItems_OnceAndOffOccupiedCells()
        {
            var db = Load("0,0=C:1;6,6=C:1");
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join(";", db.LoadIssues));
            Assert.AreEqual(2, db.GetVillage("V03").PreviewFog.Count);

            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(db) };
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(0, 0));
            var state = new GeneratorHousingState();

            Assert.AreEqual(0, VillageFog.Apply(board, db, "V03", state, out int placed), "짙은 안개는 없음");
            Assert.AreEqual(2, placed);
            Assert.AreEqual(2, board.HiddenCount);
            Assert.IsTrue(board.TryGetHidden(V(6, 6), out var item, out bool sealedOnReveal));
            Assert.AreEqual(new ItemRef("C", 1), item);
            Assert.IsFalse(sealedOnReveal, "열면 바로 나온다");
            Assert.IsTrue(board.Get(V(0, 0)).IsItem, "차 있던 칸은 그대로, 가까운 빈칸에 숨긴다");
            Assert.IsTrue(board.IsLocked(V(6, 6)));

            Assert.AreEqual(0, VillageFog.Apply(board, db, "V03", state, out placed));
            Assert.AreEqual(0, placed, "다시 들어와도 또 깔지 않는다");
            Assert.AreEqual(2, board.HiddenCount);
        }

        [Test]
        public void Preview_SkipsChainThatIsNotLoadedYet()
        {
            // 실제 V02 는 마을 3 체인(E)을 예고하지만 마을 3 표는 아직 Drafts 에 있다 → 건너뛴다
            var db = Load("");
            CollectionAssert.IsEmpty(DataValidator.Validate(db).Where(i => i.Column == "preview_fog"));
            Assert.IsTrue(db.GetVillage("V02").PreviewFog.All(p => p.Item.ChainId == "E"), "V02 는 다음 마을(E) 체인을 예고");
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(db) };
            VillageFog.Apply(board, db, "V02", new GeneratorHousingState(), out int placed);
            Assert.AreEqual(0, placed);
            Assert.AreEqual(0, board.HiddenCount);
        }

        [Test]
        public void VillageSeals_PlacedOnEntry_ReleasedInNextVillage()
        {
            // 12-11 5-6: 마을 회색 칸 (seal_keys). 차 있는 칸이면 가까운 빈칸, 다음 마을에 들어가면 그 아이템 그대로 풀린다
            var db = Load("", "3,3=A:4");
            CollectionAssert.IsEmpty(db.LoadIssues, string.Join(";", db.LoadIssues));
            CollectionAssert.IsEmpty(DataValidator.Validate(db).Where(i => i.Column == "seal_keys"));
            var board = new BoardModel(7, 7) { MergeRules = new MergeRules(db) };
            board.TryPlace(BoardPiece.CreateItem(new ItemRef("A", 1)), V(3, 3));
            var state = new GeneratorHousingState();

            VillageFog.Apply(board, db, "V03", state, out _);
            var seal = board.SealedCells().Single();
            Assert.AreEqual(new ItemRef("A", 4), seal.Value);
            Assert.AreNotEqual(V(3, 3), seal.Key, "차 있던 칸은 피한다");
            Assert.AreEqual(1, state.villageSeals.Count);

            Assert.AreEqual(0, VillageFog.ReleaseBound(board, db, "V03", state), "같은 마을에서는 그대로");
            Assert.AreEqual(1, VillageFog.ReleaseBound(board, db, "V04", state), "다음 마을에서 풀린다");
            Assert.AreEqual(new ItemRef("A", 4), board.Get(seal.Key)?.Item, "단계는 그대로");
            Assert.IsFalse(board.IsLocked(seal.Key));
            Assert.AreEqual(0, state.villageSeals.Count);
        }

        [Test]
        public void VillageSeals_Validator_RejectsTopTierAndMissingItem()
        {
            var db = Load("", "1,1=A:8;2,2=A:99");
            var issues = DataValidator.Validate(db).Where(i => i.Column == "seal_keys").ToList();
            Assert.AreEqual(2, issues.Count, string.Join(" / ", issues));
        }

        [Test]
        public void Validator_FlagsMissingTierOfLoadedChain()
        {
            var db = Load("0,0=C:99;6,6=C:1;6,6=C:1");
            var issues = DataValidator.Validate(db).Where(i => i.Column == "preview_fog").ToList();
            Assert.AreEqual(2, issues.Count, string.Join("\n", issues)); // 없는 단계 1 + 같은 칸 두 번 1
        }
    }
}
