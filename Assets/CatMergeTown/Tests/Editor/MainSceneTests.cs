using CatMergeTown.Editor;
using CatMergeTown.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Tests
{
    /// <summary>메인 씬 구성(1080×1920 Canvas Scaler, 안전 영역 UI 루트)을 확인한다.</summary>
    public class MainSceneTests
    {
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것.");
            _scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene.IsValid() && SceneManager.sceneCount > 1)
                EditorSceneManager.CloseScene(_scene, true);
        }

        private T FindInScene<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var c = root.GetComponentInChildren<T>(true);
                if (c != null) return c;
            }
            return null;
        }

        [Test]
        public void ConfigAsset_Is1080x1920()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            Assert.IsNotNull(config);
            Assert.AreEqual(new Vector2(1080f, 1920f), config.referenceResolution);
        }

        [Test]
        public void CanvasScaler_MatchesConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            var scaler = FindInScene<CanvasScaler>();
            Assert.IsNotNull(scaler, "CanvasScaler 없음");
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(config.referenceResolution, scaler.referenceResolution);
            Assert.AreEqual(config.matchWidthOrHeight, scaler.matchWidthOrHeight, 0.0001f);

            var applier = scaler.GetComponent<ScreenLayoutApplier>();
            Assert.IsNotNull(applier);
            Assert.AreEqual(config, applier.Config);
        }

        [Test]
        public void SafeAreaRoot_IsUnderCanvas()
        {
            // T-047 부터 다른 화면 루트 패널에도 SafeAreaFitter 가 붙으므로 이름으로 찾는다.
            var fitter = CatMergeTownSceneBuilder.FindSafeAreaRoot(_scene);
            Assert.IsNotNull(fitter, $"SafeAreaFitter 가 붙은 {CatMergeTownSceneBuilder.SafeAreaRootName} 없음");
            Assert.AreEqual(CatMergeTownSceneBuilder.SafeAreaRootName, fitter.name);
            Assert.IsNotNull(fitter.transform.parent, "SafeAreaRoot 부모 없음");
            var canvas = fitter.transform.parent.GetComponent<Canvas>();
            Assert.IsNotNull(canvas, "SafeAreaRoot 는 Canvas 바로 아래");
            Assert.AreEqual(CatMergeTownSceneBuilder.CanvasName, canvas.name);
        }

        [Test]
        public void Scene_HasCameraAndEventSystem()
        {
            Assert.IsNotNull(FindInScene<Camera>());
            Assert.IsNotNull(FindInScene<EventSystem>());
        }
    }
}
