using CatMergeTown.Data;
using CatMergeTown.Editor;
using CatMergeTown.Energy;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-007 완료 기준: 에너지 시스템(M4).
    /// 게임 시계는 GameTimeService(배율 1 = 출시 빌드 흐름)에 가짜 기기 시계를 끼워 쓴다.
    /// </summary>
    public class EnergyServiceTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
            public void Advance(double seconds) => UtcNowSeconds += seconds;
        }

        private GameConfig _config;
        private TimeScaleConfig _timeConfig;
        private FakeClock _clock;
        private GameTimeService _time;
        private MemoryEnergyStateStore _store;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>(); // §3 기본값: max 5, 120초, 시작 20
            _timeConfig = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _clock = new FakeClock();
            _time = new GameTimeService(_timeConfig, false, _clock, new MemoryTimeStateStore()); // 배율 1
            _store = new MemoryEnergyStateStore();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_timeConfig);
        }

        private EnergyService NewService() => new EnergyService(_config, () => _time.Now, _store);

        /// <summary>시작 상태를 지정 에너지로 만든다 (첫 마을 20 에서 소비).</summary>
        private EnergyService ServiceAt(int energy)
        {
            var s = NewService();
            Assert.IsTrue(s.TrySpend(s.Current - energy));
            Assert.AreEqual(energy, s.Current);
            return s;
        }

        [Test]
        public void FirstVillageRescue_IsOnlyAtZeroAndPersistsAcrossReload()
        {
            _config.firstVillageRescueEnergy = 25;
            var s = NewService();
            Assert.IsFalse(s.TryGrantFirstVillageRescue("V01"));
            Assert.IsTrue(s.TrySpend(s.Current));
            Assert.IsFalse(s.TryGrantFirstVillageRescue("V02"));
            Assert.IsTrue(s.TryGrantFirstVillageRescue("V01"));
            Assert.AreEqual(s.FirstVillageRescueEnergy, s.Current);
            var reloaded = NewService();
            Assert.IsTrue(reloaded.TrySpend(reloaded.Current));
            Assert.IsFalse(reloaded.TryGrantFirstVillageRescue("V01"));
            Assert.AreEqual(0, reloaded.Current);
        }

        // ---------- 1: 첫 마을 시작 시 20 ----------

        [Test]
        public void ConfigAsset_EnergyValues_MatchSpec()
        {
            CatMergeTownDataAssets.EnsureAssets();
            var asset = AssetDatabase.LoadAssetAtPath<GameConfig>(CatMergeTownDataAssets.GameConfigPath);
            Assert.IsNotNull(asset);
            Assert.AreEqual(35, asset.energyMax, "플레이테스트 2026-12-01: 자연 회복 상한 5 → 30 → 12-11 D1 (10마을 6~7일) 35");
            Assert.AreEqual(180, asset.energyRegenSec, "12-05 1분 30초 → 12-11 D1: 3분 (에너지가 접속을 끝낸다, 가십하버식)");
            Assert.AreEqual(100, asset.energyStartFirst, "V01 first-session gift permits initial progression without ads.");
        }

        [Test]
        public void FirstVillageStart_EnergyIs20()
        {
            var s = NewService();
            Assert.AreEqual(20, s.Current);

            s.TrySpend(7);
            s.ResetForFirstVillage();
            Assert.AreEqual(20, s.Current);
        }

        [Test]
        public void StartEnergy_ReadsFromConfig()
        {
            _config.energyStartFirst = 33;
            Assert.AreEqual(33, NewService().Current);
        }

        // ---------- 2: 4 → 120초 → 5, 이후 증가 없음 ----------

        [Test]
        public void From4_After120s_Becomes5_ThenStops()
        {
            var s = ServiceAt(4);
            _clock.Advance(119d);
            Assert.AreEqual(4, s.Current);
            Assert.AreEqual(1d, s.SecondsUntilNextRegen, 1e-6);

            _clock.Advance(1d);
            Assert.AreEqual(5, s.Current);

            _clock.Advance(120d * 10);
            Assert.AreEqual(5, s.Current);
            Assert.IsTrue(s.IsRegenPaused);
        }

        // ---------- 3: 상한 이상이면 멈추고, 미만이 되면 남은 시간부터 ----------

        [Test]
        public void AtOrAboveMax_TimerPauses_AndResumesFromRemaining()
        {
            var s = ServiceAt(4);
            _clock.Advance(50d); // 진행 50초, 남은 70초
            Assert.AreEqual(70d, s.SecondsUntilNextRegen, 1e-6);

            s.Grant(1); // 5 → 멈춤
            Assert.IsTrue(s.IsRegenPaused);
            _clock.Advance(1000d);
            Assert.AreEqual(5, s.Current);
            Assert.AreEqual(70d, s.SecondsUntilNextRegen, 1e-6, "멈춘 동안 남은 시간 보존");

            Assert.IsTrue(s.TrySpend()); // 4 → 재개
            Assert.IsFalse(s.IsRegenPaused);
            _clock.Advance(69d);
            Assert.AreEqual(4, s.Current);
            _clock.Advance(1d);
            Assert.AreEqual(5, s.Current, "멈출 때 남은 70초 뒤 회복");
        }

        [Test]
        public void PausedTimer_PreservedAcrossRelaunch()
        {
            var s = ServiceAt(3);
            _clock.Advance(30d); // 남은 90초
            s.Grant(10); // 13 → 멈춤
            _clock.Advance(3600d);

            var relaunched = NewService();
            Assert.AreEqual(13, relaunched.Current);
            Assert.IsTrue(relaunched.TrySpend(10)); // 3
            Assert.AreEqual(90d, relaunched.SecondsUntilNextRegen, 1e-6);
        }

        // ---------- 4: 보상으로 5 초과 보유, 깎이지 않음 ----------

        [Test]
        public void Grant_AboveMax_IsKept()
        {
            var s = ServiceAt(4);
            s.Grant(10);
            Assert.AreEqual(14, s.Current);
            _clock.Advance(3600d);
            Assert.AreEqual(14, s.Current);

            Assert.AreEqual(14, NewService().Current, "재실행 후에도 유지");
        }

        [Test]
        public void StartEnergy20_AboveMax_IsNotCapped()
        {
            var s = NewService();
            _clock.Advance(3600d);
            Assert.AreEqual(20, s.Current);
            Assert.IsTrue(s.IsRegenPaused);
        }

        // ---------- 5: 앱 30분 종료 → 회복 반영 (상한 5) ----------

        [Test]
        public void AppClosed30Min_RegenApplied_CappedAt5()
        {
            ServiceAt(0);
            _clock.Advance(30 * 60d); // 15회분이지만 상한 5
            var relaunched = NewService();
            Assert.AreEqual(5, relaunched.Current);
            Assert.IsTrue(relaunched.IsRegenPaused);
        }

        [Test]
        public void AppClosed_PartialRegen_KeepsProgress()
        {
            var s = ServiceAt(1);
            _clock.Advance(100d);
            Assert.AreEqual(1, s.Current); // 진행 100초 (저장 안 해도 재계산 결과 같아야 함)

            _clock.Advance(170d); // 앱 종료 중 포함 총 270초 = 2회 + 30초
            var relaunched = NewService();
            Assert.AreEqual(3, relaunched.Current);
            Assert.AreEqual(90d, relaunched.SecondsUntilNextRegen, 1e-6);
        }

        [Test]
        public void TimeScale_AppliesToRegen()
        {
            var dev = new GameTimeService(_timeConfig, true, _clock, new MemoryTimeStateStore());
            Assert.IsTrue(dev.TrySetScale(10f));
            var s = new EnergyService(_config, () => dev.Now, _store);
            s.TrySpend(s.Current - 2);
            _clock.Advance(12d); // 실제 12초 × 10 = 120초
            Assert.AreEqual(3, s.Current);
        }

        [Test]
        public void RegenInterval_ReadsFromConfig()
        {
            var s = ServiceAt(2);
            _config.energyRegenSec = 60;
            _clock.Advance(60d);
            Assert.AreEqual(3, s.Current);
        }

        // ---------- 6: 0 에서 소비 실패, 음수 없음 ----------

        [Test]
        public void SpendAtZero_Fails_AndNeverNegative()
        {
            var s = ServiceAt(0);
            Assert.IsFalse(s.TrySpend());
            Assert.AreEqual(0, s.Current);
            Assert.IsFalse(s.TrySpend(3));
            Assert.AreEqual(0, s.Current);
        }

        [Test]
        public void SpendMoreThanHeld_Fails_ValueUnchanged()
        {
            var s = ServiceAt(2);
            Assert.IsFalse(s.TrySpend(3));
            Assert.AreEqual(2, s.Current);
        }

        [Test]
        public void InvalidAmounts_AreIgnored()
        {
            var s = ServiceAt(2);
            Assert.IsFalse(s.TrySpend(0));
            Assert.IsFalse(s.TrySpend(-1));
            s.Grant(-5);
            Assert.AreEqual(2, s.Current);
        }

        [Test]
        public void Changed_IsRaised()
        {
            var s = ServiceAt(4);
            int got = -1;
            s.Changed += v => got = v;
            _clock.Advance(120d);
            Assert.AreEqual(5, s.Current);
            Assert.AreEqual(5, got);
        }

        [Test]
        public void ClockBackwards_DoesNotLoseOrGain()
        {
            var s = ServiceAt(1);
            _clock.Advance(60d);
            Assert.AreEqual(60d, s.SecondsUntilNextRegen, 1e-6);
            _clock.Advance(-1000d);
            Assert.AreEqual(1, s.Current);
            Assert.AreEqual(60d, s.SecondsUntilNextRegen, 1e-6);
        }
    }
}
