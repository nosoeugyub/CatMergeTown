using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Editor;
using CatMergeTown.Hud;
using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Startup;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-094 완료 기준: 로딩 화면 위 "화면을 터치하여 시작".
    /// - 로딩(검증) 중에는 문구 숨김 → 로딩이 끝나면 보임 (자동 진입 없음, T-087 autoEnterAfterVerify 제거)
    /// - 터치 대기 중에는 메인 씬(머지 보드 BoardScreen 루트)을 불러오지 않는다
    /// - 터치 1번 → 메인 씬 전환 1번 + "이미 터치함" 전달 → 메인 씬 타이틀은 다시 뜨지 않는다
    /// (메인 씬에서 첫 실행 → 오프닝 / 이후 → 저장 위치 분기는 OpeningBoardHandoffTests.LoadingTouch.cs 가 확인한다.)
    /// </summary>
    public class LoadingTouchToStartTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => StartTouchHandoff.Reset();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            StartTouchHandoff.Reset();
        }

        private sealed class FixedStep : SyncStartupStep
        {
            public override string Name => "테스트 단계";
            protected override StartupStepResult Execute() => StartupStepResult.Success();
        }

        private static StartupSequenceResult Success() => new StartupSequence().Add(new FixedStep()).RunImmediate();

        // ───────── 상태 머신 (순수 로직) ─────────

        [Test]
        public void Flow_LoadingThenWaitingThenEntering_PromptOnlyWhileWaiting()
        {
            var flow = new LoadingFlow();
            var states = new List<LoadingFlowState>();
            flow.StateChanged += states.Add;

            Assert.AreEqual(LoadingFlowState.Verifying, flow.State, "로딩 중");
            Assert.IsFalse(flow.ShowsTouchPrompt, "로딩 중 문구 숨김");

            flow.CompleteVerification(Success());
            Assert.AreEqual(LoadingFlowState.WaitingForTouch, flow.State, "로딩 끝 → 터치 대기 (자동 진입 없음)");
            Assert.IsTrue(flow.ShowsTouchPrompt, "터치 대기 중 문구 보임");
            Assert.AreEqual(0, flow.EnterRequestCount, "터치 전에는 진입 요청 없음");

            Assert.IsTrue(flow.Touch());
            Assert.IsFalse(flow.Touch());
            Assert.AreEqual(LoadingFlowState.Entering, flow.State);
            Assert.IsFalse(flow.ShowsTouchPrompt);
            CollectionAssert.AreEqual(new[] { LoadingFlowState.WaitingForTouch, LoadingFlowState.Entering }, states);
        }

        // ───────── 조립한 로딩 화면 + 컨트롤러 ─────────

        [Test]
        public void LoadingScene_PromptHiddenWhileLoading_ShownWhenDone()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                view.SetProgress(0.4f);
                Assert.AreEqual(LoadingFlowState.Verifying, controller.Flow.State);
                Assert.IsFalse(view.IsTouchPromptShown, "로딩 진행 중에는 '터치하여 시작' 숨김");
                Assert.IsTrue(view.IsProgressBarShown, "로딩 진행 중에는 진행 바 보임");

                controller.OnVerificationFinished(Success());
                Assert.AreEqual(LoadingFlowState.WaitingForTouch, controller.Flow.State, "로딩이 끝나도 자동으로 들어가지 않는다");
                Assert.IsTrue(view.IsTouchPromptShown, "로딩이 끝나면 '터치하여 시작' 보임");
                Assert.AreEqual("화면을 터치하여 시작", view.TouchPrompt.text);
                Assert.IsFalse(view.IsProgressBarShown, "'터치하여 시작' 화면에는 로딩바가 없다 (12-03)");
                Assert.IsTrue(view.TouchPrompt.transform.IsChildOf(view.transform), "문구는 로딩 화면 위에 있다");
                Assert.IsEmpty(loads);
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void LoadingScene_WaitingForTouch_BoardScreenNotActivated()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                controller.OnVerificationFinished(Success());
                Assert.AreEqual(LoadingFlowState.WaitingForTouch, controller.Flow.State);

                // 로딩 씬 안에는 머지 보드 화면이 없다
                var boards = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoardScreenController>(true));
                Assert.IsEmpty(boards, "로딩 씬에 BoardScreen 루트가 없다");
                // 메인 씬(보드가 있는 씬)을 불러오지 않았다 → BoardScreen 루트가 켜질 수 없다
                Assert.IsEmpty(loads, "터치 대기 중에는 메인 씬을 불러오지 않는다");
                Assert.AreEqual(0, controller.Flow.EnterRequestCount);
                Assert.IsFalse(StartTouchHandoff.IsPending);
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void LoadingScene_TouchTwice_EntersOnce_AndHandsOffTouch()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                controller.OnVerificationFinished(Success());

                view.TapArea.Tap();
                view.TapArea.Tap();
                CollectionAssert.AreEqual(new[] { 1 }, loads, "메인 씬 전환 정확히 1번");
                Assert.IsFalse(view.IsTouchPromptShown);
                Assert.IsTrue(StartTouchHandoff.IsPending, "메인 씬에 '이미 터치함' 을 넘긴다");
            }
            finally
            {
                Close(scene);
            }
        }

        // ───────── 메인 씬 타이틀 ─────────

        [Test]
        public void Title_AfterLoadingTouch_DoesNotShowAgain_OnlyOnce()
        {
            StartTouchHandoff.MarkTouched();
            var a = NewTitle();
            Assert.IsFalse(a.ShowOnLaunch(), "로딩 화면에서 터치했으면 타이틀을 다시 띄우지 않는다");
            Assert.IsFalse(a.IsShown);
            Assert.IsFalse(StartTouchHandoff.IsPending, "한 번 꺼내 쓰면 지워진다");

            var b = NewTitle();
            Assert.IsTrue(b.ShowOnLaunch(), "전달이 없으면(메인 씬 바로 재생) 예전처럼 타이틀이 뜬다");
            Assert.IsTrue(b.IsShown);
        }

        [Test]
        public void Handoff_ConsumeReturnsTrueOnce()
        {
            Assert.IsFalse(StartTouchHandoff.Consume());
            StartTouchHandoff.MarkTouched();
            Assert.IsTrue(StartTouchHandoff.Consume());
            Assert.IsFalse(StartTouchHandoff.Consume());
        }

        // ───────── 도우미 ─────────

        private TitleScreenView NewTitle()
        {
            var go = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(go);
            return go.AddComponent<TitleScreenView>();
        }

        private static (LoadingFlowController controller, LoadingSceneView view, List<int> loads) Wire(Scene scene)
        {
            var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);
            var controller = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LoadingFlowController>(true)).Single();
            var loads = new List<int>();
            controller.SceneLoader = i => loads.Add(i);
            controller.HookView();
            return (controller, view, loads);
        }

        private static Scene OpenLoadingScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneAssembler.LoadingScenePath) == null)
                Assert.Inconclusive("Loading.unity 가 없다. 메뉴 CatMergeTown/Setup/Assemble Loading Scene 을 실행할 것.");
            return EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Additive);
        }

        private static void Close(Scene scene)
        {
            if (scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }
    }
}
