using System.IO;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Orders;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 30명 테스트 피드백 "증강이 재미없다" → 행운 카드(증강)를 끈다 (GameConfig.augmentsEnabled = false).
    /// 코드·데이터는 지우지 않는다. 꺼져 있으면 3택1 화면이 열리지 않고, 옛 저장본의 장착 카드도 효과가 없다.
    /// </summary>
    public class AugmentOffTests
    {
        private GameConfig _config;
        private GameDatabase _db;

        private static string ReadTable(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _db = GameDatabase.FromCsv(_config, ReadTable("items.csv"), ReadTable("generators.csv"),
                ReadTable("villages.csv"), ReadTable("orders.csv"), ReadTable("augments.csv"), ReadTable("start_board.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            AugmentTriggerService.SpecialRepairCounter = null;
            if (_config != null) Object.DestroyImmediate(_config);
        }

        [Test]
        public void ShippedConfig_HasAugmentsOff()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped);
            Assert.IsFalse(shipped.augmentsEnabled, "12-10: 30명 테스트 빌드는 행운 카드를 끈다");
        }

        [Test]
        public void Off_NoSelectionRequests_EvenAfterOrderAndSpecialRepair()
        {
            _config.augmentsEnabled = false;
            AugmentTriggerService.SpecialRepairCounter = _ => 5;
            var board = new BoardModel(_config.BoardSize);
            var energy = new EnergyService(_config, () => 0d, new MemoryEnergyStateStore());
            var augments = new AugmentService(_db, "V01", new MemoryAugmentStateStore());
            var orders = new OrderService(_db, "V01", board, energy, new GoldWallet());
            var triggers = new AugmentTriggerService(_db, orders, augments);
            int opened = 0;
            triggers.RequestOpened += _ => opened++;
            triggers.EnterVillage();
            Assert.AreEqual(0, triggers.TotalRequests);
            Assert.IsFalse(triggers.HasPendingRequest);
            Assert.IsFalse(triggers.CatchUpSpecialRepairs());
            Assert.AreEqual(0, opened, "3택1 화면이 열리지 않는다");
            triggers.Dispose();
        }

        [Test]
        public void Off_SavedEquippedCards_GiveNoEffect()
        {
            var store = new MemoryAugmentStateStore();
            var on = new AugmentService(_db, "V01", store);
            var aug = _db.Augments.First(a => a.Pool == "V01");
            Assert.AreEqual(AugmentSelectResult.Selected, on.Select(aug.AugId));
            Assert.AreEqual(1, on.Equipped.Count, "켜져 있으면 장착 카드가 보인다");

            _config.augmentsEnabled = false;
            var off = new AugmentService(_db, "V01", store);
            Assert.AreEqual(0, off.Equipped.Count, "꺼져 있으면 장착 카드 효과가 없다");
            Assert.AreEqual(1, off.SelectedIds.Count, "보유 기록은 지우지 않는다 (다시 켜면 돌아온다)");
        }
    }
}
