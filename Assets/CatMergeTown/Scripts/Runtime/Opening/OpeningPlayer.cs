using System;
using System.Collections.Generic;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using UnityEngine;

namespace CatMergeTown.Opening
{
    /// <summary>
    /// 오프닝 재생 진행 (순수 로직 — EditMode 테스트용).
    /// 컷 길이·대사 줄·줌·흔들림·전환은 OpeningTimeline 이 시간으로 계산한다 (T-082). 이 클래스는 흐른 시간을 쌓고
    /// 컷·줄이 바뀔 때 이벤트를 보낸다. 길이 합이 maxDuration(GameConfig.openingMaxSec, 콘텐츠 §2-5 "30초 이내")을 넘으면 비율대로 줄인다.
    /// Advance(탭)는 다음 대사 줄(없으면 다음 장면)로 바로 넘긴다(마지막이면 끝). 화면에서 탭을 받을지는 OpeningScript.Playback.tapAdvances.
    /// 스킵하면 즉시 끝난다.
    /// T-083: IsRaining = 지금 컷이 rain 인가. 컷의 번개 시각(lightningTimes)을 지나면 Lightning 이벤트(천둥 자리)를 1번씩 낸다.
    /// </summary>
    public sealed class OpeningPlayer
    {
        public OpeningTimeline Timeline { get; }
        public IReadOnlyList<OpeningScript.Page> Pages => Timeline.Pages;
        public float Duration => Timeline.Duration;
        public bool Skippable { get; }
        public float Elapsed { get; private set; }
        public int PageIndex { get; private set; }
        public int LineIndex { get; private set; }
        public bool IsFinished { get; private set; }
        public bool WasSkipped { get; private set; }

        /// <summary>장면이 바뀌었다 (인자 = 새 장면 번호).</summary>
        public event Action<int> PageChanged;

        /// <summary>같은 장면 안에서 대사 줄이 바뀌었다 (인자 = 새 줄 번호).</summary>
        public event Action<int> LineChanged;

        /// <summary>끝까지 봤거나 스킵했다 (1회).</summary>
        public event Action Finished;

        /// <summary>번개가 번쩍였다 (T-083, 인자 = 컷 번호). 천둥 효과음을 내는 자리.</summary>
        public event Action<int> Lightning;

        /// <summary>지금까지 번쩍인 번개 수 (테스트용).</summary>
        public int LightningCount { get; private set; }

        /// <summary>비 표시가 켜져 있다 (T-083): 지금 컷이 rain 이고 아직 끝나지 않았다.</summary>
        public bool IsRaining => !IsFinished && CurrentPage != null && CurrentPage.rain;

        // 지금 컷에서 번개를 확인한 마지막 시각 (컷 시작 뒤 초). 이 시각 뒤의 번개만 낸다.
        private float _lightningCheckedLocal = -1f;

        public OpeningPlayer(IReadOnlyList<OpeningScript.Page> pages, float maxDuration, bool skippable,
            OpeningScript.Playback settings = null)
        {
            Timeline = new OpeningTimeline(pages, maxDuration, settings);
            Skippable = skippable;
            if (Timeline.IsFinishedAt(0f)) IsFinished = true;
        }

        public int PageCount => Pages.Count;

        /// <summary>지금 장면의 길이 (초).</summary>
        public float PageDuration => Timeline.LengthOf(PageIndex);

        /// <summary>i 번째 장면의 길이 (초).</summary>
        public float PageDurationAt(int i) => Timeline.LengthOf(i);

        /// <summary>지금 장면이 시작된 뒤 지난 시간 (초).</summary>
        public float PageElapsed => PageIndex >= 0 && PageIndex < PageCount ? Mathf.Max(0f, Elapsed - Timeline.StartOf(PageIndex)) : 0f;

        public OpeningScript.Page CurrentPage => PageIndex >= 0 && PageIndex < PageCount ? Pages[PageIndex] : null;
        public OpeningScript.Line CurrentLine => CurrentPage?.GetLine(LineIndex);

        /// <summary>지금 순간의 화면 상태 (줌·흔들림·전환 알파).</summary>
        public OpeningFrame Frame => Timeline.Evaluate(Elapsed);

        public void Tick(float deltaTime)
        {
            if (IsFinished) return;
            Elapsed = Mathf.Min(Duration, Elapsed + Mathf.Max(0f, deltaTime));
            if (Timeline.IsFinishedAt(Elapsed))
            {
                Finish(false);
                return;
            }
            int page = Timeline.CutIndexAt(Elapsed);
            if (page > PageIndex) SetPage(page);
            int line = Timeline.LineIndexAt(PageIndex, PageElapsed);
            if (line > LineIndex)
            {
                LineIndex = line;
                LineChanged?.Invoke(line);
            }
            FireLightning();
        }

        /// <summary>지난 확인 시각 뒤 ~ 지금 사이에 든 번개를 낸다.</summary>
        private void FireLightning()
        {
            if (IsFinished || CurrentPage == null || !CurrentPage.HasLightning) return;
            float local = PageElapsed;
            foreach (var s in Timeline.LightningTimesOf(PageIndex))
            {
                if (s <= _lightningCheckedLocal || s > local) continue;
                LightningCount++;
                Lightning?.Invoke(PageIndex);
            }
            _lightningCheckedLocal = local;
        }

        /// <summary>탭: 다음 대사 줄로 넘긴다. 컷의 마지막 줄이면 다음 장면, 마지막 장면이면 끝낸다.</summary>
        public void Advance()
        {
            if (IsFinished) return;
            var page = CurrentPage;
            int lines = page != null ? page.LineCount : 1;
            if (LineIndex < lines - 1)
            {
                LineIndex++;
                Elapsed = Mathf.Max(Elapsed, Timeline.LineStart(PageIndex, LineIndex));
                _lightningCheckedLocal = PageElapsed; // 탭으로 건너뛴 번개는 내지 않는다
                LineChanged?.Invoke(LineIndex);
                return;
            }
            if (PageIndex >= PageCount - 1)
            {
                Elapsed = Duration;
                Finish(false);
                return;
            }
            Elapsed = Mathf.Max(Elapsed, Timeline.StartOf(PageIndex + 1));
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
            LineIndex = 0;
            _lightningCheckedLocal = -1f;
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

    /// <summary>오프닝이 끝난 뒤 보이는 화면 (T-084, 화면 흐름 상태 값).</summary>
    public enum OpeningExitScreen
    {
        /// <summary>아직 끝나지 않았거나 재생하지 않았다.</summary>
        None = 0,

        /// <summary>튜토리얼 마을(마을 1) 머지 보드 + 튜토리얼 진행 중 (첫 실행의 기대 값).</summary>
        VillageBoardTutorial = 1,

        /// <summary>마을 머지 보드 (튜토리얼 없음).</summary>
        VillageBoard = 2,

        /// <summary>로비.</summary>
        Lobby = 3,
    }

    /// <summary>오프닝 자동 재생 판단 (순수 로직).</summary>
    public static class OpeningRules
    {
        /// <summary>
        /// 오프닝이 끝난 순간 화면 상태로 다음 화면을 정한다 (T-084).
        /// 로비가 떠 있으면 Lobby, 보드에 마을이 없으면 None,
        /// 보드 마을이 튜토리얼 마을이고 튜토리얼이 진행 중(1단계~증강 안내)이면 VillageBoardTutorial, 그 밖에는 VillageBoard.
        /// </summary>
        public static OpeningExitScreen ExitScreen(bool lobbyShown, string boardVillageId, bool boardReady,
            string tutorialVillageId, TutorialStep tutorialStep)
        {
            if (lobbyShown) return OpeningExitScreen.Lobby;
            if (!boardReady || string.IsNullOrEmpty(boardVillageId)) return OpeningExitScreen.None;
            bool tutorialRunning = tutorialStep >= TutorialStep.OrderIntro && tutorialStep <= TutorialStep.AugmentIntro;
            return boardVillageId == tutorialVillageId && tutorialRunning
                ? OpeningExitScreen.VillageBoardTutorial
                : OpeningExitScreen.VillageBoard;
        }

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
