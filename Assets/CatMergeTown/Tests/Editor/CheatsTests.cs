using System.Linq;
using CatMergeTown.Debugging;
using CatMergeTown.Timing;
using NUnit.Framework;

namespace CatMergeTown.Tests
{
    /// <summary>12-14 성엽님: 테스트용 치트 드롭다운 (골드·다이아·시간 건너뛰기 …), 빌드 때 켜고 끄기.</summary>
    public class CheatsTests
    {
        [Test]
        public void List_HasGoldDiamondTimeCheats()
        {
            var labels = Cheats.All.Select(c => c.Label).ToList();
            Assert.IsTrue(labels.Any(l => l.Contains("골드")));
            Assert.IsTrue(labels.Any(l => l.Contains("다이아")));
            Assert.IsTrue(labels.Any(l => l.Contains("시간")));
            Assert.IsTrue(labels.Any(l => l.Contains("주문")));
            Assert.IsTrue(Cheats.All.All(c => c.Run != null));
        }

        [Test]
        public void InEditor_CheatsAreAvailable_AndDefineNameIsStable()
        {
            Assert.IsTrue(Cheats.Available, "에디터(치트 심볼 없음)에서는 쓸 수 있다");
            Assert.AreEqual("CMT_NO_CHEATS", Cheats.NoCheatsDefine);
        }

        [Test]
        public void SkipAhead_MovesGameClock_OnlyInDevBuilds()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<TimeScaleConfig>();
            try
            {
                var clock = new FixedClock { Now = 1000d };
                var dev = new GameTimeService(cfg, true, clock, new MemoryStore());
                double before = dev.Now;
                Assert.IsTrue(dev.SkipAhead(3600));
                Assert.AreEqual(before + 3600, dev.Now, 0.001);

                var release = new GameTimeService(cfg, false, clock, new MemoryStore());
                Assert.IsFalse(release.SkipAhead(3600), "출시 빌드는 시간 건너뛰기 안 됨");
                Assert.AreEqual(1000d, release.Now, 0.001);
            }
            finally { UnityEngine.Object.DestroyImmediate(cfg); }
        }

        private sealed class FixedClock : IRealClock
        {
            public double Now;
            public double UtcNowSeconds => Now;
        }

        private sealed class MemoryStore : ITimeStateStore
        {
            private TimeState _s;
            private bool _has;
            public bool TryLoad(out TimeState state) { state = _s; return _has; }
            public void Save(TimeState state) { _s = state; _has = true; }
            public void Clear() { _has = false; }
        }
    }
}
