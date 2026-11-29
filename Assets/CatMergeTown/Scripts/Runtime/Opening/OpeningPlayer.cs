using System;
using System.Collections.Generic;
using CatMergeTown.Save;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 재생 진행 (순수 로직 — EditMode 테스트용).
    /// 컷 길이: 모든 컷에 duration(초)이 있으면 그 길이대로 넘기고(T-081), 합이 maxDuration(GameConfig.openingMaxSec,
    /// 콘텐츠 §2-5 "30초 이내")을 넘으면 비율대로 줄인다. 길이가 없는 컷이 하나라도 있으면(예전 에셋) maxDuration 을 컷 수로 똑같이 나눈다.
    /// 컷 안의 대사 줄(lines)은 컷 길이를 줄 수로 똑같이 나눠 차례로 넘긴다.
    /// 화면을 탭하면 다음 대사 줄(없으면 다음 장면)로 바로 넘어가고(마지막이면 끝), 스킵하면 즉시 끝난다.
    /// </summary>
    public sealed class OpeningPlayer
    {
        public IReadOnlyList<OpeningScript.Page> Pages { get; }
        public float Duration { get; }
        public bool Skippable { get; }
        public float Elapsed { get; private set; }
        public int PageIndex { get; private set; }
        public int LineIndex { get; private set; }
        public bool IsFinished { get; private set; }
        public bool WasSkipped { get; private set; }

        private readonly float[] _starts;   // 컷 시작 시각
        private readonly float[] _lengths;  // 컷 길이

        /// <summary>장면이 바뀌었다 (인자 = 새 장면 번호).</summary>
        public event Action<int> PageChanged;

        /// <summary>같은 장면 안에서 대사 줄이 바뀌었다 (인자 = 새 줄 번호).</summary>
        public event Action<int> LineChanged;

        /// <summary>끝까지 봤거나 스킵했다 (1회).</summary>
        public event Action Finished;

        public OpeningPlayer(IReadOnlyList<OpeningScript.Page> pages, float maxDuration, bool skippable)
        {
            Pages = pages ?? Array.Empty<OpeningScript.Page>();
            Skippable = skippable;
            float max = Mathf.Max(0f, maxDuration);
            int n = Pages.Count;
            _starts = new float[n];
            _lengths = new float[n];

            bool allTimed = n > 0;
            foreach (var p in Pages) if (p == null || p.duration <= 0f) allTimed = false;

            float total = 0f;
            if (allTimed)
            {
                float sum = OpeningScript.TotalDurationOf(Pages);
                float scale = sum > max && sum > 0f ? max / sum : 1f;
                for (int i = 0; i < n; i++) _lengths[i] = Pages[i].duration * scale;
            }
            else
            {
                for (int i = 0; i < n; i++) _lengths[i] = n > 0 ? max / n : 0f;
            }
            for (int i = 0; i < n; i++)
            {
                _starts[i] = total;
                total += _lengths[i];
            }
            Duration = allTimed ? Mathf.Min(total, max) : max;
            if (n == 0 || Duration <= 0f) IsFinished = true;
        }

        public int PageCount => Pages.Count;

        /// <summary>지금 장면의 길이 (초).</summary>
        public float PageDuration => PageIndex >= 0 && PageIndex < PageCount ? _lengths[PageIndex] : 0f;

        /// <summary>i 번째 장면의 길이 (초).</summary>
        public float PageDurationAt(int i) => i >= 0 && i < PageCount ? _lengths[i] : 0f;

        /// <summary>지금 장면이 시작된 뒤 지난 시간 (초) — 줌·흔들림 같은 연출 진행에 쓴다.</summary>
        public float PageElapsed => PageIndex >= 0 && PageIndex < PageCount ? Mathf.Max(0f, Elapsed - _starts[PageIndex]) : 0f;

        public OpeningScript.Page CurrentPage => PageIndex >= 0 && PageIndex < PageCount ? Pages[PageIndex] : null;
        public OpeningScript.Line CurrentLine => CurrentPage?.GetLine(LineIndex);

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;
            Elapsed = Mathf.Min(Duration, Elapsed + Mathf.Max(0f, deltaTime));
            if (Elapsed >= Duration)
            {
                Finish(false);
                return;
            }
            int page = PageIndex;
            while (page < PageCount - 1 && Elapsed >= _starts[page + 1]) page++;
            if (page > PageIndex) SetPage(page);
            UpdateLine();
        }

        /// <summary>탭: 다음 대사 줄로 넘긴다. 컷의 마지막 줄이면 다음 장면, 마지막 장면이면 끝낸다.</summary>
        public void Advance()
        {
            if (IsFinished) return;
            var page = CurrentPage;
            int lines = page != null ? page.LineCount : 1;
            if (LineIndex < lines - 1)
            {
                Elapsed = Mathf.Max(Elapsed, _starts[PageIndex] + (LineIndex + 1) * (_lengths[PageIndex] / lines));
                LineIndex++;
                LineChanged?.Invoke(LineIndex);
                return;
            }
            if (PageIndex >= PageCount - 1)
            {
                Elapsed = Duration;
                Finish(false);
                return;
            }
            Elapsed = Mathf.Max(Elapsed, _starts[PageIndex + 1]);
            SetPage(PageIndex + 1);
        }

        private void UpdateLine()
        {
            var page = CurrentPage;
            if (page == null) return;
            int lines = page.LineCount;
            float len = _lengths[PageIndex];
            int line = lines > 1 && len > 0f ? Mathf.Min(lines - 1, Mathf.FloorToInt(PageElapsed / (len / lines))) : 0;
            if (line > LineIndex)
            {
                LineIndex = line;
                LineChanged?.Invoke(line);
            }
        }

        /// <summary>스킵: 즉시 끝낸다. 스킵할 수 없거나 이미 끝났으면 false.</summary>
        public bool Skip()
        {
            if (IsFinished || !Skippable) return false;
            Finish(true);
            return true;
        }

        private void SetPage(int page)
        {
            PageIndex = page;
            LineIndex = 0;
            PageChanged?.Invoke(page);
        }

        private void Finish(bool skipped)
        {
            if (IsFinished) return;
            IsFinished = true;
            WasSkipped = skipped;
            Finished?.Invoke();
        }
    }

    /// <summary>오프닝 자동 재생 판단 (순수 로직).</summary>
    public static class OpeningRules
    {
        /// <summary>
        /// 첫 실행에만 자동 재생한다: 아직 오프닝을 본 기록이 없고, 이번 시작이 첫 마을을 새로 여는 경우.
        /// (저장된 마을을 이어 하거나 로비에서 시작하는 기존 플레이어에게는 자동 재생하지 않는다.)
        /// </summary>
        public static bool ShouldAutoPlay(SaveData data, StartPlan plan)
        {
            if (data == null || data.openingSeen) return false;
            if (data.progress != null && data.progress.completedIds != null && data.progress.completedIds.Count > 0) return false;
            return plan.Location == StartLocation.Village && !plan.RestoreSavedVillage;
        }
    }
}
