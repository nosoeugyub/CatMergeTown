using System;
using CatMergeTown.Startup;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Loading
{
    /// <summary>
    /// 로딩 씬 흐름 (T-064 → T-066 → T-094): 시작 검증(StartupRunner) 실행 → 진행률·단계 이름 표시 →
    /// 검증 성공이면 같은 로딩 화면 위에 "화면을 터치하여 시작" 깜빡임 문구 → 화면 아무 곳 터치 1번 → 메인 씬(빌드 목록 1번) 전환 1번.
    /// 터치 전에는 메인 씬을 불러오지 않으므로 머지 보드가 비쳐 보이지 않는다.
    /// 검증 실패·업데이트 필요이면 터치 문구 대신 안내 팝업 (다시 시도 / 스토어 이동 자리). 시작 버튼은 없다.
    /// 판단은 <see cref="LoadingFlow"/> (순수 로직) 이 하고, 이 컴포넌트는 화면·씬 전환을 잇는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoadingFlowController : MonoBehaviour
    {
        [SerializeField] private StartupRunner runner;
        [SerializeField] private LoadingSceneView view;

        [Tooltip("터치하면 불러올 씬의 빌드 목록 번호 (0 = 로딩 씬 자신)")]
        [SerializeField] private int nextSceneBuildIndex = 1;

        [Tooltip("검증 단계 문구 형식. {0} = 단계 이름")]
        [SerializeField] private string stepTextFormat = "{0} 중…";

        [Tooltip("검증이 끝나면 띄우는 깜빡임 문구")]
        [SerializeField] private string touchPromptText = "화면을 터치하여 시작";

        // T-094: T-087 의 autoEnterAfterVerify(검증 뒤 바로 메인 씬 → 보드 위 타이틀에서 터치)는 없앴다.
        // 터치는 로딩 화면에서 한 번만 받고, 터치 전에는 메인 씬(머지 보드)을 불러오지 않는다.
        // 메인 씬 타이틀은 StartTouchHandoff 로 "이미 터치함" 을 받아 다시 뜨지 않는다 → 시작 터치는 여전히 1번.

        [Tooltip("터치 뒤 메인 씬을 불러오는 동안 문구")]
        [SerializeField] private string enterText = "마을로 가는 중…";

        [Tooltip("업데이트 필요 팝업 문구. {0} = 검증 메시지")]
        [SerializeField] private string updateRequiredFormat = "새 버전이 있습니다.\n스토어에서 업데이트해 주세요.\n({0})";

        [Tooltip("검증 실패 팝업 문구. {0} = 멈춘 단계, {1} = 검증 메시지")]
        [SerializeField] private string failureFormat = "시작 준비에 실패했습니다.\n다시 시도해 주세요.\n({0}: {1})";

        [Tooltip("스토어 이동 주소 (자리). 비어 있으면 로그만 남긴다 — 스토어 출시 때 채운다")]
        [SerializeField] private string storeUrl = "";

        public StartupRunner Runner => runner;
        public LoadingSceneView View => view;
        public int NextSceneBuildIndex => nextSceneBuildIndex;
        public string TouchPromptText => touchPromptText;

        /// <summary>흐름 상태 (처음 접근할 때 만든다 — EditMode 테스트는 Awake 없이 쓴다).</summary>
        public LoadingFlow Flow => EnsureFlow();

        /// <summary>메인 씬 전환을 요청했다 (빌드 목록 번호). 터치 뒤 정확히 1번.</summary>
        public event Action<int> SceneLoadRequested;

        /// <summary>
        /// 실제 씬 전환 (테스트에서 바꿔 끼운다). 기본값은 SceneManager.LoadSceneAsync.
        /// </summary>
        public Action<int> SceneLoader { get; set; }

        private LoadingFlow _flow;
        private bool _viewHooked;

        /// <summary>참조를 한 번에 넣는다 (씬 조립용).</summary>
        public void Bind(StartupRunner startupRunner, LoadingSceneView loadingView)
        {
            runner = startupRunner;
            view = loadingView;
        }

        private LoadingFlow EnsureFlow()
        {
            if (_flow != null) return _flow;
            _flow = new LoadingFlow();
            _flow.StateChanged += ApplyState;
            _flow.EnterRequested += RequestSceneLoad;
            _flow.RetryRequested += OnRetryRequested;
            return _flow;
        }

        /// <summary>터치 영역·팝업 버튼에 연결한다. 여러 번 불러도 1번만 연결한다.</summary>
        public void HookView()
        {
            EnsureFlow();
            if (_viewHooked || view == null) return;
            _viewHooked = true;
            if (view.TapArea != null) view.TapArea.Tapped += HandleTap;
            if (view.RetryButton != null) view.RetryButton.onClick.AddListener(HandleRetry);
            if (view.StoreButton != null) view.StoreButton.onClick.AddListener(OnStoreClicked);
            view.ShowTouchPrompt(false);
            view.HidePopup();
        }

        private void Awake()
        {
            // StartupRunner.Start 보다 먼저 구독한다 (Awake 는 모든 Start 보다 먼저 돈다).
            HookView();
            if (view != null) view.SetProgress(0f);
            if (runner == null)
            {
                Debug.LogError("[Loading] StartupRunner 참조가 없다 → 검증 없이 터치 대기로 간다");
                return;
            }
            runner.ProgressChanged += OnProgress;
            runner.StepStarted += OnStepStarted;
            runner.Finished += OnVerificationFinished;
        }

        private void Start()
        {
            if (view == null || view.TapArea == null)
                Debug.LogWarning("[Loading] 터치 영역(TapAnywhere)이 없다 → 화면 입력을 직접 받는다. 메뉴 CatMergeTown/Setup/Assemble Loading Scene 으로 다시 조립할 것");
            if (runner == null) OnVerificationFinished(new StartupSequenceResult());
        }

        private void Update()
        {
            // 예전에 저장된 로딩 씬(터치 영역 없음)에서도 진행할 수 있게 하는 대비책
            if (view != null && view.TapArea != null) return;
            if (_flow == null || _flow.State != LoadingFlowState.WaitingForTouch) return;
            if (Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began))
                OnScreenTouched();
        }

        private void OnDestroy()
        {
            if (view != null && _viewHooked)
            {
                if (view.TapArea != null) view.TapArea.Tapped -= HandleTap;
                if (view.RetryButton != null) view.RetryButton.onClick.RemoveListener(HandleRetry);
                if (view.StoreButton != null) view.StoreButton.onClick.RemoveListener(OnStoreClicked);
            }
            if (runner == null) return;
            runner.ProgressChanged -= OnProgress;
            runner.StepStarted -= OnStepStarted;
            runner.Finished -= OnVerificationFinished;
        }

        private void OnProgress(float p)
        {
            if (view != null) view.SetProgress(p);
        }

        private void OnStepStarted(string stepName)
        {
            if (view != null) view.SetStage(string.Format(stepTextFormat, stepName));
        }

        /// <summary>검증 끝 → 성공이면 터치 대기, 아니면 안내 팝업.</summary>
        public void OnVerificationFinished(StartupSequenceResult result)
        {
            if (view != null) view.SetProgress(1f);
            EnsureFlow().CompleteVerification(result);
        }

        /// <summary>화면 터치. 검증 성공 뒤 첫 터치만 메인 씬 전환을 요청한다.</summary>
        public bool OnScreenTouched() => EnsureFlow().Touch();

        /// <summary>팝업 [다시 시도].</summary>
        public bool OnRetryClicked() => EnsureFlow().Retry();

        private void HandleTap() => OnScreenTouched();
        private void HandleRetry() => OnRetryClicked();

        /// <summary>팝업 [스토어 이동] (자리): 주소가 있으면 연다.</summary>
        public void OnStoreClicked()
        {
            if (string.IsNullOrWhiteSpace(storeUrl))
            {
                Debug.Log("[Loading] 스토어 이동: 주소가 아직 없다 (스토어 출시 때 storeUrl 을 채운다)");
                return;
            }
            Application.OpenURL(storeUrl);
        }

        /// <summary>검증 결과로 팝업 문구를 만든다.</summary>
        public string PopupMessageFor(StartupSequenceResult result)
        {
            if (result == null) return string.Format(failureFormat, "-", "검증 결과 없음");
            return result.Status == StartupStepStatus.UpdateRequired
                ? string.Format(updateRequiredFormat, result.Message)
                : string.Format(failureFormat, result.StoppedAt != null ? result.StoppedAt.Name : "-", result.Message);
        }

        private void ApplyState(LoadingFlowState state)
        {
            if (view == null) return;
            switch (state)
            {
                case LoadingFlowState.WaitingForTouch:
                    view.HidePopup();
                    view.ShowProgressBar(false); // 12-03: "터치하여 시작" 화면에는 로딩바를 두지 않는다
                    view.SetStage(string.Empty);
                    if (view.TouchPrompt != null) view.TouchPrompt.text = touchPromptText;
                    view.ShowTouchPrompt(true);
                    break;
                case LoadingFlowState.Blocked:
                    view.ShowTouchPrompt(false);
                    view.ShowProgressBar(false);
                    view.SetStage(string.Empty);
                    view.ShowPopup(PopupMessageFor(_flow.Result), _flow.IsUpdateRequired);
                    break;
                case LoadingFlowState.Entering:
                    view.ShowTouchPrompt(false);
                    view.ShowProgressBar(false);
                    view.SetStage(enterText);
                    break;
                case LoadingFlowState.Verifying:
                    view.HidePopup();
                    view.ShowTouchPrompt(false);
                    view.ShowProgressBar(true);
                    view.SetProgress(0f);
                    break;
            }
        }

        private void OnRetryRequested()
        {
            if (runner != null) runner.Retry();
            else OnVerificationFinished(new StartupSequenceResult());
        }

        private void RequestSceneLoad()
        {
            StartTouchHandoff.MarkTouched(); // 메인 씬 타이틀이 다시 터치를 받지 않게 (T-094)
            SceneLoadRequested?.Invoke(nextSceneBuildIndex);
            (SceneLoader ?? LoadScene)(nextSceneBuildIndex);
        }

        private static void LoadScene(int buildIndex)
        {
            if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogError($"[Loading] 빌드 목록에 {buildIndex}번 씬이 없다 (씬 {SceneManager.sceneCountInBuildSettings}개). 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 실행할 것");
                return;
            }
            SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
        }
    }
}
