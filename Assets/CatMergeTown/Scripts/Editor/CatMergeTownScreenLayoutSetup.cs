using System;
using System.Collections.Generic;
using CatMergeTown.Hud;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 세로 모바일 해상도 기준·세이프에어리어 통일 (T-047).
    /// 메뉴: CatMergeTown/Setup/Apply Portrait Scaler + Safe Area
    /// - 메인 씬과 UI 프리팹(Assets/CatMergeTown/Prefabs)의 모든 CanvasScaler 를 ScreenLayoutConfig 값
    ///   (Scale With Screen Size, Match Width Or Height, 기준 해상도·match·PPU)으로 맞춘다. 씬 루트 Canvas 에는 ScreenLayoutApplier 도 붙인다.
    /// - 화면 루트 패널 = 씬 루트 Canvas 의 바로 아래 자식, 그리고 화면 전체로 늘어나는 UI 프리팹의 루트. 여기에 SafeAreaFitter 를 붙인다.
    ///   (안쪽 Canvas(overrideSorting)·위젯은 루트 패널 아래에 있으므로 따로 붙이지 않는다. 겹쳐 붙이면 안전 영역이 두 번 줄어든다.)
    /// 에디터를 열 때 한 번 자동으로 확인한다 (다른 씬 셋업이 모두 끝난 다음). 바뀐 것이 있을 때만 저장한다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownScreenLayoutSetup
    {
        public const string PrefabFolder = CatMergeTownSceneBuilder.Root + "/Prefabs";

        private const string AutoSessionKey = "CatMergeTown.ScreenLayoutChecked";

        // 다른 셋업(가장 늦은 것이 delayCall 10번)이 화면 루트를 다 만든 다음에 실행한다.
        private const int AutoRunDelayFrames = 14;

        static CatMergeTownScreenLayoutSetup()
        {
            DelayCalls(AutoRunDelayFrames, () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureAll();
            });
        }

        private static void DelayCalls(int count, Action action)
        {
            if (count <= 0) { action(); return; }
            EditorApplication.delayCall += () => DelayCalls(count - 1, action);
        }

        [MenuItem("CatMergeTown/Setup/Apply Portrait Scaler + Safe Area")]
        public static void ApplyFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            int changed = EnsureAll();
            Debug.Log($"[CatMergeTown] 세로 기준·세이프에어리어 점검 완료 (바꾼 곳 {changed}개)");
        }

        /// <summary>프리팹 → 메인 씬 순서로 맞춘다 (프리팹 루트에 붙인 것이 씬 인스턴스에 먼저 반영되도록). 바꾼 곳 수를 돌려준다.</summary>
        public static int EnsureAll()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(CatMergeTownSceneBuilder.ConfigPath);
            if (config == null)
            {
                Debug.LogError($"[CatMergeTown] {CatMergeTownSceneBuilder.ConfigPath} 가 없다. CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것");
                return 0;
            }

            int changed = EnsurePrefabs(config);
            changed += EnsureMainScene(config);
            return changed;
        }

        // ---------- 판정 (테스트도 같은 기준을 쓴다) ----------

        /// <summary>CanvasScaler 가 config 기준과 같은지.</summary>
        public static bool ScalerMatches(CanvasScaler scaler, ScreenLayoutConfig config)
        {
            return scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize
                && scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.MatchWidthOrHeight
                && scaler.referenceResolution == config.referenceResolution
                && Mathf.Approximately(scaler.matchWidthOrHeight, config.matchWidthOrHeight)
                && Mathf.Approximately(scaler.referencePixelsPerUnit, config.referencePixelsPerUnit);
        }

        /// <summary>부모 쪽에 Canvas 가 없는 Canvas (= 화면을 직접 덮는 루트 Canvas).</summary>
        public static bool IsRootCanvas(Canvas canvas)
        {
            var parent = canvas.transform.parent;
            return parent == null || parent.GetComponentInParent<Canvas>(true) == null;
        }

        /// <summary>
        /// 안전 영역 밖(노치·홈 바 아래)까지 화면 전체를 덮어야 하는 배경 (보드 배경, T-067).
        /// 화면 루트 패널이 아니므로 SafeAreaFitter 를 붙이지 않는다.
        /// </summary>
        public static bool IsFullBleedBackground(Transform t)
        {
            return t.GetComponent<BoardBackgroundView>() != null
                || t.name == CatMergeTownBoardBackgroundSetup.BackgroundObjectName;
        }

        /// <summary>씬 루트 Canvas 의 바로 아래 자식 RectTransform = 화면 루트 패널 (전체 화면 배경은 뺀다).</summary>
        public static List<RectTransform> GetScreenRoots(Scene scene)
        {
            var list = new List<RectTransform>();
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
                {
                    if (!IsRootCanvas(canvas)) continue;
                    foreach (Transform child in canvas.transform)
                        if (child is RectTransform rt && !IsFullBleedBackground(rt)) list.Add(rt);
                }
            }
            return list;
        }

        /// <summary>씬 루트 Canvas 바로 아래의 전체 화면 배경들.</summary>
        public static List<RectTransform> GetFullBleedBackgrounds(Scene scene)
        {
            var list = new List<RectTransform>();
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
                {
                    if (!IsRootCanvas(canvas)) continue;
                    foreach (Transform child in canvas.transform)
                        if (child is RectTransform rt && IsFullBleedBackground(rt)) list.Add(rt);
                }
            }
            return list;
        }

        /// <summary>
        /// UI 프리팹 루트가 화면 루트 패널인지: 자체 Canvas 가 없고(있으면 그 자식이 화면 루트), 앵커가 (0,0)~(1,1) 로 화면 전체를 덮는다.
        /// SafeAreaFitter 가 이미 붙어 있으면 앵커가 안전 영역 값일 수 있으므로 화면 루트로 본다.
        /// </summary>
        public static bool IsScreenPrefabRoot(GameObject prefabRoot)
        {
            if (!(prefabRoot.transform is RectTransform rt)) return false;
            if (prefabRoot.GetComponent<SafeAreaFitter>() != null) return true;
            if (prefabRoot.GetComponent<Canvas>() != null) return false;
            return rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;
        }

        public static IEnumerable<string> UiPrefabPaths()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) yield break;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
                yield return AssetDatabase.GUIDToAssetPath(guid);
        }

        // ---------- 적용 ----------

        private static int ApplyScaler(CanvasScaler scaler, ScreenLayoutConfig config)
        {
            if (ScalerMatches(scaler, config)) return 0;
            ScreenLayoutApplier.ApplyTo(scaler, config);
            EditorUtility.SetDirty(scaler);
            return 1;
        }

        private static int EnsureFitter(GameObject go)
        {
            if (go.GetComponent<SafeAreaFitter>() != null) return 0;
            Undo.AddComponent<SafeAreaFitter>(go);
            return 1;
        }

        /// <summary>씬 하나를 맞춘다 (저장은 하지 않는다).</summary>
        public static int ApplyToScene(Scene scene, ScreenLayoutConfig config)
        {
            int changed = 0;
            foreach (var go in scene.GetRootGameObjects())
            {
                foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
                {
                    if (!IsRootCanvas(canvas)) continue;
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    if (scaler == null)
                    {
                        scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);
                        changed++;
                    }
                    var applier = canvas.GetComponent<ScreenLayoutApplier>();
                    if (applier == null)
                    {
                        applier = Undo.AddComponent<ScreenLayoutApplier>(canvas.gameObject);
                        changed++;
                    }
                    if (applier.Config != config)
                    {
                        applier.Config = config;
                        EditorUtility.SetDirty(applier);
                        changed++;
                    }
                }
                // 안쪽 Canvas 에 남아 있는 CanvasScaler 도 같은 값으로 맞춘다 (안쪽 Canvas 에서는 쓰이지 않지만 기준을 하나로 둔다).
                foreach (var scaler in go.GetComponentsInChildren<CanvasScaler>(true))
                    changed += ApplyScaler(scaler, config);
            }

            foreach (var root in GetScreenRoots(scene))
                changed += EnsureFitter(root.gameObject);

            // 이전 실행에서 전체 화면 배경에 붙었던 SafeAreaFitter 는 떼고 다시 화면 전체로 늘린다.
            foreach (var bg in GetFullBleedBackgrounds(scene))
            {
                var stray = bg.GetComponent<SafeAreaFitter>();
                if (stray == null) continue;
                Undo.DestroyObjectImmediate(stray);
                bg.anchorMin = Vector2.zero;
                bg.anchorMax = Vector2.one;
                bg.offsetMin = bg.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(bg);
                changed++;
            }
            return changed;
        }

        private static int EnsureMainScene(ScreenLayoutConfig config)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return 0;

            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty)
            {
                Debug.LogWarning("[CatMergeTown] 메인 씬에 저장 안 된 변경이 있어 세로 기준·세이프에어리어 점검을 건너뛴다. 저장 후 메뉴 CatMergeTown/Setup/Apply Portrait Scaler + Safe Area 실행");
                return 0;
            }
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            int changed = ApplyToScene(scene, config);
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[CatMergeTown] 메인 씬 세로 기준·세이프에어리어 맞춤 ({changed}곳)");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            return changed;
        }

        private static int EnsurePrefabs(ScreenLayoutConfig config)
        {
            int total = 0;
            foreach (var path in UiPrefabPaths())
            {
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int changed = 0;
                    foreach (var scaler in contents.GetComponentsInChildren<CanvasScaler>(true))
                        changed += ApplyScaler(scaler, config);
                    if (IsScreenPrefabRoot(contents) && contents.GetComponent<SafeAreaFitter>() == null)
                    {
                        contents.AddComponent<SafeAreaFitter>();
                        changed++;
                    }
                    if (changed > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                        Debug.Log($"[CatMergeTown] 프리팹 세로 기준·세이프에어리어 맞춤: {path} ({changed}곳)");
                    }
                    total += changed;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
            return total;
        }
    }
}
