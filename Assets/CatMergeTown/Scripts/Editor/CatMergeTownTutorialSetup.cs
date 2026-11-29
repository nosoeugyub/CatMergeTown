using CatMergeTown.Augments;
using CatMergeTown.Hud;
using CatMergeTown.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 마을 1 튜토리얼·입장 안내 (T-025) 를 메인 씬에 넣고, 문구 에셋(TutorialScript)을 만든다.
    /// 메뉴: CatMergeTown/Setup/Add Tutorial To Main Scene
    /// - 캔버스 바로 아래 전체 화면 오브젝트 TutorialGuide(TutorialGuideView). 보드 화면(SafeAreaRoot) 위, 증강 화면 아래에 둔다.
    /// - TutorialScript: 레벨 §5 문구 기본값 + 안내 상자 그림(ui_panel).
    /// 에디터를 열 때 한 번 자동으로 확인한다 (오프닝 셋업 다음).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownTutorialSetup
    {
        public const string ObjectName = "TutorialGuide";
        public const string ScriptPath = CatMergeTownDataAssets.DataFolder + "/TutorialScript.asset";

        private const string AutoSessionKey = "CatMergeTown.TutorialSceneChecked";
        private const string PanelSpritePath = "Assets/CatMergeTown/Art/UI/ui_panel.png";

        // 오프닝 셋업(delayCall 8번) 다음에 실행한다.
        static CatMergeTownTutorialSetup()
        {
            EditorApplication.delayCall += () =>
                EditorApplication.delayCall += () =>
                    EditorApplication.delayCall += () =>
                        EditorApplication.delayCall += () =>
                            EditorApplication.delayCall += () =>
                                EditorApplication.delayCall += () =>
                                    EditorApplication.delayCall += () =>
                                        EditorApplication.delayCall += () =>
                                            EditorApplication.delayCall += () =>
                                            {
                                                if (SessionState.GetBool(AutoSessionKey, false)) return;
                                                SessionState.SetBool(AutoSessionKey, true);
                                                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                                                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return;
                                                EnsureInMainScene();
                                            };
        }

        public static void EnsureInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<TutorialGuideView>(true) != null) has = true;

            if (!has && AddToScene(scene, EnsureScript(false)) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 튜토리얼 안내를 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Tutorial To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var view = AddToScene(scene, EnsureScript(true));
            if (view == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = view.gameObject;
            Debug.Log($"[CatMergeTown] 튜토리얼 안내 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>TutorialScript 에셋을 만들거나 연다. reset 이거나 새로 만들었으면 기본 문구·그림을 다시 채운다.</summary>
        public static TutorialScript EnsureScript(bool reset)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TutorialScript>(ScriptPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<TutorialScript>();
                AssetDatabase.CreateAsset(asset, ScriptPath);
                reset = true;
            }
            if (reset || asset.entryHints == null || asset.entryHints.Count == 0) asset.entryHints = TutorialScript.DefaultEntryHints();
            if (reset || asset.boxSprite == null) asset.boxSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelSpritePath);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        /// <summary>캔버스 아래에 TutorialGuide 오브젝트를 만들고 참조를 맞춘다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static TutorialGuideView AddToScene(Scene scene, TutorialScript script)
        {
            BoardScreenController screen = null;
            AugmentSelectionView augment = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (augment == null) augment = go.GetComponentInChildren<AugmentSelectionView>(true);
            }
            if (screen == null)
            {
                Debug.LogError("[CatMergeTown] 보드 화면(BoardScreenController)이 없어 튜토리얼 안내를 넣지 못했다");
                return null;
            }

            var safeRoot = screen.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;

            var existing = canvas.Find(ObjectName);
            var obj = existing != null ? existing.gameObject : new GameObject(ObjectName, typeof(RectTransform));
            obj.layer = canvas.gameObject.layer;
            var rt = obj.GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            var view = obj.GetComponent<TutorialGuideView>();
            if (view == null) view = obj.AddComponent<TutorialGuideView>();
            view.Controller = screen;
            view.AugmentView = augment;
            view.Script = script;
            EditorUtility.SetDirty(view);

            // 보드 화면 위, 증강 화면 아래 (증강 화면이 열리면 안내는 숨는다).
            if (augment != null && augment.transform.parent == canvas)
            {
                int augIndex = augment.transform.GetSiblingIndex();
                int myIndex = rt.GetSiblingIndex();
                rt.SetSiblingIndex(myIndex < augIndex ? augIndex - 1 : augIndex);
            }
            else if (safeRoot.parent == canvas)
            {
                rt.SetSiblingIndex(safeRoot.GetSiblingIndex() + 1);
            }
            return view;
        }
    }
}
