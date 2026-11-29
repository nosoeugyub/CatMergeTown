using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Startup;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-065 완료 기준:
    /// 1) 단계 3개 → 넣은 순서대로 실행, 진행률 0 → 1 로 늘기만 한다
    /// 2) 앱 1.0.0 / 최소 1.1.0 → '업데이트 필요', 다음 단계 실행 안 됨
    /// 3) manifest 테이블 버전 ≠ 로드한 버전 → 실패, 같으면 성공
    /// 4) BundleCheckStep 은 항상 성공, 프로젝트에 Addressables 참조 없음
    /// </summary>
    public class StartupSequenceTests
    {
        /// <summary>실행 순서를 기록하고 정해진 결과를 내는 시험용 단계. frames 만큼 yield 한 뒤 끝난다.</summary>
        private sealed class RecordingStep : IStartupStep
        {
            private readonly List<string> _log;
            private readonly StartupStepResult _result;
            private readonly int _frames;

            public RecordingStep(string name, float weight, List<string> log, StartupStepResult? result = null, int frames = 0)
            {
                Name = name;
                Weight = weight;
                _log = log;
                _result = result ?? StartupStepResult.Success();
                _frames = frames;
            }

            public string Name { get; }
            public float Weight { get; }

            public IEnumerator Run(Action<StartupStepResult> complete)
            {
                _log.Add(Name);
                for (int i = 0; i < _frames; i++) yield return null;
                complete(_result);
            }
        }

        // ───────── 1) 순서·진행률 ─────────

        [Test]
        public void ThreeSteps_RunInInsertionOrder_ProgressRisesFromZeroToOne()
        {
            var log = new List<string>();
            var started = new List<string>();
            var progress = new List<float>();

            var seq = new StartupSequence()
                .Add(new RecordingStep("A", 1f, log, frames: 2))
                .Add(new RecordingStep("B", 3f, log))
                .Add(new RecordingStep("C", 0.5f, log, frames: 1));
            seq.StepStarted += (s, i) => started.Add(s.Name);
            seq.ProgressChanged += p => progress.Add(p);

            var result = seq.RunImmediate();

            Assert.IsTrue(result.IsSuccess);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, log);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, started);
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, result.Results.Select(r => r.step.Name).ToArray());

            Assert.That(progress.Count, Is.GreaterThanOrEqualTo(2));
            Assert.AreEqual(0f, progress.First(), 1e-6f, "진행률은 0 에서 시작");
            Assert.AreEqual(1f, progress.Last(), 1e-6f, "진행률은 1 로 끝남");
            for (int i = 1; i < progress.Count; i++)
                Assert.Greater(progress[i], progress[i - 1], $"진행률이 줄거나 멈춤: {string.Join(", ", progress)}");
            Assert.AreEqual(1f, seq.Progress, 1e-6f);
        }

        [Test]
        public void Progress_FollowsWeights()
        {
            var log = new List<string>();
            var progress = new List<float>();
            var seq = new StartupSequence()
                .Add(new RecordingStep("A", 1f, log))
                .Add(new RecordingStep("B", 3f, log));
            seq.ProgressChanged += p => progress.Add(p);
            seq.RunImmediate();
            CollectionAssert.AreEqual(new[] { 0f, 0.25f, 1f }, progress);
        }

        [Test]
        public void ZeroWeights_StillRiseToOne()
        {
            var log = new List<string>();
            var progress = new List<float>();
            var seq = new StartupSequence()
                .Add(new RecordingStep("A", 0f, log))
                .Add(new RecordingStep("B", 0f, log));
            seq.ProgressChanged += p => progress.Add(p);
            seq.RunImmediate();
            CollectionAssert.AreEqual(new[] { 0f, 0.5f, 1f }, progress);
        }

        // ───────── 2) 앱 버전 ─────────

        [Test]
        public void AppVersionBelowMinimum_UpdateRequired_AndNextStepNotRun()
        {
            var log = new List<string>();
            var progress = new List<float>();
            var appStep = new AppVersionCheckStep("1.0.0", "1.1.0");
            var seq = new StartupSequence()
                .Add(new RecordingStep("before", 1f, log))
                .Add(appStep)
                .Add(new RecordingStep("after", 1f, log));
            seq.ProgressChanged += p => progress.Add(p);

            var result = seq.RunImmediate();

            Assert.AreEqual(StartupStepStatus.UpdateRequired, result.Status);
            Assert.AreSame(appStep, result.StoppedAt);
            CollectionAssert.AreEqual(new[] { "before" }, log, "업데이트 필요 다음 단계는 실행되지 않아야 한다");
            Assert.AreEqual(2, result.Results.Count);
            for (int i = 1; i < progress.Count; i++) Assert.Greater(progress[i], progress[i - 1]);
        }

        [TestCase("1.0.0", "1.1.0", StartupStepStatus.UpdateRequired)]
        [TestCase("1.1.0", "1.1.0", StartupStepStatus.Success)]
        [TestCase("1.1", "1.1.0", StartupStepStatus.Success)]
        [TestCase("1.10.0", "1.9.0", StartupStepStatus.Success)]
        [TestCase("2.0", "1.9.9", StartupStepStatus.Success)]
        [TestCase("0.1", "0.2", StartupStepStatus.UpdateRequired)]
        [TestCase("1.0.0", "", StartupStepStatus.Success)]
        [TestCase("abc", "1.0", StartupStepStatus.Failure)]
        public void AppVersionCheck_ComparesVersions(string current, string minimum, StartupStepStatus expected)
        {
            var result = RunSingle(new AppVersionCheckStep(current, minimum));
            Assert.AreEqual(expected, result.Status, result.Message);
        }

        [Test]
        public void AppVersionCheck_ReadsInjectedSourcesWhenRun()
        {
            string min = "1.0.0";
            var step = new AppVersionCheckStep(() => "1.0.0", () => min);
            min = "1.1.0"; // 원격 manifest 가 실행 전에 기준을 바꾼 경우
            Assert.AreEqual(StartupStepStatus.UpdateRequired, RunSingle(step).Status);
        }

        // ───────── 3) 데이터 테이블 버전 ─────────

        [Test]
        public void DataTableVersion_Mismatch_Fails_Match_Succeeds()
        {
            Assert.AreEqual(StartupStepStatus.Failure, RunSingle(new DataTableVersionCheckStep("2", "1")).Status);
            Assert.AreEqual(StartupStepStatus.Success, RunSingle(new DataTableVersionCheckStep("1", "1")).Status);
        }

        [Test]
        public void DataTableVersion_UsesManifestAndLoadedDataSource()
        {
            var manifest = StartupManifest.FromJson("{\"minAppVersion\":\"0.1\",\"tableVersion\":\"3\"}");
            Assert.IsNotNull(manifest);
            var source = ScriptableObject.CreateInstance<GameDataSource>();
            try
            {
                var step = new DataTableVersionCheckStep(() => manifest.tableVersion, () => source.tableVersion);

                source.tableVersion = "2";
                Assert.AreEqual(StartupStepStatus.Failure, RunSingle(step).Status);

                source.tableVersion = "3";
                Assert.AreEqual(StartupStepStatus.Success, RunSingle(step).Status);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void DataTableVersion_Failure_StopsSequence()
        {
            var log = new List<string>();
            var result = new StartupSequence()
                .Add(new DataTableVersionCheckStep("2", "1"))
                .Add(new RecordingStep("after", 1f, log))
                .RunImmediate();
            Assert.AreEqual(StartupStepStatus.Failure, result.Status);
            Assert.IsEmpty(log);
        }

        [Test]
        public void ProjectManifest_MatchesProjectTables()
        {
            // 앱에 넣은 로컬 manifest 와 실제 GameDataSource 의 테이블 버전이 맞아야 기본 시작 검증이 통과한다.
            var manifest = StartupManifest.LoadLocal();
            Assert.IsNotNull(manifest, $"Resources/{StartupManifest.ResourcePath}.json 이 없다");
            var source = AssetDatabase.LoadAssetAtPath<GameDataSource>("Assets/CatMergeTown/Data/GameDataSource.asset");
            Assert.IsNotNull(source);
            Assert.AreEqual(StartupStepStatus.Success,
                RunSingle(new DataTableVersionCheckStep(manifest.tableVersion, source.tableVersion)).Status);
            Assert.AreEqual(StartupStepStatus.Success,
                RunSingle(new AppVersionCheckStep(PlayerSettings.bundleVersion, manifest.minAppVersion)).Status,
                "현재 PlayerSettings 버전이 로컬 manifest 최소 버전보다 낮다");
        }

        [Test]
        public void DefaultSequence_EmptyRemoteUrl_SkipsRemoteAndPasses()
        {
            var manifest = new StartupManifest { minAppVersion = "0.0.1", tableVersion = "1", remoteManifestUrl = "" };
            var source = ScriptableObject.CreateInstance<GameDataSource>();
            try
            {
                source.tableVersion = "1";
                var seq = StartupSteps.CreateDefault(manifest, source);
                var result = seq.RunImmediate();
                Assert.IsTrue(result.IsSuccess, result.Message);
                Assert.AreEqual(4, result.Results.Count);
                Assert.IsInstanceOf<RemoteManifestFetchStep>(seq.Steps[0]);
                Assert.IsInstanceOf<BundleCheckStep>(seq.Steps[seq.Steps.Count - 1]);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        [Test]
        public void Manifest_OverrideWith_KeepsLocalWhenRemoteEmpty()
        {
            var local = new StartupManifest { minAppVersion = "0.1", tableVersion = "1", remoteManifestUrl = "u" };
            local.OverrideWith(new StartupManifest { minAppVersion = "0.2", tableVersion = "" });
            Assert.AreEqual("0.2", local.minAppVersion);
            Assert.AreEqual("1", local.tableVersion);
            Assert.AreEqual("u", local.remoteManifestUrl);
        }

        // ───────── 4) 번들 자리·Addressables 없음 ─────────

        [Test]
        public void BundleCheckStep_AlwaysSucceeds()
        {
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(StartupStepStatus.Success, RunSingle(new BundleCheckStep()).Status);
            Assert.AreEqual(StartupStepStatus.Success, RunSingle(new BundleCheckStep(0f)).Status);
        }

        [Test]
        public void Project_HasNoAddressablesReference()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string packages = File.ReadAllText(Path.Combine(projectRoot, "Packages", "manifest.json"));
            StringAssert.DoesNotContain("com.unity.addressables", packages, "Packages/manifest.json 에 Addressables 패키지가 있다");

            string lockPath = Path.Combine(projectRoot, "Packages", "packages-lock.json");
            if (File.Exists(lockPath))
                StringAssert.DoesNotContain("com.unity.addressables", File.ReadAllText(lockPath), "packages-lock.json 에 Addressables 가 있다");

            var loaded = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.StartsWith("CatMergeTown", StringComparison.Ordinal)).ToArray();
            Assert.IsNotEmpty(loaded);
            foreach (var asm in loaded)
            {
                var bad = asm.GetReferencedAssemblies().Where(r => r.Name.IndexOf("Addressables", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                Assert.IsEmpty(bad, $"{asm.GetName().Name} 가 Addressables 를 참조한다");
            }

            string root = Path.Combine(Application.dataPath, "CatMergeTown");
            foreach (var asmdef in Directory.GetFiles(root, "*.asmdef", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("Addressables", File.ReadAllText(asmdef), asmdef);
        }

        // ───────── 도우미 ─────────

        private static StartupStepResult RunSingle(IStartupStep step)
        {
            var result = new StartupSequence().Add(step).RunImmediate();
            return result.Results.Single().result;
        }
    }
}
