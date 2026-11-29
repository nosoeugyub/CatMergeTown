using System.Collections.Generic;
using CatMergeTown.Editor;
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
    /// T-047 완료 기준: 세로 모바일 해상도 기준(CanvasScaler 통일)과 세이프에어리어 컴포넌트.
    /// 씬·프리팹이 기준과 다르면 메뉴 CatMergeTown/Setup/Apply Portrait Scaler + Safe Area 로 맞춘다.
    /// </summary>
    public class PortraitScreenStandardTests
    {
        private const float AnchorTolerance = 0.0001f;

        // ---------- SafeAreaFitter 앵커 계산 ----------

        private static void FitAndRead(Vector2 screen, Rect safeArea, out Vector2 min, out Vector2 max)
        {
            var go = new GameObject("ScreenRoot", typeof(RectTransform));
            try
            {
                var fitter = go.AddComponent<SafeAreaFitter>();
                fitter.ApplySafeArea(safeArea, screen);
                var rt = (RectTransform)go.transform;
                min = rt.anchorMin;
                max = rt.anchorMax;
                Assert.AreEqual(Vector2.zero, rt.offsetMin, "offsetMin 은 0");
                Assert.AreEqual(Vector2.zero, rt.offsetMax, "offsetMax 은 0");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Fitter_1080x2400_Notch_AnchorsMatch()
        {
            // 화면 1080×2400, safeArea (x0, y100, w1080, h2200) → 아래 100px(홈 바)·위 100px(노치) 제외
            FitAndRead(new Vector2(1080, 2400), new Rect(0, 100, 1080, 2200), out var min, out var max);

            Assert.AreEqual(0f, min.x, AnchorTolerance);
            Assert.AreEqual(100f / 2400f, min.y, AnchorTolerance);
            Assert.AreEqual(1f, max.x, AnchorTolerance);
            Assert.AreEqual(2300f / 2400f, max.y, AnchorTolerance);
            // 기획 표기 소수 4자리 값
            Assert.AreEqual(0.0417f, min.y, 0.0001f);
            Assert.AreEqual(0.9583f, max.y, 0.0001f);
        }

        [Test]
        public void Fitter_FullScreenSafeArea_AnchorsAreZeroToOne()
        {
            FitAndRead(new Vector2(1080, 2400), new Rect(0, 0, 1080, 2400), out var min, out var max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);

            FitAndRead(new Vector2(1080, 1920), new Rect(0, 0, 1080, 1920), out min, out max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }

        // ---------- 씬·프리팹 ----------

        private static ScreenLayoutConfig LoadConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            Assert.IsNotNull(config, $"{CatMergeTownSceneBuilder.ConfigPath} 없음");
            return config;
        }

        private static Scene OpenMainScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것.");
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            if (scene.IsValid() && scene.isLoaded) return scene;
            return EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);
        }

        private static void CloseIfOpened(Scene scene, bool wasOpen)
        {
            if (!wasOpen && scene.IsValid() && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        private static bool IsSceneOpen()
        {
            var s = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            return s.IsValid() && s.isLoaded;
        }

        private static string Describe(CanvasScaler s) =>
            $"mode={s.uiScaleMode}/{s.screenMatchMode}, ref={s.referenceResolution}, match={s.matchWidthOrHeight}, ppu={s.referencePixelsPerUnit}";

        private static string PathOf(Transform t)
        {
            string p = t.name;
            for (var cur = t.parent; cur != null; cur = cur.parent) p = cur.name + "/" + p;
            return p;
        }

        [Test]
        public void AllCanvasScalers_InSceneAndPrefabs_UseSameStandard()
        {
            var config = LoadConfig();
            Assert.Greater(config.referenceResolution.y, config.referenceResolution.x, "기준 해상도가 세로가 아니다");

            var problems = new List<string>();
            int scalerCount = 0;

            bool wasOpen = IsSceneOpen();
            var scene = OpenMainScene();
            try
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
                    {
                        if (CatMergeTownScreenLayoutSetup.IsRootCanvas(canvas) && canvas.GetComponent<CanvasScaler>() == null)
                            problems.Add($"씬 루트 Canvas 에 CanvasScaler 없음: {PathOf(canvas.transform)}");
                    }
                    foreach (var scaler in go.GetComponentsInChildren<CanvasScaler>(true))
                    {
                        scalerCount++;
                        if (!CatMergeTownScreenLayoutSetup.ScalerMatches(scaler, config))
                            problems.Add($"씬 {PathOf(scaler.transform)}: {Describe(scaler)}");
                    }
                }
            }
            finally
            {
                CloseIfOpened(scene, wasOpen);
            }

            foreach (var path in CatMergeTownScreenLayoutSetup.UiPrefabPaths())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                var rootCanvas = prefab.GetComponent<Canvas>();
                if (rootCanvas != null && prefab.GetComponent<CanvasScaler>() == null)
                    problems.Add($"프리팹 루트 Canvas 에 CanvasScaler 없음: {path}");
                foreach (var scaler in prefab.GetComponentsInChildren<CanvasScaler>(true))
                {
                    scalerCount++;
                    if (!CatMergeTownScreenLayoutSetup.ScalerMatches(scaler, config))
                        problems.Add($"프리팹 {path} ({PathOf(scaler.transform)}): {Describe(scaler)}");
                }
            }

            Assert.Greater(scalerCount, 0, "CanvasScaler 가 하나도 없다");
            Assert.IsEmpty(problems,
                $"기준(ref={config.referenceResolution}, match={config.matchWidthOrHeight}) 과 다른 CanvasScaler:\n" + string.Join("\n", problems));
        }

        [Test]
        public void AllScreenRootPanels_HaveSafeAreaFitter()
        {
            var missing = new List<string>();
            int rootCount = 0;

            bool wasOpen = IsSceneOpen();
            var scene = OpenMainScene();
            try
            {
                foreach (var root in CatMergeTownScreenLayoutSetup.GetScreenRoots(scene))
                {
                    rootCount++;
                    if (root.GetComponent<SafeAreaFitter>() == null) missing.Add($"씬 {PathOf(root)}");
                }
            }
            finally
            {
                CloseIfOpened(scene, wasOpen);
            }

            foreach (var path in CatMergeTownScreenLayoutSetup.UiPrefabPaths())
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || !CatMergeTownScreenLayoutSetup.IsScreenPrefabRoot(prefab)) continue;
                rootCount++;
                if (prefab.GetComponent<SafeAreaFitter>() == null) missing.Add($"프리팹 {path}");
            }

            Assert.Greater(rootCount, 0, "화면 루트 패널을 찾지 못했다");
            Assert.IsEmpty(missing, "SafeAreaFitter 가 없는 화면 루트 패널:\n" + string.Join("\n", missing)
                + "\n→ 메뉴 CatMergeTown/Setup/Apply Portrait Scaler + Safe Area 실행");
        }

        [Test]
        public void ApplyToScene_SkipsFullScreenBackground_AndSafeAreaRootFoundByName()
        {
            // 캔버스 첫 자식이 배경·다른 화면이어도 SafeAreaRoot 는 이름으로 찾고, 배경에는 Fitter 를 붙이지 않는다.
            var config = LoadConfig();
            var active = SceneManager.GetActiveScene();
            if (active.path == CatMergeTownSceneBuilder.ScenePath || CatMergeTownSceneBuilder.FindSafeAreaRoot(active) != null)
                Assert.Inconclusive("활성 씬에 이미 SafeAreaRoot 가 있다 (빈 테스트 씬에서 실행할 것)");
            var canvasGo = new GameObject(CatMergeTownSceneBuilder.CanvasName, typeof(RectTransform), typeof(Canvas));
            var scene = canvasGo.scene;
            try
            {
                var bg = new GameObject(CatMergeTownBoardBackgroundSetup.BackgroundObjectName, typeof(RectTransform));
                bg.transform.SetParent(canvasGo.transform, false);
                bg.AddComponent<SafeAreaFitter>(); // 이전 실행에서 잘못 붙은 상태
                var title = new GameObject("Title", typeof(RectTransform));
                title.transform.SetParent(canvasGo.transform, false);
                var safe = new GameObject(CatMergeTownSceneBuilder.SafeAreaRootName, typeof(RectTransform));
                safe.transform.SetParent(canvasGo.transform, false);

                CatMergeTownScreenLayoutSetup.ApplyToScene(scene, config);

                Assert.IsNull(bg.GetComponent<SafeAreaFitter>(), "전체 화면 배경에서 Fitter 를 뗀다");
                var bgRt = (RectTransform)bg.transform;
                Assert.AreEqual(Vector2.zero, bgRt.anchorMin);
                Assert.AreEqual(Vector2.one, bgRt.anchorMax);
                Assert.IsNotNull(title.GetComponent<SafeAreaFitter>());
                Assert.IsNotNull(safe.GetComponent<SafeAreaFitter>());

                var found = CatMergeTownSceneBuilder.FindSafeAreaRoot(scene);
                Assert.IsNotNull(found);
                Assert.AreSame(safe, found.gameObject, "첫 Fitter(Title) 가 아니라 SafeAreaRoot 를 찾는다");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void ScreenRoots_DoNotNestSafeAreaFitter()
        {
            // 안전 영역이 두 번 줄어들지 않도록, 화면 루트 아래에는 SafeAreaFitter 가 또 있으면 안 된다.
            var nested = new List<string>();
            bool wasOpen = IsSceneOpen();
            var scene = OpenMainScene();
            try
            {
                foreach (var root in CatMergeTownScreenLayoutSetup.GetScreenRoots(scene))
                    foreach (var f in root.GetComponentsInChildren<SafeAreaFitter>(true))
                        if (f.transform != root) nested.Add(PathOf(f.transform));
            }
            finally
            {
                CloseIfOpened(scene, wasOpen);
            }
            Assert.IsEmpty(nested, "화면 루트 아래에 겹친 SafeAreaFitter:\n" + string.Join("\n", nested));
        }
    }
}
