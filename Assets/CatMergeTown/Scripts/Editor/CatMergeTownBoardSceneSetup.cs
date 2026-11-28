using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 메인 씬의 SafeAreaRoot 아래에 머지 보드(BoardView)를 넣는다 (T-005).
    /// 메뉴: CatMergeTown/Setup/Add Merge Board To Main Scene
    /// 칸·조각은 플레이 시 BoardView 가 데이터로 만든다 → 씬에는 빈 영역 1개만 저장된다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownBoardSceneSetup
    {
        public const string BoardObjectName = "MergeBoard";

        private const string AutoSessionKey = "CatMergeTown.BoardSceneChecked.v2"; // v2: 생산기 컨트롤러 추가 (T-008)

        // 메인 씬은 있는데 보드가 없으면 에디터 로드 시 한 번 넣는다.
        // 메인 씬을 Additive 로 열어 고치고 닫으므로 지금 열린 씬은 건드리지 않는다.
        static CatMergeTownBoardSceneSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return;
                EnsureBoardInMainScene();
            };
        }

        /// <summary>메인 씬에 보드가 없으면 추가하고 저장한다. 이미 열려 있고 저장 안 된 변경이 있으면 건너뛴다.</summary>
        public static void EnsureBoardInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<BoardGeneratorController>(true) != null) has = true; // T-008: 보드 + 생산기 처리

            if (!has && AddToScene(scene, CatMergeTownDataAssets.EnsureAssets()) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[CatMergeTown] 메인 씬에 머지 보드를 추가했다: {BoardObjectName}");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        // 보드 영역 = 화면 아래쪽 (레벨 §4 "보드는 화면 아래쪽, 위쪽에 마을 대표 장소").
        // 칸 크기는 BoardGridLayout 이 영역에 맞춰 정하므로 여기서는 영역만 잡는다.
        private static readonly Vector2 AnchorMin = new Vector2(0f, 0f);
        private static readonly Vector2 AnchorMax = new Vector2(1f, 0.62f);

        [MenuItem("CatMergeTown/Setup/Add Merge Board To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var source = CatMergeTownDataAssets.EnsureAssets();
            var view = AddToScene(scene, source);
            if (view == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = view.gameObject;
            Debug.Log($"[CatMergeTown] 머지 보드 추가: {CatMergeTownSceneBuilder.ScenePath} / {BoardObjectName}");
        }

        /// <summary>씬의 SafeAreaRoot 아래에 보드를 만든다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static BoardView AddToScene(Scene scene, GameDataSource source)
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

            var existing = root.Find(BoardObjectName);
            GameObject boardGo = existing != null
                ? existing.gameObject
                : new GameObject(BoardObjectName, typeof(RectTransform));
            boardGo.layer = root.gameObject.layer;

            var rt = boardGo.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = AnchorMin;
            rt.anchorMax = AnchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            var view = boardGo.GetComponent<BoardView>();
            if (view == null) view = boardGo.AddComponent<BoardView>(); // ?? 는 Unity 가짜 null 때문에 쓰지 않는다
            view.DataSource = source;
            EditorUtility.SetDirty(view);

            // 생산기 탭(M3) 처리
            if (boardGo.GetComponent<BoardGeneratorController>() == null)
                boardGo.AddComponent<BoardGeneratorController>();
            return view;
        }
    }
}
