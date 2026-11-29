using System;
using System.Collections.Generic;
using CatMergeTown.Save;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 재생 진행 (순수 로직 — EditMode 테스트용).
    /// 전체 길이 = GameConfig.openingMaxSec (콘텐츠 §2-5 "30초 이내"), 장면마다 같은 시간씩 나눠 자동으로 넘긴다.
    /// 화면을 탭하면 다음 장면으로 바로 넘어가고(마지막 장면이면 끝), 스킵하면 즉시 끝난다.
    /// </summary>
    public sealed class OpeningPlayer
    {
        public IReadOnlyList<OpeningScript.Page> Pages { get; }
        public float Duration { get; }
        public bool Skippable { get; }
        public float Elapsed { get; private set; }
        public int PageIndex { get; private set; }
        public bool IsFinished { get; private set; }
        public bool WasSkipped { get; private set; }

        /// <summary>장면이 바뀌었다 (인자 = 새 장면 번호).</summary>
        public event Action<int> PageChanged;

        /// <summary>끝까지 봤거나 스킵했다 (1회).</summary>
        public event Action Finished;

        public OpeningPlayer(IReadOnlyList<OpeningScript.Page> pages, float duration, bool skippable)
        {
            Pages = pages ?? Array.Empty<OpeningScript.Page>();
            Duration = Mathf.Max(0f, duration);
            Skippable = skippable;
            if (Pages.Count == 0 || Duration <= 0f) IsFinished = true;
        }

        public int PageCount => Pages.Count;
        public float PageDuration => PageCount > 0 ? Duration / PageCount : 0f;
        public OpeningScript.Page CurrentPage => PageIndex >= 0 && PageIndex < PageCount ? Pages[PageIndex] : null;

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;
            Elapsed = Mathf.Min(Duration, Elapsed + Mathf.Max(0f, deltaTime));
            if (Elapsed >= Duration)
            {
                Finish(false);
                return;
            }
            int page = Mathf.Min(PageCount - 1, Mathf.FloorToInt(Elapsed / PageDuration));
            if (page > PageIndex) SetPage(page);
        }

        /// <summary>탭: 다음 장면으로 넘긴다. 마지막 장면이면 끝낸다.</summary>
        public void Advance()
        {
            if (IsFinished) return;
            if (PageIndex >= PageCount - 1)
            {
                Elapsed = Duration;
                Finish(false);
                return;
            }
            Elapsed = Mathf.Max(Elapsed, (PageIndex + 1) * PageDuration);
            SetPage(PageIndex + 1);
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
