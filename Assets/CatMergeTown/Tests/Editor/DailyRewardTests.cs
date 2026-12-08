using System;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Data;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>12-08 로드맵 3차: 7일 출석. 하루 한 번, 건너뛴 날이 있어도 다음 칸, 7일째 뒤엔 1일째로.</summary>
    public class DailyRewardTests
    {
        private DateTime _now;
        private MemoryDailyRewardStore _store;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 12, 8, 9, 0, 0);
            _store = new MemoryDailyRewardStore();
        }

        [TearDown]
        public void TearDown() => Diamonds.Store = null;

        private DailyRewardService NewService() => new DailyRewardService(() => _now, _store);

        [Test]
        public void 하루에_한_번만_받는다()
        {
            var s = NewService();
            Assert.IsTrue(s.CanClaimToday);
            DailyRewardDay got = default;
            Assert.IsTrue(s.TryClaim(d => got = d, out int day));
            Assert.AreEqual(0, day);
            Assert.AreEqual(DailyRewardService.DefaultDays[0].Gold, got.Gold);
            Assert.IsFalse(s.CanClaimToday);
            Assert.IsFalse(s.TryClaim(null, out _), "같은 날 두 번째");

            _now = _now.AddHours(14); // 같은 날 23시
            Assert.IsFalse(s.CanClaimToday);
            _now = _now.AddHours(2); // 다음 날 1시
            Assert.IsTrue(s.CanClaimToday);
            Assert.IsTrue(s.TryClaim(null, out day));
            Assert.AreEqual(1, day);
        }

        [Test]
        public void 날을_건너뛰어도_처음으로_돌아가지_않는다()
        {
            var s = NewService();
            s.TryClaim(null, out _);
            _now = _now.AddDays(5);
            Assert.IsTrue(s.TryClaim(null, out int day));
            Assert.AreEqual(1, day, "부담 없는 출석: 2일째 칸");
        }

        [Test]
        public void 일곱째_날_뒤에는_첫째_날로()
        {
            var s = NewService();
            for (int i = 0; i < 7; i++)
            {
                Assert.IsTrue(s.TryClaim(null, out int day));
                Assert.AreEqual(i, day);
                _now = _now.AddDays(1);
            }
            Assert.IsTrue(s.TryClaim(null, out int again));
            Assert.AreEqual(0, again);
            Assert.AreEqual(8, s.TotalClaims);
        }

        [Test]
        public void 저장했다가_다시_열어도_이어진다()
        {
            NewService().TryClaim(null, out _);
            var reopened = NewService();
            Assert.IsFalse(reopened.CanClaimToday, "오늘 받은 기록이 남는다");
            Assert.AreEqual(1, reopened.NextDayIndex);
        }

        [Test]
        public void 일곱째_날은_다이아와_에너지를_많이_준다()
        {
            var d7 = DailyRewardService.DefaultDays[6];
            Assert.Greater(d7.Diamonds, 0);
            Assert.Greater(d7.Energy, 0);
            Assert.AreEqual(7, DailyRewardService.DefaultDays.Length);
        }

        [Test]
        public void 팝업_받기를_누르면_지급하고_닫힌다()
        {
            var config = ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("DailyRewardTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var diamonds = new MemoryDiamondStore();
                diamonds.Save(0);
                Diamonds.Store = diamonds;
                var energy = new EnergyService(config, () => 0d, new MemoryEnergyStateStore());
                int energyBefore = energy.Current;
                var gold = new GoldWallet(0);
                var view = go.AddComponent<DailyRewardView>();
                view.Service = NewService();
                view.Gold = gold;
                view.Energy = energy;

                Assert.IsTrue(view.OpenIfClaimable());
                Assert.IsTrue(view.IsOpen);
                Assert.AreEqual(7, view.Slots.Count);
                Assert.IsTrue(view.ClaimButton.interactable);
                view.ClaimButton.onClick.Invoke();
                Assert.IsFalse(view.IsOpen);
                Assert.AreEqual(DailyRewardService.DefaultDays[0].Gold, gold.Amount);
                Assert.IsFalse(view.OpenIfClaimable(), "오늘 이미 받음");

                // 3일째 = 다이아, 2일째 = 에너지
                _now = _now.AddDays(1);
                view.Service = NewService();
                Assert.IsTrue(view.Claim());
                Assert.AreEqual(energyBefore + DailyRewardService.DefaultDays[1].Energy, energy.Current);
                _now = _now.AddDays(1);
                view.Service = NewService();
                Assert.IsTrue(view.Claim());
                Assert.AreEqual(DailyRewardService.DefaultDays[2].Diamonds, Diamonds.Amount);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }
    }
}
