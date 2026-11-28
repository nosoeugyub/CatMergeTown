using CatMergeTown.Debugging;
using CatMergeTown.Editor;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-004 완료 기준: 시간 서비스·시간 배율·디버그 메뉴·출시 빌드 설정.
    /// </summary>
    public class GameTimeServiceTests
    {
        private sealed class FakeClock : IRealClock
        {
            public double UtcNowSeconds { get; set; } = 1_800_000_000d;
            public void Advance(double seconds) => UtcNowSeconds += seconds;
        }

        // 메커닉 §3 기본값 (테스트용 고정 값: 에너지 회복 주기, 생산기 쿨타임)
        private const double EnergyRegenSec = 120d;
        private const double GenCooldownSec = 180d;

        private TimeScaleConfig _config;
        private FakeClock _clock;
        private MemoryTimeStateStore _store;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _clock = new FakeClock();
            _store = new MemoryTimeStateStore();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        private GameTimeService Dev() => new GameTimeService(_config, true, _clock, _store);
        private GameTimeService Release() => new GameTimeService(_config, false, _clock, _store);

        // ---------- 완료 기준 1: 개발 빌드 처음 실행 = 10배 ----------

        [Test]
        public void ConfigAsset_ExistsInResources_WithSpecValues()
        {
            CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig();
            var asset = Resources.Load<TimeScaleConfig>(GameTime.ConfigResourcePath);
            Assert.IsNotNull(asset, "Resources/" + GameTime.ConfigResourcePath + " 없음");
            Assert.AreEqual(10f, asset.devDefaultScale, "개발·QA 기본 배율");
            Assert.AreEqual(1f, asset.minScale);
            Assert.AreEqual(60f, asset.maxScale);
        }

        [Test]
        public void DevBuild_FirstRun_ScaleIsDefault10()
        {
            var service = Dev();
            Assert.AreEqual(10f, service.Scale);
            Assert.IsTrue(service.CanChangeScale);
        }

        [Test]
        public void DevBuild_FirstRun_GameTimeStartsAtDeviceTime()
        {
            var service = Dev();
            Assert.AreEqual(_clock.UtcNowSeconds, service.Now, 1e-6);
        }

        [Test]
        public void Editor_IsTreatedAsDevOrQa_UnlessReleaseDefine()
        {
            Assert.AreEqual(!BuildFlavor.HasReleaseDefine, BuildFlavor.IsDevOrQa);
        }

        // ---------- 완료 기준 2: 1~60 범위만, 에너지·쿨타임에 함께 적용 ----------

        [TestCase(0f, 1f)]
        [TestCase(-5f, 1f)]
        [TestCase(1f, 1f)]
        [TestCase(25f, 25f)]
        [TestCase(60f, 60f)]
        [TestCase(61f, 60f)]
        [TestCase(1000f, 60f)]
        public void SetScale_IsClampedTo1to60(float requested, float expected)
        {
            var service = Dev();
            Assert.IsTrue(service.TrySetScale(requested));
            Assert.AreEqual(expected, service.Scale);
        }

        [Test]
        public void Scale_AppliesToBothEnergyRegenAndCooldown()
        {
            var service = Dev();
            Assert.IsTrue(service.TrySetScale(30f));

            // 에너지 회복 기준 시각과 생산기 쿨타임 종료 시각을 같은 게임 시계로 잡는다.
            double energyTimerStart = service.Now;
            double cooldownEnd = service.Now + GenCooldownSec;

            _clock.Advance(6d); // 실제 6초 × 30 = 게임 180초

            double elapsed = service.Now - energyTimerStart;
            Assert.AreEqual(180d, elapsed, 1e-6);
            Assert.AreEqual(1, (int)(elapsed / EnergyRegenSec), "에너지 회복 1회 (120초)");
            Assert.GreaterOrEqual(service.Now, cooldownEnd, "쿨타임 180초 종료");
        }

        [Test]
        public void ChangingScale_KeepsElapsedTimeAndAppliesFromNow()
        {
            var service = Dev(); // x10
            _clock.Advance(10d); // +100
            service.TrySetScale(60f);
            _clock.Advance(10d); // +600
            service.TrySetScale(1f);
            _clock.Advance(10d); // +10

            Assert.AreEqual(1_800_000_000d + 710d, service.Now, 1e-6);
        }

        [Test]
        public void ScaleChanged_IsRaised()
        {
            var service = Dev();
            float got = 0f;
            service.ScaleChanged += s => got = s;
            service.TrySetScale(42f);
            Assert.AreEqual(42f, got);
        }

        // ---------- M4: 앱 종료 중에도 기기 시계 기준으로 진행 ----------

        [Test]
        public void DevBuild_AppClosed30Min_ProgressesWithSavedScale()
        {
            var first = Dev();
            first.TrySetScale(10f);
            double before = first.Now;

            _clock.Advance(30 * 60d); // 앱 종료 상태로 30분
            var relaunched = Dev();   // 같은 저장소에서 복원

            Assert.AreEqual(10f, relaunched.Scale);
            Assert.AreEqual(before + 30 * 60d * 10d, relaunched.Now, 1e-6);
        }

        [Test]
        public void DevBuild_Relaunch_KeepsChosenScale()
        {
            Dev().TrySetScale(37f);
            Assert.AreEqual(37f, Dev().Scale);
        }

        [Test]
        public void ClockGoesBackwards_GameTimeDoesNotRewind()
        {
            var service = Dev();
            double before = service.Now;
            _clock.Advance(-3600d);
            Assert.AreEqual(before, service.Now, 1e-6);
        }

        // ---------- 완료 기준 3: 출시 빌드 = 배율 1, 디버그 메뉴 안 열림 ----------

        [Test]
        public void ReleaseBuild_ScaleIsOne_AndCannotChange()
        {
            var service = Release();
            Assert.AreEqual(1f, service.Scale);
            Assert.IsFalse(service.CanChangeScale);
            Assert.IsFalse(service.TrySetScale(30f));
            Assert.AreEqual(1f, service.Scale);
        }

        [Test]
        public void ReleaseBuild_IgnoresSavedDevState_AndUsesRealTime()
        {
            Dev().TrySetScale(60f);
            _clock.Advance(100d);

            var service = Release();
            Assert.AreEqual(1f, service.Scale);
            Assert.AreEqual(_clock.UtcNowSeconds, service.Now, 1e-6);

            _clock.Advance(30 * 60d);
            Assert.AreEqual(_clock.UtcNowSeconds, service.Now, 1e-6, "30분 = 30분");
        }

        [Test]
        public void DebugMenu_CannotOpen_InReleaseBuild()
        {
            Assert.IsFalse(DebugMenu.CanOpen(false));
        }

        [Test]
        public void DebugMenu_CanOpen_InDevBuild_UnlessReleaseDefine()
        {
            Assert.AreEqual(!BuildFlavor.HasReleaseDefine, DebugMenu.CanOpen(true));
        }

        [Test]
        public void DebugMenu_Open_RespectsServiceFlavor()
        {
            var go = new GameObject("DebugMenuTest");
            try
            {
                var menu = go.AddComponent<DebugMenu>();

                GameTime.SetService(Release());
                Assert.IsFalse(menu.Open());
                Assert.IsFalse(menu.IsOpen);

                GameTime.SetService(Dev());
                Assert.AreEqual(!BuildFlavor.HasReleaseDefine, menu.Open());
            }
            finally
            {
                GameTime.SetService(null);
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(false, false, false)] // Development Build 꺼짐 → 출시
        [TestCase(false, true, true)]   // Development Build → 개발·QA
        [TestCase(true, true, false)]   // CMT_RELEASE 우선 → 출시
        [TestCase(true, false, false)]
        public void BuildFlavor_Resolve(bool releaseDefine, bool debugBuild, bool expectedDev)
        {
            Assert.AreEqual(expectedDev, BuildFlavor.Resolve(releaseDefine, debugBuild));
        }

        // ---------- 빌드 설정 심볼 처리 ----------

        [Test]
        public void DefineHelpers_AddAndRemoveReleaseSymbol()
        {
            const string s = BuildFlavor.ReleaseDefine;
            Assert.AreEqual("A;B;" + s, CatMergeTownBuildFlavorSettings.AddDefine("A;B", s));
            Assert.AreEqual("A;" + s, CatMergeTownBuildFlavorSettings.AddDefine("A;" + s, s), "중복 추가 안 함");
            Assert.AreEqual(s, CatMergeTownBuildFlavorSettings.AddDefine("", s));
            Assert.AreEqual("A;B", CatMergeTownBuildFlavorSettings.RemoveDefine("A;" + s + ";B", s));
            Assert.IsTrue(CatMergeTownBuildFlavorSettings.HasDefine("A; " + s, s));
            Assert.IsFalse(CatMergeTownBuildFlavorSettings.HasDefine("A;CMT_RELEASE_X", s));
        }
        // ApplyRelease/ApplyDevQa 는 스크립팅 심볼을 바꿔 재컴파일을 일으키므로 자동 테스트에서 직접 부르지 않는다.
        // 판별 규칙(BuildFlavor.Resolve)과 심볼 처리만 검사한다.
    }
}
