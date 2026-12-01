using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Editor;
using CatMergeTown.Loading;
using CatMergeTown.Lobby;
using CatMergeTown.Startup;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-066 완료 기준: 로딩 씬 "화면을 터치하여 시작" 진입 · 시작 버튼 제거 · 검증 실패/업데이트 필요 안내 팝업.
    /// (첫 실행 → 오프닝, 아니면 저장 위치 분기는 OpeningBoardHandoffTests 의 TitleTouch_* 테스트가 확인한다.)
    /// </summary>
    public class TapToStartTests
    {
        private const string LayoutPath = "Assets/CatMergeTown/Data/LobbyLayout.asset";
        private readonly List<Object> _cleanup = new List<Object>();

        /// <summary>
        /// 저장된 Loading.unity 가 T-066 이전 것(터치 영역·팝업 없음)이면 한 번 다시 조립해 저장한다
        /// (메뉴 CatMergeTown/Setup/Assemble Loading Scene 과 같음).
        /// </summary>
        [OneTimeSetUp]
        public void UpgradeSavedLoadingScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneAssembler.LoadingScenePath) == null) return;
            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneAssembler.LoadingScenePath, OpenSceneMode.Additive);
            bool upToDate;
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LoadingSceneView>(true)).FirstOrDefault();
                upToDate = view != null && view.TapArea != null && view.TouchPrompt != null && view.Popup != null;
            }
            finally
            {
                Close(scene);
            }
            if (upToDate) return;

            CatMergeTownSceneAssembler.AssembleLoadingScene();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) != null)
                EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
        }

        [Test]
        public void SavedLoadingScene_HasTouchAreaPromptAndPopup()
        {
            var scene = OpenLoadingScene();
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LoadingSceneView>(true)).Single();
                Assert.IsNotNull(view.TapArea, "저장된 씬: 화면 전체 터치 영역");
                Assert.IsNotNull(view.TouchPrompt, "저장된 씬: 터치 문구");
                Assert.IsFalse(view.TouchPrompt.gameObject.activeSelf, "저장된 씬: 터치 문구는 처음에 숨김");
                Assert.IsNotNull(view.Popup, "저장된 씬: 안내 팝업");
                Assert.IsFalse(view.Popup.activeSelf, "저장된 씬: 팝업은 처음에 닫힘");
                Assert.IsNotNull(view.RetryButton);
                Assert.IsNotNull(view.StoreButton);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true));
                Assert.IsFalse(all.Any(t => t.name == CatMergeTownSceneAssembler.StartButtonName), "저장된 씬: 시작 버튼 없음");
            }
            finally
            {
                Close(scene);
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in _cleanup) if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
            StartTouchHandoff.Reset(); // T-094: 로딩 화면 터치 테스트가 남긴 "이미 터치함" 표시를 지운다
        }

        // ───────── 검증 결과 만들기 ─────────

        private sealed class FixedStep : SyncStartupStep
        {
            private readonly StartupStepResult _result;
            public FixedStep(StartupStepResult result) { _result = result; }
            public override string Name => "테스트 단계";
            protected override StartupStepResult Execute() => _result;
        }

        private static StartupSequenceResult Verify(StartupStepResult stepResult) =>
            new StartupSequence().Add(new FixedStep(stepResult)).RunImmediate();

        private static StartupSequenceResult Success() => Verify(StartupStepResult.Success());
        private static StartupSequenceResult UpdateRequired() => Verify(StartupStepResult.UpdateRequired("앱 버전 0.1 < 최소 요구 버전 0.2"));
        private static StartupSequenceResult Failure() => Verify(StartupStepResult.Failure("테이블 버전 불일치"));

        // ───────── LoadingFlow (순수 로직) ─────────

        [Test]
        public void Flow_TouchBeforeVerification_DoesNotRequestEnter()
        {
            var flow = new LoadingFlow();
            int enters = 0;
            flow.EnterRequested += () => enters++;

            Assert.AreEqual(LoadingFlowState.Verifying, flow.State);
            Assert.IsFalse(flow.ShowsTouchPrompt, "검증 중에는 터치 문구를 숨긴다");
            Assert.IsFalse(flow.Touch());
            Assert.IsFalse(flow.Touch());
            Assert.AreEqual(0, enters, "검증이 끝나기 전 터치 → 씬 전환 요청 없음");
            Assert.AreEqual(LoadingFlowState.Verifying, flow.State);
        }

        [Test]
        public void Flow_AfterSuccess_TwoTouches_RequestEnterExactlyOnce()
        {
            var flow = new LoadingFlow();
            int enters = 0;
            flow.EnterRequested += () => enters++;

            Assert.IsTrue(flow.CompleteVerification(Success()));
            Assert.AreEqual(LoadingFlowState.WaitingForTouch, flow.State);
            Assert.IsTrue(flow.ShowsTouchPrompt);
            Assert.IsFalse(flow.ShowsPopup);

            Assert.IsTrue(flow.Touch());
            Assert.IsFalse(flow.Touch(), "두 번째 터치는 무시");
            Assert.AreEqual(1, enters);
            Assert.AreEqual(1, flow.EnterRequestCount);
            Assert.AreEqual(LoadingFlowState.Entering, flow.State);
        }

        [Test]
        public void Flow_UpdateRequired_ShowsPopupNotPrompt_AndTouchDoesNothing()
        {
            var flow = new LoadingFlow();
            int enters = 0;
            flow.EnterRequested += () => enters++;

            flow.CompleteVerification(UpdateRequired());
            Assert.AreEqual(LoadingFlowState.Blocked, flow.State);
            Assert.IsTrue(flow.ShowsPopup);
            Assert.IsFalse(flow.ShowsTouchPrompt);
            Assert.IsTrue(flow.IsUpdateRequired);
            Assert.IsFalse(flow.Touch());
            Assert.AreEqual(0, enters);
        }

        [Test]
        public void Flow_Failure_Popup_RetryVerifiesAgain_ThenTouchEnters()
        {
            var flow = new LoadingFlow();
            int retries = 0, enters = 0;
            flow.RetryRequested += () => retries++;
            flow.EnterRequested += () => enters++;

            flow.CompleteVerification(Failure());
            Assert.IsTrue(flow.ShowsPopup);
            Assert.IsFalse(flow.IsUpdateRequired, "실패 팝업은 업데이트 안내가 아니다");

            Assert.IsTrue(flow.Retry());
            Assert.AreEqual(1, retries);
            Assert.AreEqual(LoadingFlowState.Verifying, flow.State);
            Assert.IsFalse(flow.ShowsPopup);
            Assert.IsFalse(flow.Retry(), "팝업이 없으면 다시 시도 없음");
            Assert.IsFalse(flow.Touch());

            flow.CompleteVerification(Success());
            Assert.IsTrue(flow.Touch());
            Assert.AreEqual(1, enters);
        }

        // ───────── LoadingFlowController + 조립한 로딩 화면 ─────────

        [Test]
        public void Controller_TouchBeforeVerification_NoSceneLoad()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                Assert.IsFalse(view.IsTouchPromptShown, "검증 완료 전에는 터치 문구 숨김");
                Assert.IsFalse(view.IsPopupShown);

                view.TapArea.Tap();
                view.TapArea.Tap();
                Assert.IsEmpty(loads, "검증 전 터치 → 씬 전환 요청 없음");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void Controller_AfterSuccess_TouchTwice_LoadsMainSceneOnce()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                int requested = 0;
                controller.SceneLoadRequested += _ => requested++;

                controller.OnVerificationFinished(Success());
                Assert.IsTrue(view.IsTouchPromptShown, "검증 성공 → 터치 문구");
                Assert.AreEqual(controller.TouchPromptText, view.TouchPrompt.text);
                Assert.AreEqual("화면을 터치하여 시작", view.TouchPrompt.text);
                Assert.IsFalse(view.IsPopupShown);

                view.TapArea.Tap();
                view.TapArea.Tap();
                CollectionAssert.AreEqual(new[] { 1 }, loads, "메인 씬(빌드 1번) 전환 요청 정확히 1번");
                Assert.AreEqual(1, requested);
                Assert.IsFalse(view.IsTouchPromptShown, "진입 중에는 문구를 내린다");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void Controller_UpdateRequired_ShowsPopupWithStoreButton_InsteadOfPrompt()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                controller.OnVerificationFinished(UpdateRequired());

                Assert.IsTrue(view.IsPopupShown, "업데이트 필요 → 안내 팝업");
                Assert.IsFalse(view.IsTouchPromptShown, "터치 문구 대신 팝업");
                Assert.IsTrue(view.IsStoreButtonShown, "스토어 이동 자리");
                Assert.IsNotNull(view.RetryButton, "다시 시도");
                Assert.IsTrue(view.RetryButton.gameObject.activeSelf);
                StringAssert.Contains("0.2", view.PopupMessage.text, "검증 메시지를 보여 준다");

                view.TapArea.Tap();
                Assert.IsEmpty(loads, "팝업 중 터치 → 진행하지 않는다");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void Controller_Failure_ShowsPopupWithoutStoreButton()
        {
            var scene = OpenLoadingScene();
            try
            {
                var (controller, view, loads) = Wire(scene);
                controller.OnVerificationFinished(Failure());
                Assert.IsTrue(view.IsPopupShown);
                Assert.IsFalse(view.IsTouchPromptShown);
                Assert.IsFalse(view.IsStoreButtonShown, "실패는 스토어 이동 없음 (다시 시도만)");
                StringAssert.Contains("테이블 버전 불일치", view.PopupMessage.text);
                Assert.IsEmpty(loads);
            }
            finally
            {
                Close(scene);
            }
        }

        // ───────── 시작 버튼 제거 ─────────

        [Test]
        public void AssembledLoadingScene_HasNoStartButton_OnlyPopupButtons()
        {
            var scene = OpenLoadingScene();
            try
            {
                var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                Assert.IsFalse(all.Any(t => t.name == CatMergeTownSceneAssembler.StartButtonName), "StartButton 오브젝트 없음");

                var buttons = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Button>(true)).ToList();
                foreach (var b in buttons)
                    Assert.IsTrue(b.transform.IsChildOf(view.Popup.transform),
                        $"안내 팝업 밖에 Button 이 있으면 안 된다: {b.name}");

                Assert.IsNotNull(view.TapArea, "화면 전체 터치 영역");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingBackgroundName, view.TapArea.name);
                var bg = view.TapArea.GetComponent<Image>();
                Assert.IsTrue(bg != null && bg.raycastTarget, "배경이 터치를 받는다");
                Assert.IsNotNull(view.TouchPrompt, "터치 문구");
                Assert.IsFalse(view.TouchPrompt.gameObject.activeSelf, "조립 직후 터치 문구는 숨김");
                Assert.IsFalse(view.Popup.activeSelf, "조립 직후 팝업은 닫힘");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void AssembleLoadingScene_RemovesOldStartButton()
        {
            var scene = OpenLoadingScene();
            try
            {
                var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                var old = new GameObject(CatMergeTownSceneAssembler.StartButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
                old.transform.SetParent(view.transform, false);

                CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true));
                Assert.IsFalse(all.Any(t => t.name == CatMergeTownSceneAssembler.StartButtonName), "다시 조립하면 예전 시작 버튼이 지워진다");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void TitleScreen_HasNoButton_TapAnywhereStarts()
        {
            var go = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(go);
            var title = go.AddComponent<TitleScreenView>();
            title.Layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(LayoutPath);
            title.Show();

            Assert.IsEmpty(go.GetComponentsInChildren<Button>(true), "타이틀 화면에 Button 없음 (시작 버튼 제거)");
            Assert.IsFalse(go.GetComponentsInChildren<Transform>(true).Any(t => t.name == CatMergeTownSceneAssembler.StartButtonName));
            Assert.IsNotNull(title.TapArea, "화면 전체 터치 영역");
            var bg = title.TapArea.GetComponent<Image>();
            Assert.IsTrue(bg != null && bg.raycastTarget, "타이틀 배경이 터치를 받는다");

            int started = 0;
            title.Started += () => started++;
            title.TapArea.Tap();
            title.TapArea.Tap();
            Assert.AreEqual(1, started, "터치 1번에 시작 1번");
            Assert.IsFalse(title.IsShown);
        }

        [Test]
        public void MainScene_TitleSetup_RemovesStartButton()
        {
            var root = new GameObject("Title", typeof(RectTransform));
            _cleanup.Add(root);
            var old = new GameObject(CatMergeTownSceneAssembler.StartButtonName, typeof(RectTransform), typeof(Button));
            old.transform.SetParent(root.transform, false);
            Assert.AreEqual(1, CatMergeTownSceneAssembler.RemoveStartButtons(root.transform));
            Assert.IsEmpty(root.GetComponentsInChildren<Button>(true));
        }

        [Test]
        public void SavedMainScene_HasNoStartButton()
        {
            var main = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            if (!main.IsValid() || !main.isLoaded)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                    Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 실행할 것.");
                var opened = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
                try
                {
                    AssertNoStartButton(opened);
                }
                finally
                {
                    Close(opened);
                }
                return;
            }
            AssertNoStartButton(main);
        }

        private static void AssertNoStartButton(Scene scene)
        {
            var hits = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name == CatMergeTownSceneAssembler.StartButtonName).ToList();
            Assert.IsEmpty(hits, "메인 씬에 시작 버튼 오브젝트가 없다");
        }

        // ───────── 도우미 ─────────

        /// <summary>조립한 로딩 화면 + 컨트롤러. 씬 전환은 가로채서 기록한다.</summary>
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
