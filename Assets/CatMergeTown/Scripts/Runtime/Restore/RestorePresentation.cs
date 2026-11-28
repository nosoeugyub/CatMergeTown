using System;
using System.Collections.Generic;
using CatMergeTown.Data;

namespace CatMergeTown.Restore
{
    /// <summary>재생 중인 복구 연출 1개.</summary>
    public sealed class RestoreTransition
    {
        public int FromStage { get; }
        public int ToStage { get; }

        /// <summary>복구 완료(100%) 연출.</summary>
        public bool IsFinal { get; }

        public float Duration { get; }

        /// <summary>탭으로 스킵 가능 (콘텐츠 §2-5: 완료 = 가능, 중간 전환 = 없음).</summary>
        public bool Skippable { get; }

        public float Elapsed { get; internal set; }
        public bool Skipped { get; internal set; }

        /// <summary>0~1. 레이어 교차 전환 진행도.</summary>
        public float Progress => Duration <= 0f ? 1f : Math.Min(1f, Elapsed / Duration);

        public RestoreTransition(int from, int to, bool isFinal, float duration, bool skippable)
        {
            FromStage = from;
            ToStage = to;
            IsFinal = isFinal;
            Duration = Math.Max(0f, duration);
            Skippable = skippable;
        }
    }

    /// <summary>
    /// 복구 소품 레이어 교체 연출의 시간 진행 (화면과 분리된 순수 로직 → EditMode 테스트 가능).
    /// 길이·스킵 여부는 GameConfig 에서 연출을 시작할 때 읽는다 (중간 전환 2초·스킵 없음, 완료 4초·스킵 가능).
    /// 연출 중 또 단계가 바뀌면 차례로 이어서 재생한다.
    /// 화면에 보이는 단계(DisplayedStage)는 연출이 끝나야 다음 단계가 된다.
    /// </summary>
    public sealed class RestorePresentation
    {
        private readonly GameConfig _config;
        private readonly Queue<RestoreTransition> _queue = new Queue<RestoreTransition>();

        public RestoreTransition Current { get; private set; }
        public bool IsPlaying => Current != null;

        /// <summary>지금 다 보이는 단계 (연출 중이면 FromStage).</summary>
        public int DisplayedStage { get; private set; }

        /// <summary>지금 연출이 탭 스킵을 받는가 (스킵 입력 영역 표시 여부).</summary>
        public bool CanSkip => Current != null && Current.Skippable;

        public event Action<RestoreTransition> Started;

        /// <summary>연출이 끝남 (끝까지 재생 또는 스킵). 완료 연출이 끝나면 로비 이동 등이 여기에 연결한다.</summary>
        public event Action<RestoreTransition> Finished;

        public RestorePresentation(GameConfig config, int initialStage)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            DisplayedStage = initialStage;
        }

        /// <summary>연출 없이 단계를 바로 맞춘다 (복원·마을 시작). 대기 중인 연출은 버린다.</summary>
        public void SetStageImmediate(int stage)
        {
            _queue.Clear();
            Current = null;
            DisplayedStage = stage;
        }

        public void Enqueue(RestoreStageChange change)
        {
            var t = change.IsFinal
                ? new RestoreTransition(change.FromStage, change.ToStage, true, _config.restoreCompleteSec, _config.restoreCompleteSkippable)
                : new RestoreTransition(change.FromStage, change.ToStage, false, _config.restoreStageTransitionSec, _config.restoreStageSkippable);
            _queue.Enqueue(t);
            if (Current == null) StartNext();
        }

        /// <summary>시간을 진행한다 (초). 끝난 연출은 Finished 후 다음 연출을 시작한다.</summary>
        public void Tick(float deltaSeconds)
        {
            if (Current == null) return;
            Current.Elapsed += Math.Max(0f, deltaSeconds);
            if (Current.Elapsed >= Current.Duration) FinishCurrent();
        }

        /// <summary>탭 스킵. 스킵할 수 없는 연출(중간 전환)이면 false 이고 아무것도 바뀌지 않는다.</summary>
        public bool TrySkip()
        {
            if (Current == null || !Current.Skippable) return false;
            Current.Skipped = true;
            Current.Elapsed = Current.Duration;
            FinishCurrent();
            return true;
        }

        private void StartNext()
        {
            if (_queue.Count == 0) return;
            Current = _queue.Dequeue();
            Started?.Invoke(Current);
            if (Current.Duration <= 0f) FinishCurrent();
        }

        private void FinishCurrent()
        {
            var done = Current;
            Current = null;
            DisplayedStage = done.ToStage;
            Finished?.Invoke(done);
            StartNext();
        }
    }
}
