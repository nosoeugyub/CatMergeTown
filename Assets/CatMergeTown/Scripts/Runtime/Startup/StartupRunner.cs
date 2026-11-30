using System;
using CatMergeTown.Data;
using UnityEngine;

namespace CatMergeTown.Startup
{
    /// <summary>
    /// 기본 시작 검증 단계 목록 (T-065): 원격 manifest 조회 → 앱 버전 → 데이터 테이블 버전 → 번들 확인(자리)
    /// → 에셋 미리 불러오기 (T-054: 아이콘·사운드·배경 Addressables).
    /// </summary>
    public static class StartupSteps
    {
        public static StartupSequence CreateDefault(StartupManifest manifest, GameDataSource dataSource)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            return new StartupSequence()
                .Add(new RemoteManifestFetchStep(manifest))
                .Add(new AppVersionCheckStep(() => Application.version, () => manifest.minAppVersion))
                .Add(new DataTableVersionCheckStep(() => manifest.tableVersion,
                    () => dataSource != null ? dataSource.tableVersion : null))
                .Add(new BundleCheckStep())
                .Add(new AssetPreloadStep());
        }
    }

    /// <summary>
    /// 로딩 중에 시작 검증을 돌리는 컴포넌트. 시작 시(또는 Begin 호출 시) 기본 단계 목록을 차례로 실행한다.
    /// 검증이 성공이 아니어도(업데이트 필요·실패) 경고(WarningRaised)와 함께 Finished 는 항상 온다.
    /// 진행을 막을지는 받는 쪽이 정한다 — 로딩 씬(LoadingFlowController, T-066)은 성공이 아니면 안내 팝업을 띄우고 터치 진입을 막는다.
    /// </summary>
    public sealed class StartupRunner : MonoBehaviour
    {
        [Tooltip("로드할 데이터 테이블 묶음 (tableVersion 을 읽는다)")]
        [SerializeField] private GameDataSource dataSource;

        [Tooltip("켜져 있으면 Start 에서 바로 실행")]
        [SerializeField] private bool runOnStart = true;

        /// <summary>진행률 0~1.</summary>
        public event Action<float> ProgressChanged;

        /// <summary>검증 단계 실행 시작 (단계 이름). 로딩 화면 단계 문구용 (T-064).</summary>
        public event Action<string> StepStarted;

        /// <summary>검증이 성공이 아닐 때 경고 팝업에 띄울 내용 (상태, 문구).</summary>
        public event Action<StartupStepStatus, string> WarningRaised;

        /// <summary>검증 끝 (성공이 아니어도 온다).</summary>
        public event Action<StartupSequenceResult> Finished;

        public float Progress { get; private set; }
        public StartupSequenceResult Result { get; private set; }

        private bool _started;

        private void Start()
        {
            if (runOnStart) Begin();
        }

        public void Begin()
        {
            if (_started) return;
            _started = true;

            var manifest = StartupManifest.LoadLocal();
            if (manifest == null)
            {
                Debug.LogWarning($"[Startup] 로컬 manifest(Resources/{StartupManifest.ResourcePath}.json)가 없거나 깨졌다. 빈 기준으로 진행");
                manifest = new StartupManifest();
            }

            var sequence = StartupSteps.CreateDefault(manifest, dataSource);
            sequence.ProgressChanged += p => { Progress = p; ProgressChanged?.Invoke(p); };
            sequence.StepStarted += (step, i) => StepStarted?.Invoke(step.Name);
            sequence.StepCompleted +=(step, r) => Debug.Log($"[Startup] {step.Name}: {r}");
            StartCoroutine(sequence.Run(OnSequenceDone));
        }

        /// <summary>안내 팝업 [다시 시도] (T-066): 끝난 검증을 처음부터 다시 실행한다. 아직 실행 중이면 무시.</summary>
        public void Retry()
        {
            if (_started && Result == null) return; // 실행 중
            _started = false;
            Result = null;
            Progress = 0f;
            Begin();
        }

        private void OnSequenceDone(StartupSequenceResult result)
        {
            Result = result;
            if (!result.IsSuccess)
            {
                string text = result.Status == StartupStepStatus.UpdateRequired
                    ? $"새 버전이 있습니다. 업데이트를 권장합니다.\n({result.Message})"
                    : $"시작 검증 실패: {result.StoppedAt?.Name}\n({result.Message})";
                Debug.LogWarning($"[Startup] {text}");
                WarningRaised?.Invoke(result.Status, text);
            }
            Finished?.Invoke(result);
        }
    }
}
