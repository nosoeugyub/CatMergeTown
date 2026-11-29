using System;
using System.Collections;

namespace CatMergeTown.Startup
{
    /// <summary>시작 검증 단계 하나의 실행 결과 종류.</summary>
    public enum StartupStepStatus
    {
        Success,
        Failure,
        /// <summary>앱(또는 데이터)이 최소 요구 버전보다 낮다. 0.2V 는 경고 팝업만 띄우고 계속 진행 (강제 업데이트는 스토어 출시 때).</summary>
        UpdateRequired,
    }

    /// <summary>시작 검증 단계 실행 결과 (상태 + 사람이 읽는 설명).</summary>
    public readonly struct StartupStepResult
    {
        public readonly StartupStepStatus Status;
        public readonly string Message;

        public StartupStepResult(StartupStepStatus status, string message)
        {
            Status = status;
            Message = message ?? string.Empty;
        }

        public bool IsSuccess => Status == StartupStepStatus.Success;

        public static StartupStepResult Success(string message = null) => new StartupStepResult(StartupStepStatus.Success, message);
        public static StartupStepResult Failure(string message) => new StartupStepResult(StartupStepStatus.Failure, message);
        public static StartupStepResult UpdateRequired(string message) => new StartupStepResult(StartupStepStatus.UpdateRequired, message);

        public override string ToString() => string.IsNullOrEmpty(Message) ? Status.ToString() : $"{Status}: {Message}";
    }

    /// <summary>
    /// 로딩 중에 StartupSequence 가 차례로 실행하는 시작 검증 단계 (T-065).
    /// Run 은 코루틴으로 돌고, 끝날 때 complete 를 정확히 한 번 부른다.
    /// 즉시 끝나는 단계는 <see cref="SyncStartupStep"/> 을 상속하면 된다.
    /// </summary>
    public interface IStartupStep
    {
        /// <summary>단계 이름 (로그·진행 표시용).</summary>
        string Name { get; }

        /// <summary>진행률 가중치. 전체 진행률 = 끝난 단계 가중치 합 / 전체 가중치 합. 0 이하는 0 으로 본다.</summary>
        float Weight { get; }

        IEnumerator Run(Action<StartupStepResult> complete);
    }

    /// <summary>기다릴 것 없이 바로 결과를 내는 단계의 기본 클래스.</summary>
    public abstract class SyncStartupStep : IStartupStep
    {
        public abstract string Name { get; }
        public virtual float Weight => 1f;

        protected abstract StartupStepResult Execute();

        public IEnumerator Run(Action<StartupStepResult> complete)
        {
            StartupStepResult result;
            try
            {
                result = Execute();
            }
            catch (Exception e)
            {
                result = StartupStepResult.Failure($"{Name} 실행 중 예외: {e.Message}");
            }
            complete?.Invoke(result);
            yield break;
        }
    }
}
