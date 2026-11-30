using System;
using CatMergeTown.Startup;

namespace CatMergeTown.Loading
{
    /// <summary>로딩 씬 진행 상태 (T-066).</summary>
    public enum LoadingFlowState
    {
        /// <summary>시작 검증 중. 터치해도 아무 일 없다.</summary>
        Verifying,

        /// <summary>검증 성공 → "화면을 터치하여 시작" 문구를 띄우고 터치를 기다린다.</summary>
        WaitingForTouch,

        /// <summary>터치함 → 메인 씬 전환을 요청했다 (1번만).</summary>
        Entering,

        /// <summary>검증 실패·업데이트 필요 → 안내 팝업 (다시 시도 / 스토어 이동). 터치해도 진행하지 않는다.</summary>
        Blocked,
    }

    /// <summary>
    /// 로딩 씬 흐름 판단 (순수 로직 — EditMode 테스트용, T-066):
    /// 검증 실행 → (성공) 터치 대기 → 터치 1번 → 메인 씬 전환 요청 1번.
    /// 검증이 성공이 아니면(실패·업데이트 필요) 터치 문구 대신 안내 팝업 상태가 되고, 다시 시도하면 검증부터 다시 한다.
    /// </summary>
    public sealed class LoadingFlow
    {
        public LoadingFlowState State { get; private set; } = LoadingFlowState.Verifying;

        /// <summary>마지막 검증 결과 (아직 없으면 null).</summary>
        public StartupSequenceResult Result { get; private set; }

        /// <summary>"화면을 터치하여 시작" 문구를 보여야 한다.</summary>
        public bool ShowsTouchPrompt => State == LoadingFlowState.WaitingForTouch;

        /// <summary>안내 팝업을 보여야 한다.</summary>
        public bool ShowsPopup => State == LoadingFlowState.Blocked;

        /// <summary>팝업이 '업데이트 필요' 안내다 (스토어 이동 버튼을 보인다).</summary>
        public bool IsUpdateRequired => State == LoadingFlowState.Blocked && Result != null &&
                                        Result.Status == StartupStepStatus.UpdateRequired;

        /// <summary>메인 씬 전환 요청한 횟수 (0 또는 1).</summary>
        public int EnterRequestCount { get; private set; }

        /// <summary>상태가 바뀌었다.</summary>
        public event Action<LoadingFlowState> StateChanged;

        /// <summary>메인 씬 전환 요청 (터치 뒤 정확히 1번).</summary>
        public event Action EnterRequested;

        /// <summary>다시 시도 → 검증을 다시 실행해야 한다.</summary>
        public event Action RetryRequested;

        /// <summary>검증이 끝났다. 검증 중이 아닐 때 온 결과는 무시하고 false.</summary>
        public bool CompleteVerification(StartupSequenceResult result)
        {
            if (State != LoadingFlowState.Verifying) return false;
            Result = result;
            SetState(result != null && result.IsSuccess ? LoadingFlowState.WaitingForTouch : LoadingFlowState.Blocked);
            return true;
        }

        /// <summary>화면 터치. 터치 대기 중일 때만 메인 씬 전환을 요청하고 true (두 번째부터는 false).</summary>
        public bool Touch()
        {
            if (State != LoadingFlowState.WaitingForTouch) return false;
            SetState(LoadingFlowState.Entering);
            EnterRequestCount++;
            EnterRequested?.Invoke();
            return true;
        }

        /// <summary>팝업 [다시 시도]: 팝업을 닫고 검증 중으로 돌아간다. 팝업 상태가 아니면 false.</summary>
        public bool Retry()
        {
            if (State != LoadingFlowState.Blocked) return false;
            Result = null;
            SetState(LoadingFlowState.Verifying);
            RetryRequested?.Invoke();
            return true;
        }

        private void SetState(LoadingFlowState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
