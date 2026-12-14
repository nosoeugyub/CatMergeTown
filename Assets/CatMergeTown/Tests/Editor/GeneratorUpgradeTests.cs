using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>4차 생산기 머지 업그레이드: 조각 1/2/4/8, 레벨별 충전·쿨타임·확률 출력, 저장 유지.</summary>
    public class GeneratorUpgradeTests
    {
        private const string Village1 = "V01";
        private const string WheatBasket = "wheat_basket";
        private const string Piece = GeneratorLevels.PieceMaterialId;

        private GameConfig _config;
        private GameDatabase _db;
        private BoardModel _board;
        private EnergyService _energy;
        private MemoryGeneratorStateStore _store;
        private GeneratorService _gen;
        private double _now = 1_800_000_000d;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            Materials.ResetForTests();
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, ReadTable("homes.csv"));
            _board = BoardSetup.CreateStartBoard(_db);
            _energy = new EnergyService(_config, () => _now, new MemoryEnergyStateStore());
            _store = new MemoryGeneratorStateStore();
            _gen = NewService();
        }

        [TearDown]
        public void TearDown()
        {
            _gen?.Dispose();
            Materials.ResetForTests();
            Object.DestroyImmediate(_config);
        }

        private GeneratorService NewService() =>
            new GeneratorService(_db, _board, _energy, () => _now, Village1, _store);

        [Test]
        public void PiecesPerLevel_Are_1_2_4_8_AndMaxIsFive()
        {
            Assert.AreEqual(new[] { 1, 2, 4, 8, 0 },
                new[] { 1, 2, 3, 4, 5 }.Select(GeneratorLevels.PiecesToNext));
            Assert.AreEqual(15, GeneratorLevels.TotalPiecesTo(5));
            Assert.AreEqual(1, GeneratorLevels.Clamp(0), "옛 저장본(레벨 0)은 1");
        }

        [Test]
        public void Upgrade_SpendsPieces_RaisesCapacity_AndAddsToRemaining()
        {
            Assert.AreEqual(1, _gen.GetLevel(WheatBasket));
            Assert.AreEqual(10, _gen.GetCapacity(WheatBasket));
            Assert.IsFalse(_gen.TryUpgrade(WheatBasket), "조각 없음");

            Materials.Add(Piece, 3);
            int upgradedTo = 0;
            _gen.Upgraded += (_, l) => upgradedTo = l;
            Assert.IsTrue(_gen.TryUpgrade(WheatBasket));
            Assert.AreEqual(2, upgradedTo);
            Assert.AreEqual(2, Materials.Count(Piece));
            Assert.AreEqual(12, _gen.GetCapacity(WheatBasket));
            Assert.AreEqual(12, _gen.GetRemaining(WheatBasket), "늘어난 충전량을 바로 더한다");

            Assert.IsTrue(_gen.TryUpgrade(WheatBasket)); // 2개
            Assert.AreEqual(0, Materials.Count(Piece));
            Assert.AreEqual(3, _gen.GetLevel(WheatBasket));
            Assert.AreEqual(14, _gen.GetCapacity(WheatBasket));
            Assert.IsFalse(_gen.CanUpgrade(WheatBasket), "Lv3→4 는 4개");
        }

        [Test]
        public void MaxLevel_CannotUpgrade_AndEffectsMatchProposal()
        {
            Materials.Add(Piece, 100);
            for (int i = 0; i < 4; i++) Assert.IsTrue(_gen.TryUpgrade(WheatBasket), $"{i + 2}레벨");
            Assert.AreEqual(5, _gen.GetLevel(WheatBasket));
            Assert.AreEqual(100 - 15, Materials.Count(Piece));
            Assert.IsFalse(_gen.TryUpgrade(WheatBasket), "왕관");
            Assert.AreEqual(100 - 15, Materials.Count(Piece));

            Assert.AreEqual(18, _gen.GetCapacity(WheatBasket));
            Assert.AreEqual(135d, _gen.GetCooldownSec(WheatBasket), 1e-6); // 150 -10%
            Assert.AreEqual(20f, _gen.GetBonusOutputPct(WheatBasket), 1e-4);
        }

        [Test]
        public void Level3_SometimesProducesTier2()
        {
            Materials.Add(Piece, 3);
            _gen.TryUpgrade(WheatBasket);
            _gen.TryUpgrade(WheatBasket);
            _gen.Random = new SeededRandom(7);
            int tier2 = 0;
            for (int i = 0; i < 1000; i++)
                if (_gen.RollOutput(WheatBasket).Tier == 2) tier2++;
            Assert.That(tier2, Is.InRange(60, 140), "약 10%");
        }

        [Test]
        public void Level_IsSaved_AndSurvivesReload()
        {
            Materials.Add(Piece, 1);
            Assert.IsTrue(_gen.TryUpgrade(WheatBasket));
            _gen.Dispose();
            _gen = NewService();
            Assert.AreEqual(2, _gen.GetLevel(WheatBasket));
            Assert.AreEqual(12, _gen.GetCapacity(WheatBasket));
        }

        [Test]
        public void LockedGenerator_CannotUpgrade()
        {
            Materials.Add(Piece, 1);
            Assert.IsFalse(_gen.IsUnlocked("tool_box"));
            Assert.IsFalse(_gen.TryUpgrade("tool_box"));
            Assert.AreEqual(1, Materials.Count(Piece));
        }

        [Test]
        public void Materials_AddSpend_NeverNegative()
        {
            Assert.AreEqual(0, Materials.Count(Piece));
            Assert.IsFalse(Materials.TrySpend(Piece, 1));
            Materials.Add(Piece, 2);
            Assert.IsTrue(Materials.TrySpend(Piece, 2));
            Assert.AreEqual(0, Materials.Count(Piece));
            Assert.IsFalse(Materials.All().ContainsKey(Piece));
        }

        [Test]
        public void Popup_CompareActualSecondsAndMaxState()
        {
            var go = new GameObject("preview",typeof(RectTransform));
            try
            {
                var popup = go.AddComponent<CatMergeTown.Hud.GeneratorUpgradePopup>();
                Materials.Add(Piece,15);
                Assert.IsTrue(_gen.TryUpgrade(WheatBasket));
                Assert.IsTrue(_gen.TryUpgrade(WheatBasket));
                popup.Open(_gen,WheatBasket);
                var panel = go.transform.Find("GeneratorUpgradePopup/Panel");
                string Label(string key) => panel.Find(key).GetComponent<TMPro.TMP_Text>().text;
                Assert.AreEqual("14",Label("Before0"));
                Assert.AreEqual("16",Label("After0"));
                Assert.AreEqual("150초",Label("Before1"));
                Assert.AreEqual("135초",Label("After1"));
                Assert.AreEqual("10%",Label("After2"));
                Assert.AreEqual(12, Materials.Count(Piece));
                Assert.IsTrue(popup.Upgrade());
                Assert.AreEqual("20%",Label("After2"));
                Assert.AreEqual(8, Materials.Count(Piece));
                Assert.IsTrue(popup.Upgrade());
                Assert.IsFalse(panel.Find("Materials").gameObject.activeSelf);
                Assert.IsTrue(panel.Find("Confirm").gameObject.activeSelf);
                Assert.IsFalse(popup.UpgradeButton.interactable);
                Assert.AreEqual(0, Materials.Count(Piece));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Popup_ShowsPieces_AndUpgrades()
        {
            var go = new GameObject("popups", typeof(RectTransform));
            try
            {
                var popup = go.AddComponent<CatMergeTown.Hud.GeneratorUpgradePopup>();
                Materials.Add(Piece, 1);
                popup.Open(_gen, WheatBasket);
                Assert.IsTrue(popup.IsOpen);
                Assert.AreEqual("강화 조각 1 / 1", popup.PiecesText);
                Assert.IsTrue(popup.UpgradeButton.interactable);
                Assert.IsTrue(popup.Upgrade());
                Assert.AreEqual("강화 조각 0 / 2", popup.PiecesText);
                Assert.IsFalse(popup.UpgradeButton.interactable);
                Assert.IsFalse(popup.Upgrade());
                Assert.AreEqual("강화 조각이 모자라요", popup.Notice);
                popup.Close();
                Assert.IsFalse(popup.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
