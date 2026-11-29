using System;
using System.Collections;
using System.Collections.Generic;

namespace CatMergeTown.Startup
{
    /// <summary>시작 검증 전체 결과.</summary>
    public sealed class StartupSequenceResult
    {
        /// <summary>모든 단계가 성공이면 Success, 아니면 멈춘 단계의 상태.</summary>
        public StartupStepStatus Status { get; internal set; } = StartupStepStatus.Success;

        /// <summary>성공이 아닌 결과를 낸 단계 (모두 성공이면 null). 이 단계 뒤의 단계는 실행되지 않았다.</summary>
        public IStartupStep StoppedAt { get; internal set; }

        /// <summary>실행한 단계와 결과 (실행 순서).</summary>
        public readonly List<(IStartupStep step, StartupStepResult result)> Results = new List<(IStartupStep, StartupStepResult)>();

        public bool IsSuccess => Status == StartupStepStatus.Success;
        public string Message => StoppedAt == null ? string.Empty : Results[Results.Count - 1].result.Message;
    }

    /// <summary>
    /// 시작 검증 단계를 넣은 순서대로 하나씩 실행하고 진행률(0 → 1)을 알린다 (T-065).
    /// 단계가 Success 가 아닌 결과(Failure·UpdateRequired)를 내면 거기서 멈추고 다음 단계는 실행하지 않는다.
    /// 멈춘 뒤 게임을 계속할지는 호출 쪽(StartupRunner)이 정한다 — 0.2V 는 경고만 띄우고 계속 진행.
    /// 진행률은 줄어들지 않으며, 실행이 끝나면(멈춘 경우 포함) 마지막에 1 을 알린다.
    /// </summary>
    public sealed class StartupSequence
    {
        private readonly List<IStartupStep> _steps = new List<IStartupStep>();

        /// <summary>진행률 변화 (0~1, 늘기만 한다).</summary>
        public event Action<float> ProgressChanged;

        /// <summary>단계 실행 시작 (단계, 0부터 센 순번).</summary>
        public event Action<IStartupStep, int> StepStarted;

        /// <summary>단계 실행 끝.</summary>
        public event Action<IStartupStep, StartupStepResult> StepCompleted;

        public float Progress { get; private set; }
        public bool IsRunning { get; private set; }
        public StartupSequenceResult LastResult { get; private set; }

        public IReadOnlyList<IStartupStep> Steps => _steps;

        public StartupSequence Add(IStartupStep step)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            if (IsRunning) throw new InvalidOperationException("실행 중에는 단계를 추가할 수 없다");
            _steps.Add(step);
            return this;
        }

        /// <summary>코루틴으로 실행 (MonoBehaviour.StartCoroutine 에 넘긴다).</summary>
        public IEnumerator Run(Action<StartupSequenceResult> done = null)
        {
            if (IsRunning) throw new InvalidOperationException("이미 실행 중이다");
            IsRunning = true;
            var result = new StartupSequenceResult();
            Progress = 0f;
            ProgressChanged?.Invoke(0f);

            float total = 0f;
            foreach (var s in _steps) total += Math.Max(0f, s.Weight);
            bool equalWeights = total <= 0f; // 가중치가 모두 0 이면 단계 수로 나눈다
            float completed = 0f;

            for (int i = 0; i < _steps.Count; i++)
            {
                var step = _steps[i];
                StepStarted?.Invoke(step, i);

                bool finished = false;
                StartupStepResult stepResult = default;
                IEnumerator routine = null;
                try
                {
                    routine = step.Run(r =>
                    {
                        if (finished) return;
                        finished = true;
                        stepResult = r;
                    });
                }
                catch (Exception e)
                {
                    finished = true;
                    stepResult = StartupStepResult.Failure($"{step.Name} 실행 중 예외: {e.Message}");
                }

                if (routine != null)
                {
                    while (true)
                    {
                        bool more;
                        try
                        {
                            more = routine.MoveNext();
                        }
                        catch (Exception e)
                        {
                            if (!finished) { finished = true; stepResult = StartupStepResult.Failure($"{step.Name} 실행 중 예외: {e.Message}"); }
                            break;
                        }
                        if (!more) break;
                        yield return routine.Current;
                    }
                }

                if (!finished)
                    stepResult = StartupStepResult.Failure($"{step.Name} 단계가 결과를 알리지 않고 끝났다");

                result.Results.Add((step, stepResult));
                StepCompleted?.Invoke(step, stepResult);

                completed += equalWeights ? 1f : Math.Max(0f, step.Weight);
                SetProgress(equalWeights ? completed / _steps.Count : completed / total);

                if (!stepResult.IsSuccess)
                {
                    result.Status = stepResult.Status;
                    result.StoppedAt = step;
                    break;
                }
            }

            SetProgress(1f);
            LastResult = result;
            IsRunning = false;
            done?.Invoke(result);
        }

        /// <summary>
        /// 코루틴 없이 끝까지 바로 실행한다 (EditMode 테스트·동기 호출용).
        /// 중첩 IEnumerator 를 따라 들어가며, AsyncOperation 등 프레임을 기다리는 값은 그냥 다음 MoveNext 로 넘긴다.
        /// </summary>
        public StartupSequenceResult RunImmediate(int maxIterations = 1_000_000)
        {
            StartupSequenceResult result = null;
            Drain(Run(r => result = r), maxIterations);
            return result;
        }

        internal static void Drain(IEnumerator root, int maxIterations)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(root);
            int guard = 0;
            while (stack.Count > 0)
            {
                if (++guard > maxIterations) throw new InvalidOperationException("시작 검증이 끝나지 않는다 (반복 한도 초과)");
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) stack.Push(nested);
            }
        }

        private void SetProgress(float value)
        {
            if (value > 1f) value = 1f;
            if (value <= Progress) return; // 늘기만 한다
            Progress = value;
            ProgressChanged?.Invoke(value);
        }
    }
}
