using System;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// CatMergeTown 전용 폴더 구조와 메인 씬을 만든다.
    /// 메뉴: CatMergeTown/Setup/Create Folders + Main Scene
    /// 씬이 없으면 에디터 로드 시 한 번 자동으로 만든다 (열린 씬에 저장 안 된 변경이 없을 때만).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownSceneBuilder
    {
        public const string Root = "Assets/CatMergeTown";
        public const string ScenePath = Root + "/Scenes/CatMergeTown_Main.unity";
        public const string ConfigPath = Root + "/Data/ScreenLayoutConfig.asset";

        public const string CanvasName = "UICanvas";
        public const string SafeAreaRootName = "SafeAreaRoot";

        // 결과물 폴더 구조. 스크립트·테스트 폴더는 이미 소스로 존재한다.
        private static readonly string[] Folders =
        {
            Root + "/Scenes",
            Root + "/Data",
            Root + "/Prefabs",
            Root + "/Art",
            Root + "/Art/UI",
            Root + "/Audio",
        };

        private const string AutoBuildSessionKey = "CatMergeTown.AutoBuildChecked";

        static CatMergeTownSceneBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfMissing;
        }

        private static void AutoBuildIfMissing()
        {
            if (SessionState.GetBool(AutoBuildSessionKey, false)) return;
            SessionState.SetBool(AutoBuildSessionKey, true);

            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.Log("[CatMergeTown] 메인 씬이 없습니다. 메뉴 CatMergeTown/Setup/Create Folders + Main Scene 을 실행하세요.");
                    return;
                }
            }

            Build(openAfterBuild: true);
        }

        [MenuItem("CatMergeTown/Setup/Create Folders + Main Scene")]
        public static void BuildFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(openAfterBuild: true);
        }

        [MenuItem("CatMergeTown/Open Main Scene")]
        public static void OpenMainScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                BuildFromMenu();
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        /// <summary>
        /// 씬의 보드 화면 안전 영역 루트(이름 SafeAreaRoot 인 SafeAreaFitter)를 찾는다.
        /// T-047 부터 다른 화면 루트 패널(Title·Lobby 등)에도 SafeAreaFitter 가 붙으므로 "첫 SafeAreaFitter" 로 찾으면 안 된다.
        /// 이름이 같은 것이 없으면 null.
        /// </summary>
        public static SafeAreaFitter FindSafeAreaRoot(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                foreach (var fitter in go.GetComponentsInChildren<SafeAreaFitter>(true))
                    if (fitter.name == SafeAreaRootName) return fitter;
            return null;
        }

        public static void EnsureFolders()
        {
            foreach (var folder in Folders)
            {
                if (AssetDatabase.IsValidFolder(folder)) continue;
                int slash = folder.LastIndexOf('/');
                AssetDatabase.CreateFolder(folder.Substring(0, slash), folder.Substring(slash + 1));
            }
        }

        public static ScreenLayoutConfig EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<ScreenLayoutConfig>(ConfigPath);
            if (config != null) return config;

            config = ScriptableObject.CreateInstance<ScreenLayoutConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        /// <summary>폴더·설정 에셋·메인 씬을 만든다. 이미 있는 씬은 덮어쓴다.</summary>
        public static void Build(bool openAfterBuild)
        {
            EnsureFolders();
            var config = EnsureConfig();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            CreateEventSystem();
            CreateCanvas(config);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[CatMergeTown] 메인 씬 생성: {ScenePath}");

            if (!openAfterBuild)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        // 로딩 씬 조립(CatMergeTownSceneAssembler)도 같은 카메라·EventSystem 을 쓴다 (T-064).
        internal static GameObject CreateCamera()
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            go.AddComponent<AudioListener>();
            return go;
        }

        internal static GameObject CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();

            // Input System 패키지가 있으면 그 UI 모듈을, 없으면 기본 모듈을 쓴다.
            // (어셈블리 직접 참조를 피하려고 이름으로 찾는다)
            var inputSystemModule = Type.GetType(
                "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSystemModule != null)
            {
                var module = go.AddComponent(inputSystemModule);
                // 기본 UI 입력 액션을 연결한다 (액션 에셋이 비어 있으면 입력이 동작하지 않음).
                inputSystemModule.GetMethod("AssignDefaultActions")?.Invoke(module, null);
            }
            else
                go.AddComponent<StandaloneInputModule>();
            return go;
        }

        private static void CreateCanvas(ScreenLayoutConfig config)
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) canvasGo.layer = uiLayer;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            ScreenLayoutApplier.ApplyTo(scaler, config);
            canvasGo.AddComponent<GraphicRaycaster>();

            var applier = canvasGo.AddComponent<ScreenLayoutApplier>();
            applier.Config = config;

            var rootGo = new GameObject(SafeAreaRootName, typeof(RectTransform));
            rootGo.layer = canvasGo.layer;
            var rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.SetParent(canvasGo.transform, false);
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootGo.AddComponent<SafeAreaFitter>();
        }
    }
}
