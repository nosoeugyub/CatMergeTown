using System.Collections.Generic;
using CatMergeTown.Dialogue;
using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Startup;
using CatMergeTown.Tutorial;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-099: 새 첫 실행 흐름 통합 확인 (first_flow_island_home.md §1).
    /// 새 저장 데이터 → 로딩 화면 '화면을 터치하여 시작' → 인트로 → 섬 홈(첫 마을 무너진 집터) → [머지] → 마을 1 보드 튜토리얼 1단계.
    /// 실제 LobbyLayout.asset(섬 홈 = pinsEnterVillage false, 복구 퀘스트 있음)의 복사본으로 메인 씬 구성을 흉내 낸다.
    /// 플레이 중 LobbyScreenView.Attach 가 붙이는 순서(퀘스트 층 → 섬 홈 튜토리얼)를 테스트가 직접 따른다.
    /// </summary>
    public partial class OpeningBoardHandoffTests
    {
        private const string ShippedLobbyLayoutPath = "Assets/CatMergeTown/Data/LobbyLayout.asset";

        // 화면 순서 기록 이름
        private const string ScreenLoadingTouch = "로딩/터치 시작";
        private const string ScreenOpening = "인트로";
        private const string ScreenIslandHome = "섬 홈(첫 마을 집터)";
        private const string ScreenMerge = "[머지]";
        private const string ScreenBoardTutorial = "마을 1 보드 튜토리얼";

        private sealed class FirstFlowRig
        {
            public Session S;
            public LobbyQuestLayer Quest;
            public IslandHomeTutorialView Island;
            public LobbyLayout Layout;
            public readonly List<string> Screens = new List<string>();

            public void Record(string screen)
            {
                if (Screens.Count == 0 || Screens[Screens.Count - 1] != screen) Screens.Add(screen);
            }
        }

        private static StartupSequenceResult LoadingSuccess() => new StartupSequence().RunImmediate();

        /// <summary>실제 섬 홈 배치(복사본 — 에셋을 바꾸지 않는다).</summary>
        private LobbyLayout ShippedLayoutCopy()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<LobbyLayout>(ShippedLobbyLayoutPath);
            Assert.IsNotNull(shipped, "LobbyLayout.asset");
            Assert.IsFalse(shipped.pinsEnterVillage, "섬 홈: 핀이 아니라 [머지] 로 들어간다");
            Assert.IsNotNull(shipped.GetHome(Village1), "첫 마을 복구 퀘스트(집터)가 있다");
            var copy = Object.Instantiate(shipped);
            _cleanup.Add(copy);
            return copy;
        }

        /// <summary>
        /// 로딩 씬 터치 → 메인 씬 실행. 섬 홈 층(퀘스트·섬 홈 튜토리얼)을 플레이 중 Attach 와 같은 순서로 붙인다.
        /// </summary>
        private FirstFlowRig LaunchFirstFlow(ISaveStorage storage)
        {
            var rig = new FirstFlowRig();

            // 1) 로딩 씬: 검증 끝 → '화면을 터치하여 시작' → 터치 1번 (메인 씬에 "이미 터치함" 전달)
            var loading = new LoadingFlow();
            loading.CompleteVerification(LoadingSuccess());
            Assert.IsTrue(loading.ShowsTouchPrompt, "로딩이 끝나면 '화면을 터치하여 시작'");
            Assert.IsTrue(loading.Touch(), "터치 → 메인 씬으로");
            StartTouchHandoff.MarkTouched();
            rig.Record(ScreenLoadingTouch);

            // 2) 메인 씬 (주민 대사 창 포함 — 메인 씬처럼 마을 시작 때 주문 1 요청 대사가 열린다)
            var s = Launch(storage, NewScript(LoadShippedBackgrounds()), false, true);
            rig.S = s;
            rig.Layout = ShippedLayoutCopy();
            s.Lobby.Layout = rig.Layout;
            var title = AttachLaunchTitle(s);
            Assert.IsFalse(title.IsShown, "로딩 화면에서 이미 터치 → 메인 씬 타이틀을 다시 띄우지 않는다");

            rig.Quest = s.Lobby.gameObject.AddComponent<LobbyQuestLayer>();
            rig.Quest.Init(s.Lobby);
            rig.Island = s.Lobby.gameObject.AddComponent<IslandHomeTutorialView>();
            rig.Island.Guide = s.Guide;
            rig.Island.CoverHold = () => s.Opening.IsPlaying; // 플레이 중에는 Init 이 씬의 OpeningView 로 연결한다
            rig.Island.Init(s.Lobby);

            s.Lobby.Shown += () => rig.Record(ScreenIslandHome);
            s.Lobby.MergeRequested += _ => rig.Record(ScreenMerge);
            return rig;
        }

        /// <summary>인트로·섬 홈·보드 안내를 같은 시간으로 흘린다 (씬의 Update 대신).</summary>
        private static void TickAll(FirstFlowRig rig, float dt)
        {
            if (rig.S.Opening.IsPlaying) rig.S.Opening.Tick(dt);
            rig.Island.Tick(dt);
            if (rig.S.Dialogue != null) rig.S.Dialogue.Tick(dt);
            rig.S.Guide.Tick(dt);
        }

        /// <summary>주민 대사를 끝까지: 줄마다 다 보일 때까지 기다렸다가 터치 (T-098). 읽은 줄 수.</summary>
        private static int ReadNpcDialogue(FirstFlowRig rig)
        {
            var d = rig.S.Dialogue;
            int lines = 0, guard = 0;
            while (d.IsShowing && guard++ < 20)
            {
                int wait = 0;
                while (!d.IsLineComplete && wait++ < 200) TickAll(rig, 0.1f);
                Assert.IsTrue(d.IsLineComplete, "대사가 시간이 지나면 다 보인다");
                Assert.IsFalse(rig.S.Guide.IsOverlayVisible, "대사가 떠 있는 동안 보드 튜토리얼 안내는 기다린다");
                Assert.AreEqual(DialogueTapResult.Advance, d.Tap(), "다 보인 뒤 터치 = 다음 줄");
                lines++;
            }
            Assert.IsFalse(d.IsShowing, "대사가 닫힌다");
            return lines;
        }

        /// <summary>대사 한 줄씩: 다 보일 때까지 기다렸다가 터치 → 다음 줄. 마지막 줄 다음 = [머지] 안내.</summary>
        private static void ReadIslandDialogue(FirstFlowRig rig)
        {
            int guard = 0;
            while (rig.Island.Step == IslandHomeStep.Dialogue && guard++ < 40)
            {
                int wait = 0;
                while (!rig.Island.IsTextComplete && wait++ < 200) TickAll(rig, 0.1f);
                Assert.IsTrue(rig.Island.IsTextComplete, "대사가 시간이 지나면 다 보인다");
                Assert.AreEqual(IslandHomeStep.Dialogue, rig.Island.Step, "시간으로는 넘어가지 않는다 (터치로만, T-098)");
                Assert.AreEqual(DialogueTapResult.Advance, rig.Island.Tap(), "다 보인 뒤 터치 = 다음 줄");
            }
            Assert.AreEqual(IslandHomeStep.PressMerge, rig.Island.Step, "대사 뒤 [머지] 안내");
        }

        /// <summary>[머지] → 보드 등장 → 마을 1 보드 튜토리얼 1단계까지.</summary>
        private static void PressMergeAndWaitBoardTutorial(FirstFlowRig rig)
        {
            var s = rig.S;
            Assert.IsTrue(rig.Island.IsFingerVisible, "손가락이 [머지] 를 가리킨다");
            Assert.IsTrue(rig.Island.IsMergeButtonRaised, "[머지] 만 덮개 위");
            Assert.IsFalse(s.Lobby.TapPin(Village1), "다른 입력(핀)은 막힌다");
            s.Lobby.MergeButton.onClick.Invoke();

            Assert.IsFalse(s.Lobby.IsShown, "[머지] → 섬 홈 닫힘");
            Assert.AreEqual(Village1, s.View.VillageId, "마을 1 보드");
            Assert.AreEqual(IslandHomeStep.BoardAppearing, rig.Island.Step, "보드 등장 연출");
            s.Guide.Tick(0f);
            Assert.IsFalse(s.Guide.IsOverlayVisible, "보드 등장 중에는 보드 튜토리얼 안내를 잡아 둔다");

            int guard = 0;
            while (rig.Island.Step == IslandHomeStep.BoardAppearing && guard++ < 100) TickAll(rig, 0.1f);
            TickAll(rig, 0f);
            Assert.AreEqual(IslandHomeStep.Done, rig.Island.Step, "보드 등장 끝 = 섬 홈 안내 끝");

            // T-099 수정: 인트로 중 뒤에서 열린 주문 1 요청 대사는 섬 홈 동안 잡혀 있다가 보드 등장 뒤 처음부터 나온다.
            // 터치로 넘기면 바로 마을 1 튜토리얼 1단계가 이어진다 (예전에는 다 출력된 대사가 남아 안내가 끝내 뜨지 않았다).
            if (s.Dialogue != null && s.Dialogue.IsShowing)
            {
                Assert.IsFalse(s.Dialogue.IsHeld, "보드 등장 뒤 대사 잡기가 풀린다");
                Assert.IsFalse(s.Dialogue.IsLineComplete, "요청 대사를 처음부터 한 글자씩 (섬 홈 아래에서 다 출력된 채가 아니다)");
                Assert.IsFalse(s.Guide.IsOverlayVisible, "요청 대사가 먼저");
                Assert.Greater(ReadNpcDialogue(rig), 0);
                TickAll(rig, 0f);
            }
            Assert.IsNotNull(s.Guide.Flow);
            Assert.IsTrue(s.Guide.Flow.IsActive, "마을 1 튜토리얼 진행 중");
            Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, "마을 1 튜토리얼 1단계");
            Assert.IsTrue(s.Guide.IsOverlayVisible, "1단계 안내가 보인다");
            Assert.AreEqual(s.Guide.Script.orderIntroText, s.Guide.ShownText);
            rig.Record(ScreenBoardTutorial);
        }

        private void AssertIslandHomeStartsAtFirstVillage(FirstFlowRig rig)
        {
            var s = rig.S;
            Assert.IsTrue(s.Lobby.IsShown, "섬 홈");
            Assert.AreEqual(Village1, s.Lobby.CurrentVillageId, "지금 마을 = 마을 1");
            Assert.IsTrue(rig.Layout.TryGetPosition(Village1, out var pin1));
            Assert.Less(Vector2.Distance(pin1, s.Lobby.CameraPosition), 1e-4f, "카메라가 첫 마을(무너진 집터)을 비춘다");
            Assert.AreEqual(IslandHomeStep.Dialogue, rig.Island.Step, "섬 홈 대사 단계");
            Assert.IsTrue(rig.Island.IsPinpointVisible, "첫 번째 핀포인트");
            Assert.Less(Vector2.Distance(pin1, rig.Island.PinpointMapPosition), 1e-4f, "핀포인트 = 첫 마을");
            Assert.IsNotNull(s.Lobby.MergeButton, "오른쪽 아래 [머지]");
            Assert.IsFalse(s.Lobby.MergeButton.interactable, "대사 중에는 [머지] 도 막힌다");
            Assert.IsFalse(rig.Quest.AnyQuestInteractable, "퀘스트 말풍선 막힘");
        }

        private static readonly string[] ExpectedFirstFlow =
        {
            ScreenLoadingTouch, ScreenOpening, ScreenIslandHome, ScreenMerge, ScreenBoardTutorial,
        };

        // ───────── 새 저장 데이터: 끝까지 보기 ─────────

        [Test]
        public void FirstFlow_NewSave_LoadingTouch_Intro_IslandHome_Merge_Village1Tutorial()
        {
            StartTouchHandoff.Reset();
            try
            {
                var rig = LaunchFirstFlow(new MemorySaveStorage());
                var s = rig.S;
                Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow(), "새 저장 → 인트로");
                Assert.IsTrue(s.Opening.IsPlaying);
                rig.Record(ScreenOpening);
                Assert.IsFalse(s.Lobby.IsShown);

                // 인트로 재생: 컷 5 가 드러나기 시작하면 섬 홈이 아래에 열린다. 인트로가 끝날 때까지 섬 홈 대사는 기다린다.
                bool sawCovered = false;
                float t = 0f;
                while (s.Opening.IsPlaying && t < 60f)
                {
                    TickAll(rig, 0.1f);
                    t += 0.1f;
                    if (s.Opening.IsPlaying && s.Lobby.IsShown)
                    {
                        sawCovered = true;
                        Assert.IsTrue(rig.Island.IsCovered);
                        Assert.IsFalse(rig.Island.IsTextComplete, "인트로가 덮고 있는 동안 섬 홈 대사를 흘려보내지 않는다");
                        Assert.AreEqual(DialogueTapResult.None, rig.Island.Tap(), "인트로가 덮고 있는 동안 대사 터치 없음");
                    }
                }
                Assert.IsFalse(s.Opening.IsPlaying, "인트로가 스스로 끝난다");
                Assert.IsTrue(sawCovered, "컷 5 드러남 동안 섬 홈이 아래에 열린다 (로비 전환 연출)");
                Assert.AreEqual(OpeningExitScreen.Lobby, s.Opening.ExitScreen, "인트로 → 섬 홈");
                Assert.IsTrue(s.Boot.Save.Data.openingSeen);

                AssertIslandHomeStartsAtFirstVillage(rig);
                Assert.AreEqual(rig.Island.Script.islandLines[0].text, rig.Island.ShownText, "첫 줄부터");
                Assert.IsFalse(rig.Island.IsTextComplete, "인트로가 끝난 뒤 첫 줄을 처음부터 한 글자씩");
                s.Guide.Tick(0.1f);
                Assert.IsFalse(s.Guide.IsOverlayVisible, "섬 홈이 떠 있는 동안 보드 튜토리얼 안내는 숨는다");

                ReadIslandDialogue(rig);
                PressMergeAndWaitBoardTutorial(rig);

                CollectionAssert.AreEqual(ExpectedFirstFlow, rig.Screens,
                    "화면 순서: " + string.Join(" → ", rig.Screens));
                Quit(s);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }

        // ───────── 주문 1 요청 대사가 보드 튜토리얼 안내를 막지 않는다 (자동 플레이 N-8·N-9 실패 재현) ─────────

        [Test]
        public void FirstFlow_OrderRequestDialogueOpenedDuringIntro_IsHeldOnIslandHome_ThenBoardTutorialFollows()
        {
            StartTouchHandoff.Reset();
            try
            {
                var rig = LaunchFirstFlow(new MemorySaveStorage());
                var s = rig.S;
                Assert.AreSame(s.Dialogue, rig.Island.Dialogue, "섬 홈 튜토리얼이 보드 대사 창을 잡는다 (Init 이 로비의 보드 화면에서 찾음)");
                Assert.IsTrue(s.Dialogue.IsShowing, "새 저장: 마을 1 보드가 뒤에서 시작해 주문 1 요청 대사가 먼저 열린다");

                Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow());
                // 인트로를 끝까지 (대사는 그동안 뒤에서 다 출력된다)
                float t = 0f;
                while (s.Opening.IsPlaying && t < 60f)
                {
                    TickAll(rig, 0.1f);
                    t += 0.1f;
                }
                Assert.IsFalse(s.Opening.IsPlaying);
                Assert.IsTrue(s.Lobby.IsShown, "섬 홈");

                // 섬 홈 동안: 대사 창은 잡혀서 숨는다 (줄은 남는다)
                TickAll(rig, 0.1f);
                Assert.IsTrue(s.Dialogue.IsShowing, "요청 대사는 버리지 않는다");
                Assert.IsTrue(s.Dialogue.IsHeld, "섬 홈이 떠 있는 동안 대사 창을 잡아 둔다");
                var panel = s.Dialogue.transform.Find("DialoguePanel");
                Assert.IsNotNull(panel);
                Assert.IsFalse(panel.gameObject.activeSelf, "섬 홈 아래에 대사 창이 깔려 있지 않다");
                Assert.AreEqual(DialogueTapResult.None, s.Dialogue.Tap(), "잡혀 있는 동안 대사 터치 없음");

                ReadIslandDialogue(rig);
                Assert.IsTrue(s.Dialogue.IsHeld, "[머지] 안내 중에도 잡혀 있다");
                s.Lobby.MergeButton.onClick.Invoke();
                TickAll(rig, 0f);
                Assert.AreEqual(IslandHomeStep.BoardAppearing, rig.Island.Step);
                Assert.IsTrue(s.Dialogue.IsHeld, "보드 등장 중에도 잡혀 있다");
                Assert.IsFalse(panel.gameObject.activeSelf);

                int guard = 0;
                while (rig.Island.Step == IslandHomeStep.BoardAppearing && guard++ < 100) TickAll(rig, 0.1f);
                TickAll(rig, 0f);
                Assert.AreEqual(IslandHomeStep.Done, rig.Island.Step);
                Assert.IsFalse(s.Dialogue.IsHeld, "보드 등장 끝 → 대사 잡기 풀림");
                Assert.IsTrue(panel.gameObject.activeSelf, "요청 대사가 보드 위에 나온다");
                Assert.IsFalse(s.Dialogue.IsLineComplete, "처음부터 한 글자씩 다시");
                Assert.IsFalse(s.Guide.IsOverlayVisible, "요청 대사가 먼저, 안내는 그 뒤");

                ReadNpcDialogue(rig);
                TickAll(rig, 0f);
                Assert.IsTrue(s.Guide.Flow.IsActive);
                Assert.AreEqual(TutorialStep.OrderIntro, s.Guide.Flow.Step, "마을 1 튜토리얼 1단계");
                Assert.IsTrue(s.Guide.IsOverlayVisible, "요청 대사를 넘기면 바로 1단계 안내가 뜬다");
                Assert.AreEqual(s.Guide.Script.orderIntroText, s.Guide.ShownText);
                Assert.IsFalse(s.Guide.IsTextComplete, "안내도 처음부터 한 글자씩");
                Quit(s);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }

        // ───────── 새 저장 데이터: 인트로 SKIP ─────────

        [Test]
        public void FirstFlow_NewSave_SkipIntro_SameOrder()
        {
            StartTouchHandoff.Reset();
            try
            {
                var rig = LaunchFirstFlow(new MemorySaveStorage());
                var s = rig.S;
                Assert.AreEqual(StartFlowScreen.Opening, s.Opening.RunStartFlow());
                rig.Record(ScreenOpening);
                TickAll(rig, 1f);
                Assert.IsTrue(s.Opening.Skip(), "SKIP (0초부터 보인다, T-085)");
                Assert.IsFalse(s.Opening.IsPlaying);
                Assert.IsFalse(rig.Island.IsCovered);

                AssertIslandHomeStartsAtFirstVillage(rig);
                ReadIslandDialogue(rig);
                PressMergeAndWaitBoardTutorial(rig);

                CollectionAssert.AreEqual(ExpectedFirstFlow, rig.Screens, "화면 순서: " + string.Join(" → ", rig.Screens));
                Quit(s);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }

        // ───────── 섬 홈 안내 도중 종료 → 다시 실행 ─────────

        [Test]
        public void FirstFlow_QuitDuringIslandGuide_Relaunch_LoadingTouch_IslandHome_Merge_Village1Tutorial()
        {
            StartTouchHandoff.Reset();
            try
            {
                var storage = new MemorySaveStorage();
                var first = LaunchFirstFlow(storage);
                Assert.AreEqual(StartFlowScreen.Opening, first.S.Opening.RunStartFlow());
                Assert.IsTrue(first.S.Opening.Skip());
                ReadIslandDialogue(first); // [머지] 안내에서 앱 종료
                Quit(first.S);
                StartTouchHandoff.Reset();

                var rig = LaunchFirstFlow(storage);
                var s = rig.S;
                Assert.AreEqual(StartFlowScreen.Lobby, s.Opening.RunStartFlow(), "인트로는 이미 봤다 → 바로 섬 홈");
                Assert.IsFalse(s.Opening.IsShown);
                AssertIslandHomeStartsAtFirstVillage(rig);
                Assert.AreEqual(rig.Island.Script.islandLines[0].text, rig.Island.ShownText, "섬 홈 안내는 첫 줄부터 다시");
                ReadIslandDialogue(rig);
                PressMergeAndWaitBoardTutorial(rig);

                CollectionAssert.AreEqual(
                    new[] { ScreenLoadingTouch, ScreenIslandHome, ScreenMerge, ScreenBoardTutorial }, rig.Screens,
                    "화면 순서: " + string.Join(" → ", rig.Screens));
                Quit(s);
            }
            finally
            {
                StartTouchHandoff.Reset();
            }
        }
    }
}
