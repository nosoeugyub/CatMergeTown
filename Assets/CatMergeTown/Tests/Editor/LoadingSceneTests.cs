using System.Linq;
using CatMergeTown.Editor;
using CatMergeTown.Loading;
using CatMergeTown.Startup;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-064 완료 기준: 로딩 씬(Loading.unity) · 빌드 씬 목록 · 씬 조립 · LoadingSceneView 진행률.
    /// 로딩 씬 파일이 아직 없는 새 복사본이면 한 번 조립해 둔다 (메뉴 CatMergeTown/Setup/Assemble Loading Scene 과 같음).
    /// </summary>
    public class LoadingSceneTests
    {
        [OneTimeSetUp]
        public void PrepareLoadingScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneAssembler.LoadingScenePath) != null)
            {
                // 씬 파일이 이미 있어도 빌드 씬 목록 순서(Loading 0번 → 메인 1번)는 항상 맞춘다
                CatMergeTownSceneAssembler.EnsureBuildSceneOrder();
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 먼저 실행할 것.");

            CatMergeTownSceneAssembler.AssembleLoadingScene();
            CatMergeTownSceneAssembler.EnsureBuildSceneOrder();
            // 로딩 씬을 Single 로 연 채 두지 않는다 (아래 테스트가 Additive 로 열고 닫는다)
            EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
        }

        // ───────── 빌드 씬 목록 ─────────

        [Test]
        public void BuildSettings_LoadingIsFirst_MainSceneAfter_BothEnabled()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.GreaterOrEqual(scenes.Length, 2, "빌드 씬 목록에 Loading·메인 씬이 있어야 한다");
            Assert.AreEqual(CatMergeTownSceneAssembler.LoadingScenePath, scenes[0].path, "0번은 Loading.unity");
            Assert.IsTrue(scenes[0].enabled, "Loading.unity 켬");

            int main = System.Array.FindIndex(scenes, s => s.path == CatMergeTownSceneBuilder.ScenePath);
            Assert.Greater(main, 0, "메인 씬은 Loading 뒤에 있다");
            Assert.IsTrue(scenes[main].enabled, "메인 씬 켬");
            Assert.AreEqual(1, main, "메인 씬은 1번 (LoadingSceneController 기본값이 1번을 불러온다)");
        }

        [Test]
        public void EnsureBuildSceneOrder_KeepsOtherScenesAndRemovesDuplicates()
        {
            var saved = EditorBuildSettings.scenes;
            try
            {
                const string other = "Assets/Other/Dummy.unity";
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(CatMergeTownSceneBuilder.ScenePath, false),
                    new EditorBuildSettingsScene(other, false),
                    new EditorBuildSettingsScene(CatMergeTownSceneAssembler.LoadingScenePath, false),
                };
                CatMergeTownSceneAssembler.EnsureBuildSceneOrder();
                var s = EditorBuildSettings.scenes;
                Assert.AreEqual(3, s.Length);
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingScenePath, s[0].path);
                Assert.AreEqual(CatMergeTownSceneBuilder.ScenePath, s[1].path);
                Assert.IsTrue(s[0].enabled && s[1].enabled);
                Assert.AreEqual(other, s[2].path);
                Assert.IsFalse(s[2].enabled, "다른 씬의 켬/끔은 그대로");
            }
            finally
            {
                EditorBuildSettings.scenes = saved;
            }
        }

        // ───────── 씬 조립 ─────────

        [Test]
        public void BuildLoadingScene_CreatesCanvasLogoProgressBarAndText_WithReferences()
        {
            var scene = OpenLoadingScene();
            try
            {
                var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                Assert.IsNotNull(view, "LoadingSceneView");
                Assert.AreEqual(scene, view.gameObject.scene, "View 는 로딩 씬 안에 있다");

                var canvas = view.GetComponent<Canvas>();
                Assert.IsNotNull(canvas, "LoadingSceneView 는 Canvas 에 붙는다");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingCanvasName, canvas.name);
                Assert.IsNotNull(canvas.GetComponent<CanvasScaler>(), "CanvasScaler");

                Assert.IsNotNull(view.Logo, "로고 Image 참조");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingLogoName, view.Logo.name);
                Assert.IsNotNull(view.ProgressFill, "진행 바 채움 참조");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingProgressBarName, view.ProgressFill.parent.name, "채움 막대는 진행 바 아래");
                Assert.IsNotNull(view.ProgressText, "진행 문구 TMP 참조");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingProgressTextName, view.ProgressText.name);
                Assert.IsTrue(view.Logo.transform.IsChildOf(canvas.transform));
                Assert.IsTrue(view.ProgressText.transform.IsChildOf(canvas.transform));

                // 안전 영역 (T-047)
                var safe = canvas.transform.Find(CatMergeTownSceneBuilder.SafeAreaRootName);
                Assert.IsNotNull(safe, "SafeAreaRoot");
                Assert.IsNotNull(safe.GetComponent<SafeAreaFitter>(), "SafeAreaFitter");
                Assert.IsTrue(view.Logo.transform.IsChildOf(safe));

                // 시작 검증 + 자동 진입 연결
                var controller = Roots(scene).SelectMany(g => g.GetComponentsInChildren<LoadingSceneController>(true)).SingleOrDefault();
                Assert.IsNotNull(controller, "LoadingSceneController");
                Assert.AreEqual(view, controller.View);
                Assert.IsNotNull(controller.Runner, "StartupRunner 참조");
                Assert.AreEqual(1, controller.NextSceneBuildIndex, "검증 뒤 빌드 목록 1번(메인 씬)으로 간다");
                var runnerSo = new SerializedObject(controller.Runner);
                Assert.IsNotNull(runnerSo.FindProperty("dataSource").objectReferenceValue, "StartupRunner.dataSource");
                Assert.IsTrue(runnerSo.FindProperty("runOnStart").boolValue, "버튼 없이 시작 시 바로 검증");

                Assert.IsNotNull(Roots(scene).FirstOrDefault(g => g.GetComponent<Camera>() != null), "카메라");
                Assert.IsNotNull(Roots(scene).FirstOrDefault(g => g.GetComponent<UnityEngine.EventSystems.EventSystem>() != null), "EventSystem");
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void BuildLoadingScene_Twice_DoesNotDuplicateObjects()
        {
            var scene = OpenLoadingScene();
            try
            {
                CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);

                foreach (var name in CatMergeTownSceneAssembler.LoadingRootNames)
                    Assert.AreEqual(1, Roots(scene).Count(g => g.name == name), $"루트 오브젝트 '{name}' 는 1개");
                Assert.AreEqual(CatMergeTownSceneAssembler.LoadingRootNames.Length, Roots(scene).Length, "그 밖의 루트 오브젝트가 생기지 않는다");

                Assert.AreEqual(1, Roots(scene).SelectMany(g => g.GetComponentsInChildren<LoadingSceneView>(true)).Count());
                Assert.AreEqual(1, Roots(scene).SelectMany(g => g.GetComponentsInChildren<StartupRunner>(true)).Count());

                var canvas = view.transform;
                Assert.AreEqual(1, CountChildren(canvas, CatMergeTownSceneBuilder.SafeAreaRootName));
                Assert.AreEqual(1, CountChildren(canvas, CatMergeTownSceneAssembler.LoadingBackgroundName));
                var safe = canvas.Find(CatMergeTownSceneBuilder.SafeAreaRootName);
                Assert.AreEqual(1, CountChildren(safe, CatMergeTownSceneAssembler.LoadingLogoName));
                Assert.AreEqual(1, CountChildren(safe, CatMergeTownSceneAssembler.LoadingProgressBarName));
                Assert.AreEqual(1, CountChildren(safe, CatMergeTownSceneAssembler.LoadingProgressTextName));
                var bar = safe.Find(CatMergeTownSceneAssembler.LoadingProgressBarName);
                Assert.AreEqual(1, CountChildren(bar, CatMergeTownSceneAssembler.LoadingProgressFillName));
            }
            finally
            {
                Close(scene);
            }
        }

        [Test]
        public void SavedLoadingScene_HasEachRootOnce_AndReferences()
        {
            var scene = OpenLoadingScene();
            try
            {
                foreach (var name in CatMergeTownSceneAssembler.LoadingRootNames)
                    Assert.AreEqual(1, Roots(scene).Count(g => g.name == name), $"저장된 Loading.unity 의 루트 '{name}' 는 1개");
                var view = Roots(scene).SelectMany(g => g.GetComponentsInChildren<LoadingSceneView>(true)).SingleOrDefault();
                Assert.IsNotNull(view);
                Assert.IsNotNull(view.Logo);
                Assert.IsNotNull(view.ProgressFill);
                Assert.IsNotNull(view.ProgressText);
            }
            finally
            {
                Close(scene);
            }
        }

        // ───────── LoadingSceneView ─────────

        [Test]
        public void View_SetProgressHalf_FillIsHalf()
        {
            var root = new GameObject("ViewTest", typeof(RectTransform));
            try
            {
                var fill = new GameObject("Fill", typeof(RectTransform)).GetComponent<RectTransform>();
                fill.SetParent(root.transform, false);
                var view = root.AddComponent<LoadingSceneView>();
                view.Bind(null, fill, null);

                view.SetProgress(0.5f);
                Assert.AreEqual(0.5f, view.Progress, 1e-5f);
                Assert.AreEqual(0.5f, view.FillAmount, 1e-5f);
                Assert.AreEqual(0.5f, fill.anchorMax.x, 1e-5f);
                Assert.AreEqual(0f, fill.anchorMin.x, 1e-5f);

                view.SetProgress(2f);
                Assert.AreEqual(1f, view.FillAmount, 1e-5f, "1 넘으면 1");
                view.SetProgress(-1f);
                Assert.AreEqual(0f, view.FillAmount, 1e-5f, "0 아래면 0");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AssembledView_SetProgressHalf_FillIsHalf_AndStageTextShown()
        {
            var scene = OpenLoadingScene();
            try
            {
                var view = CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                view.SetProgress(0.5f);
                Assert.AreEqual(0.5f, view.FillAmount, 1e-5f);
                view.SetStage("데이터 테이블 버전 확인 중…");
                Assert.AreEqual("데이터 테이블 버전 확인 중…", view.ProgressText.text);
            }
            finally
            {
                Close(scene);
            }
        }

        // ───────── 도우미 ─────────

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

        private static GameObject[] Roots(Scene scene) => scene.GetRootGameObjects();

        private static int CountChildren(Transform parent, string name)
        {
            int n = 0;
            foreach (Transform c in parent) if (c.name == name) n++;
            return n;
        }
    }
}
