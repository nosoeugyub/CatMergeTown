using CatMergeTown.Economy;
using CatMergeTown.Generators;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    /// <summary>4차 보물상자: 등급별 조각 수, 바로 열어 재료 보관함·다이아에 지급, 랜덤 주문 5번마다 나무 상자.</summary>
    public class TreasureChestTests
    {
        private const string Piece = GeneratorLevels.PieceMaterialId;

        [SetUp]
        public void SetUp()
        {
            Materials.ResetForTests();
            Diamonds.ResetForTests(0);
            TreasureChests.ResetForTests(3);
        }

        [TearDown]
        public void TearDown()
        {
            Materials.ResetForTests();
            Diamonds.ResetForTests(0);
            TreasureChests.ResetForTests();
        }

        [Test]
        public void Roll_PiecesPerGrade()
        {
            for (int i = 0; i < 200; i++)
            {
                Assert.AreEqual(1, TreasureChests.Roll(ChestGrade.Wood, "t").Pieces);
                Assert.That(TreasureChests.Roll(ChestGrade.Silver, "t").Pieces, Is.InRange(2, 3));
                Assert.That(TreasureChests.Roll(ChestGrade.Gold, "t").Pieces, Is.InRange(4, 6));
            }
        }

        [Test]
        public void Grant_OpensAtOnce_IntoStorageAndDiamonds()
        {
            ChestReward? opened = null;
            System.Action<ChestReward> h = r => opened = r;
            TreasureChests.Opened += h;
            try
            {
                var r = TreasureChests.Grant(ChestGrade.Gold, TreasureChests.SourceVillageComplete);
                Assert.AreEqual(r.Pieces, Materials.Count(Piece));
                Assert.AreEqual(2, Diamonds.Amount);
                Assert.IsTrue(opened.HasValue);
                StringAssert.StartsWith("금 상자: 생산기 조각 +", opened.Value.Message);
            }
            finally
            {
                TreasureChests.Opened -= h;
            }
        }

        [Test]
        public void RandomOrders_EveryFifthGivesWoodChest()
        {
            for (int i = 1; i <= 4; i++) Assert.IsFalse(TreasureChests.OnRandomOrderCompleted(), $"{i}번째");
            Assert.AreEqual(0, Materials.Count(Piece));
            Assert.IsTrue(TreasureChests.OnRandomOrderCompleted());
            Assert.AreEqual(1, Materials.Count(Piece));
            Assert.AreEqual(0, TreasureChests.RandomOrderCount);
        }

        [Test]
        public void SilverChest_IsEnoughForFirstTwoUpgrades()
        {
            // 은 상자(조각 2~3) 1개 = Lv1→2(1개) + 일부. 마을 1 끝(은+금)이면 Lv3 까지 오른다.
            TreasureChests.Grant(ChestGrade.Silver, TreasureChests.SourceStoryEnd);
            TreasureChests.Grant(ChestGrade.Gold, TreasureChests.SourceVillageComplete);
            Assert.GreaterOrEqual(Materials.Count(Piece), GeneratorLevels.TotalPiecesTo(3));
        }
    }
}
