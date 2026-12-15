using System;

namespace CatMergeTown.Tutorial
{
    /// <summary>섬 홈 튜토리얼 단계 (T-097). 값은 저장 파일에 그대로 기록된다 — 순서를 바꾸지 말 것.</summary>
    public enum IslandHomeStep
    {
        /// <summary>시작 전 (저장 기본값).</summary>
        NotStarted = 0,

        /// <summary>1. 카메라가 첫 마을 집터를 비추고 핀포인트 강조 + 짧은 대사 (터치로 넘김).</summary>
        Dialogue = 1,

        /// <summary>2. 화면이 어두워지고 손가락이 오른쪽 아래 [머지] 만 가리킨다. 다른 입력은 막는다.</summary>
        PressMerge = 2,

        /// <summary>3. [머지] 를 눌렀다 → 보드 등장 연출 중. 끝나면 마을 1 튜토리얼 첫 단계.</summary>
        BoardAppearing = 3,

        /// <summary>끝 (다시 나오지 않는다).</summary>
        Done = 100,
    }

    /// <summary>
    /// 섬 홈 튜토리얼 진행 (T-097, first_flow_island_home.md §1 2~5). 화면과 분리된 순수 로직.
    /// - 시작 조건: 섬 홈 튜토리얼을 마치지 않았고, 지금 마을이 튜토리얼 마을(마을 1)이고,
    ///   마을 1 튜토리얼이 아직 첫 단계(주문 소개) 이전이다. 이미 보드 튜토리얼을 진행한 저장본이면 바로 끝으로 기록한다.
    /// - 대사(TutorialScript.islandLines) 를 터치로 넘김 → [머지] 안내 → [머지] → 보드 등장 → 끝.
    /// - 대사·[머지] 안내 중에 앱을 끄면 다음에 섬 홈을 열 때 처음부터 다시 안내한다. 보드 등장 중에 끄면 끝으로 본다.
    /// </summary>
    public sealed class IslandHomeTutorial
    {
        private readonly TutorialScript _script;
        private readonly ITutorialProgressStore _store;
        private readonly ITutorialProgressStore _boardStore;

        public IslandHomeTutorial(TutorialScript script, ITutorialProgressStore store, ITutorialProgressStore boardStore)
        {
            _script = script != null ? script : TutorialScript.DefaultInstance;
            _store = store ?? new MemoryTutorialProgressStore();
            _boardStore = boardStore;
            Step = Normalize(_store.LoadStep());
        }

        public TutorialScript Script => _script;

        public IslandHomeStep Step { get; private set; }

        /// <summary>대사 단계에서 지금 줄 번호 (0부터).</summary>
        public int LineIndex { get; private set; }

        public bool IsFinished => Step == IslandHomeStep.Done;

        /// <summary>안내 중 (대사·[머지] 안내·보드 등장).</summary>
        public bool IsRunning => Step == IslandHomeStep.Dialogue || Step == IslandHomeStep.PressMerge || Step == IslandHomeStep.BoardAppearing;

        /// <summary>섬 홈의 지도 끌기·퀘스트·핀 입력을 막는다 (대사·[머지] 안내).</summary>
        public bool LocksIslandInput => Step == IslandHomeStep.Dialogue || Step == IslandHomeStep.PressMerge;

        /// <summary>[머지] 버튼을 막는다 (대사 중에는 대사를 먼저 넘긴다).</summary>
        public bool LocksMerge => Step == IslandHomeStep.Dialogue;

        /// <summary>마을 1 보드 튜토리얼 안내를 잡아 둔다 (섬 홈 안내·보드 등장이 끝날 때까지).</summary>
        public bool HoldsBoardTutorial => IsRunning;

        public event Action<IslandHomeStep> StepChanged;

        private static IslandHomeStep Normalize(int raw)
        {
            switch (raw)
            {
                case (int)IslandHomeStep.Done:
                case (int)IslandHomeStep.BoardAppearing: // 보드 등장 중에 껐다 → 보드는 이미 열었다
                    return IslandHomeStep.Done;
                default:
                    return IslandHomeStep.NotStarted; // 대사·[머지] 안내 중에 껐다 → 처음부터
            }
        }

        /// <summary>보드 튜토리얼이 이미 첫 단계를 넘겼다 (기존 저장본) → 섬 홈 안내는 필요 없다.</summary>
        private bool BoardTutorialProgressed()
        {
            if (_boardStore == null) return false;
            int b = _boardStore.LoadStep();
            return b > (int)TutorialStep.OrderIntro;
        }

        /// <summary>섬 홈을 열었다. 안내가 필요하면 대사 단계를 시작하고 true. 이미 안내 중이면 그대로 true.</summary>
        public bool TryBegin(string currentVillageId)
        {
            if (IsRunning) return true;
            if (IsFinished) return false;
            if (BoardTutorialProgressed())
            {
                SetStep(IslandHomeStep.Done);
                return false;
            }
            if (string.IsNullOrEmpty(currentVillageId) || currentVillageId != _script.villageId) return false;
            LineIndex = 0;
            SetStep(_script.IslandLineCount > 0 ? IslandHomeStep.Dialogue : IslandHomeStep.PressMerge);
            return true;
        }

        /// <summary>지금 대사 줄 (대사 단계가 아니면 [머지] 안내 줄, 그 밖에는 null).</summary>
        public TutorialScript.IslandLine CurrentLine
        {
            get
            {
                if (Step == IslandHomeStep.Dialogue) return _script.GetIslandLine(LineIndex);
                if (Step == IslandHomeStep.PressMerge) return _script.IslandMergeLine;
                return null;
            }
        }

        /// <summary>대사 한 줄을 넘긴다 (다 보인 뒤 터치). 마지막 줄 다음은 [머지] 안내.</summary>
        public bool AdvanceLine()
        {
            if (Step != IslandHomeStep.Dialogue) return false;
            LineIndex++;
            if (LineIndex >= _script.IslandLineCount) SetStep(IslandHomeStep.PressMerge);
            else StepChanged?.Invoke(Step);
            return true;
        }

        /// <summary>[머지] 를 눌러 보드가 열렸다 → 보드 등장 연출 단계.</summary>
        public bool MergePressed()
        {
            if (Step != IslandHomeStep.PressMerge) return false;
            SetStep(IslandHomeStep.BoardAppearing);
            return true;
        }

        /// <summary>보드 등장 연출이 끝났다 → 섬 홈 안내 끝 (마을 1 튜토리얼 첫 단계가 이어진다).</summary>
        public bool BoardAppeared()
        {
            if (Step != IslandHomeStep.BoardAppearing) return false;
            SetStep(IslandHomeStep.Done);
            return true;
        }

        private void SetStep(IslandHomeStep step)
        {
            if (Step == step) return;
            Step = step;
            _store.SaveStep((int)step);
            Telemetry.GameEvents.Log("home_tutorial_step", ("step", step.ToString()));
            StepChanged?.Invoke(step);
        }
    }
}
