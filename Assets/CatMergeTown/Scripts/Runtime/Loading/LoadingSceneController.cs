using System.Collections;
using CatMergeTown.Startup;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Loading
{
    /// <summary>
    /// 로딩 씬 흐름 (T-064 / T-055 자동 진입): 시작 검증(StartupRunner) 진행률·단계 이름을 화면에 보여 주고,
    /// 검증이 끝나면 버튼 입력 없이 다음 씬(빌드 목록 1번 = 메인 씬)을 불러온다.
    /// 검증 경고(업데이트 권장·실패)는 0.2V 에서 StartupRunner 가 로그만 남기고 계속 진행한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingSceneController : MonoBehaviour
    {
        [SerializeField] private StartupRunner runner;
        [SerializeField] private LoadingSceneView view;

        [Tooltip("검증이 끝나면 불러올 씬의 빌드 목록 번호 (0 = 로딩 씬 자신)")]
        [SerializeField] private int nextSceneBuildIndex = 1;

        [Tooltip("검증 단계 문구 형식. {0} = 단계 이름")]
        [SerializeField] private string stepTextFormat = "{0} 중…";

        [Tooltip("검증이 끝나고 메인 씬을 불러오는 동안 문구")]
        [SerializeField] private string enterText = "마을로 가는 중…";

        public StartupRunner Runner => runner;
        public LoadingSceneView View => view;
        public int NextSceneBuildIndex => nextSceneBuildIndex;

        private bool _entering;

        /// <summary>참조를 한 번에 넣는다 (씬 조립용).</summary>
        public void Bind(StartupRunner startupRunner, LoadingSceneView loadingView)
        {
            runner = startupRunner;
            view = loadingView;
        }

        private void Awake()
        {
            // StartupRunner.Start 보다 먼저 구독한다 (Awake 는 모든 Start 보다 먼저 돈다).
            if (view != null) view.SetProgress(0f);
            if (runner == null)
            {
                Debug.LogError("[Loading] StartupRunner 참조가 없다 → 검증 없이 바로 메인 씬으로 간다");
                return;
            }
            runner.ProgressChanged += OnProgress;
            runner.StepStarted += OnStepStarted;
            runner.Finished += OnFinished;
        }

        private void Start()
        {
            if (runner == null) Enter();
        }

        private void OnDestroy()
        {
            if (runner == null) return;
            runner.ProgressChanged -= OnProgress;
            runner.StepStarted -= OnStepStarted;
            runner.Finished -= OnFinished;
        }

        private void OnProgress(float p)
        {
            if (view != null) view.SetProgress(p);
        }

        private void OnStepStarted(string stepName)
        {
            if (view != null) view.SetStage(string.Format(stepTextFormat, stepName));
        }

        private void OnFinished(StartupSequenceResult result) => Enter();

        private void Enter()
        {
            if (_entering) return;
            _entering = true;
            if (view != null)
            {
                view.SetProgress(1f);
                view.SetStage(enterText);
            }
            if (nextSceneBuildIndex < 0 || nextSceneBuildIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogError($"[Loading] 빌드 목록에 {nextSceneBuildIndex}번 씬이 없다 (씬 {SceneManager.sceneCountInBuildSettings}개). 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 실행할 것");
                return;
            }
            StartCoroutine(LoadNext());
        }

        private IEnumerator LoadNext()
        {
            var op = SceneManager.LoadSceneAsync(nextSceneBuildIndex, LoadSceneMode.Single);
            while (op != null && !op.isDone) yield return null;
        }
    }
}
