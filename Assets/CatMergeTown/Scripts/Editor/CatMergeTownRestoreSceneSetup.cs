using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Restore;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 복구 연출 영역(M6, T-010)을 메인 씬에 넣고, 복구 그림 묶음(RestoreArtSet)을 만든다.
    /// 메뉴: CatMergeTown/Setup/Add Restore Area To Main Scene
    /// 레벨 §4 "보드는 화면 아래쪽, 위쪽에 마을 대표 장소(복구 연출 영역)".
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownRestoreSceneSetup
    {
        public const string AreaObjectName = "RestoreArea";
        public const string SkipOverlayName = "RestoreSkipOverlay";
        public const string ArtSetPath = CatMergeTownDataAssets.DataFolder + "/RestoreArtSet.asset";
        public const string RestoreArtFolder = CatMergeTownSceneBuilder.Root + "/Art/Restore";

        private const string AutoSessionKey = "CatMergeTown.RestoreSceneChecked";

        /// <summary>
        /// 마을 ID → Art/Restore 파일 이름 앞부분 (T-035·T-036 아트: ch1_빵집항구_0_파손 / _1_중간40 / _2_복구100).
        /// 같은 앞부분 파일을 이름 순으로 정렬한 것이 단계 0·1·2 다.
        /// </summary>
        private static readonly Dictionary<string, string> VillageArtPrefix = new Dictionary<string, string>
        {
            { "V01", "ch1_" },
            { "V02", "ch2_" },
        };

        // 보드(CatMergeTownBoardSceneSetup) 영역 0~0.62 위쪽.
        private static readonly Vector2 AnchorMin = new Vector2(0f, 0.62f);
        private static readonly Vector2 AnchorMax = new Vector2(1f, 1f);

        static CatMergeTownRestoreSceneSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return;
                EnsureInMainScene();
            };
        }

        /// <summary>메인 씬에 복구 영역이 없으면 추가하고 저장한다. 열린 씬에 저장 안 된 변경이 있으면 건너뛴다.</summary>
        public static void EnsureInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = scene.GetRootGameObjects().Any(go => go.GetComponentInChildren<RestoreSceneView>(true) != null);
            if (!has && AddToScene(scene, EnsureArtSet(false)) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[CatMergeTown] 메인 씬에 복구 연출 영역을 추가했다: {AreaObjectName}");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Restore Area To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var view = AddToScene(scene, EnsureArtSet(true));
            if (view == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = view.gameObject;
            Debug.Log($"[CatMergeTown] 복구 연출 영역 추가: {CatMergeTownSceneBuilder.ScenePath} / {AreaObjectName}");
        }

        /// <summary>RestoreArtSet 에셋을 만들거나 연다. relink 이거나 비어 있는 마을은 Art/Restore 그림으로 다시 채운다.</summary>
        public static RestoreArtSet EnsureArtSet(bool relink)
        {
            var set = AssetDatabase.LoadAssetAtPath<RestoreArtSet>(ArtSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<RestoreArtSet>();
                AssetDatabase.CreateAsset(set, ArtSetPath);
            }

            var spritePaths = AssetDatabase.FindAssets("t:Sprite", new[] { RestoreArtFolder })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Distinct()
                .OrderBy(p => System.IO.Path.GetFileName(p), System.StringComparer.Ordinal)
                .ToList();

            foreach (var kv in VillageArtPrefix)
            {
                var entry = set.Get(kv.Key);
                if (entry == null)
                {
                    entry = new RestoreArtSet.VillageArt { villageId = kv.Key };
                    set.villages.Add(entry);
                }
                if (!relink && entry.stageLayers.Any(s => s != null)) continue;

                entry.stageLayers = spritePaths
                    .Where(p => System.IO.Path.GetFileName(p).StartsWith(kv.Value, System.StringComparison.Ordinal))
                    .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p))
                    .Where(s => s != null)
                    .ToList();
            }

            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        /// <summary>SafeAreaRoot 아래에 복구 영역과 스킵 탭 영역을 만든다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static RestoreSceneView AddToScene(Scene scene, RestoreArtSet artSet)
        {
            Transform root = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                var fitter = go.GetComponentInChildren<SafeAreaFitter>(true);
                if (fitter != null)
                {
                    root = fitter.transform;
                    break;
                }
            }
            if (root == null)
            {
                Debug.LogError("[CatMergeTown] SafeAreaRoot 가 없다. CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것");
                return null;
            }

            var area = FindOrCreate(root, AreaObjectName);
            area.anchorMin = AnchorMin;
            area.anchorMax = AnchorMax;
            area.offsetMin = area.offsetMax = Vector2.zero;
            area.pivot = new Vector2(0.5f, 0.5f);

            var view = area.GetComponent<RestoreSceneView>();
            if (view == null) view = area.gameObject.AddComponent<RestoreSceneView>();
            view.ArtSet = artSet;

            // 복구 완료 연출 중에만 켜지는 전체 화면 탭 영역 (투명, 맨 위)
            var overlay = FindOrCreate(root, SkipOverlayName);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.SetAsLastSibling();
            var img = overlay.GetComponent<Image>();
            if (img == null) img = overlay.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            var button = overlay.GetComponent<Button>();
            if (button == null) button = overlay.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            overlay.gameObject.SetActive(false);
            view.SkipOverlay = button;

            EditorUtility.SetDirty(view);
            return view;
        }

        private static RectTransform FindOrCreate(Transform root, string name)
        {
            var existing = root.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = root.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            return rt;
        }
    }
}
