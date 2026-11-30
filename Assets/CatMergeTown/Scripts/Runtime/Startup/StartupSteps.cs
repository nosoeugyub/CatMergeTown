using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace CatMergeTown.Startup
{
    /// <summary>
    /// 앱 버전 확인: 현재 앱 버전이 최소 요구 버전보다 낮으면 '업데이트 필요'.
    /// 비교 기준(현재 버전·최소 버전)은 주입한다 — 실제 게임은 Application.version 과 manifest.minAppVersion.
    /// 최소 버전이 비어 있으면 확인할 기준이 없으므로 성공.
    /// </summary>
    public sealed class AppVersionCheckStep : SyncStartupStep
    {
        private readonly Func<string> _currentVersion;
        private readonly Func<string> _minimumVersion;
        private readonly float _weight;

        public AppVersionCheckStep(Func<string> currentVersion, Func<string> minimumVersion, float weight = 1f)
        {
            _currentVersion = currentVersion ?? throw new ArgumentNullException(nameof(currentVersion));
            _minimumVersion = minimumVersion ?? throw new ArgumentNullException(nameof(minimumVersion));
            _weight = weight;
        }

        public AppVersionCheckStep(string currentVersion, string minimumVersion, float weight = 1f)
            : this(() => currentVersion, () => minimumVersion, weight) { }

        public override string Name => "앱 버전 확인";
        public override float Weight => _weight;

        protected override StartupStepResult Execute()
        {
            string current = _currentVersion();
            string minimum = _minimumVersion();
            if (string.IsNullOrWhiteSpace(minimum))
                return StartupStepResult.Success("최소 요구 버전이 없어 확인을 건너뜀");
            if (!VersionComparer.TryParse(current, out _))
                return StartupStepResult.Failure($"현재 앱 버전을 읽을 수 없다: '{current}'");
            if (!VersionComparer.TryParse(minimum, out _))
                return StartupStepResult.Failure($"최소 요구 버전을 읽을 수 없다: '{minimum}'");

            return VersionComparer.Compare(current, minimum) < 0
                ? StartupStepResult.UpdateRequired($"앱 버전 {current} < 최소 요구 버전 {minimum}")
                : StartupStepResult.Success($"앱 버전 {current} (최소 {minimum})");
        }
    }

    /// <summary>
    /// 데이터 테이블 버전 확인: manifest 의 테이블 버전과 로드한 테이블 버전(GameDataSource.tableVersion)이
    /// 글자 그대로 같으면 성공, 다르거나 비어 있으면 실패.
    /// </summary>
    public sealed class DataTableVersionCheckStep : SyncStartupStep
    {
        private readonly Func<string> _manifestVersion;
        private readonly Func<string> _loadedVersion;
        private readonly float _weight;

        public DataTableVersionCheckStep(Func<string> manifestVersion, Func<string> loadedVersion, float weight = 1f)
        {
            _manifestVersion = manifestVersion ?? throw new ArgumentNullException(nameof(manifestVersion));
            _loadedVersion = loadedVersion ?? throw new ArgumentNullException(nameof(loadedVersion));
            _weight = weight;
        }

        public DataTableVersionCheckStep(string manifestVersion, string loadedVersion, float weight = 1f)
            : this(() => manifestVersion, () => loadedVersion, weight) { }

        public override string Name => "데이터 테이블 버전 확인";
        public override float Weight => _weight;

        protected override StartupStepResult Execute()
        {
            string expected = _manifestVersion()?.Trim();
            string loaded = _loadedVersion()?.Trim();
            if (string.IsNullOrEmpty(expected))
                return StartupStepResult.Failure("manifest 에 테이블 버전이 없다");
            if (string.IsNullOrEmpty(loaded))
                return StartupStepResult.Failure("로드한 데이터 테이블에 버전이 없다");
            return string.Equals(expected, loaded, StringComparison.Ordinal)
                ? StartupStepResult.Success($"테이블 버전 {loaded}")
                : StartupStepResult.Failure($"테이블 버전 불일치: manifest {expected} / 로드 {loaded}");
        }
    }

    /// <summary>
    /// 번들 검증 자리. 지금은 항상 성공 (Addressables 번들은 모두 앱에 포함된 로컬 그룹 — 에셋 불러오기는 다음 단계 AssetPreloadStep, T-054).
    /// TODO(번들 검증): 원격 번들을 쓰게 되면 여기서 번들 목록·해시 확인과 다운로드를 한다.
    /// </summary>
    public sealed class BundleCheckStep : SyncStartupStep
    {
        private readonly float _weight;

        public BundleCheckStep(float weight = 1f) { _weight = weight; }

        public override string Name => "번들 확인";
        public override float Weight => _weight;

        protected override StartupStepResult Execute()
        {
            // TODO(번들 검증): 번들 검증을 끼워 넣을 자리. 지금은 검증할 번들이 없어 항상 성공.
            return StartupStepResult.Success("번들 검증 없음 (자리만 있음)");
        }
    }

    /// <summary>
    /// 원격 manifest 조회: URL 이 비어 있으면 건너뛰고, 받으면 manifest 의 비어 있지 않은 값을 덮어쓴다.
    /// 받지 못해도(오프라인·시간 초과·형식 오류) 시작을 막지 않고 로컬 기준으로 계속한다 → 항상 성공.
    /// </summary>
    public sealed class RemoteManifestFetchStep : IStartupStep
    {
        private readonly StartupManifest _manifest;
        private readonly float _weight;

        public RemoteManifestFetchStep(StartupManifest manifest, float weight = 1f)
        {
            _manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
            _weight = weight;
        }

        public string Name => "원격 버전 정보 조회";
        public float Weight => _weight;

        public IEnumerator Run(Action<StartupStepResult> complete)
        {
            string url = _manifest.remoteManifestUrl;
            if (string.IsNullOrWhiteSpace(url))
            {
                complete(StartupStepResult.Success("원격 URL 이 비어 있어 건너뜀"));
                yield break;
            }

            using (var request = UnityWebRequest.Get(url.Trim()))
            {
                request.timeout = Math.Max(1, _manifest.remoteTimeoutSec);
                var op = request.SendWebRequest();
                while (!op.isDone) yield return null;

                if (request.result != UnityWebRequest.Result.Success)
                {
                    complete(StartupStepResult.Success($"원격 조회 실패, 로컬 기준 사용: {request.error}"));
                    yield break;
                }

                var remote = StartupManifest.FromJson(request.downloadHandler.text);
                if (remote == null)
                {
                    complete(StartupStepResult.Success("원격 manifest 형식 오류, 로컬 기준 사용"));
                    yield break;
                }

                _manifest.OverrideWith(remote);
                complete(StartupStepResult.Success($"원격 기준 적용 (앱 {_manifest.minAppVersion}, 테이블 {_manifest.tableVersion})"));
            }
        }
    }
}
