using CatMergeTown.Board;
using CatMergeTown.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 메인 씬의 머지 보드 바로 위에 마을 인벤토리 패널(VillageInventoryPanel)을 넣는다 (T-011).
    /// 메뉴: CatMergeTown/Setup/Add Village Inventory To Main Scene
    /// 칸·버튼·확인 팝업은 플레이 시 패널이 만든다 → 씬에는 빈 영역 1개만 저장된다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownInventorySceneSetup
    {
        public const string PanelObjectName = "VillageInventory";

        private const string AutoSessionKey = "CatMergeTown.InventorySceneChecked";

        // 보드 영역(0~0.62) 바로 위 띠. 기획서에 위치 지정이 없어 보드 위에 붙인다.
        private static readonly Vector2 AnchorMin = new Vector2(0f, 0.62f);
        private static readonly Vector2 AnchorMax = new Vector2(1f, 0.70f);

        // 메인 씬에 보드는 있는데 인벤토리가 없으면 에디터 로드 시 한 번 넣는다 (보드 자동 추가 다음에 실행).
        static CatMergeTownInventorySceneSetup()
        {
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

        /// <summary>메인 씬에 인벤토리 패널이 없으면 추가하고 저장한다. 이미 열려 있고 저장 안 된 변경이 있으면 건너뛴다.</summary>
        public static void EnsureInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<VillageInventoryPanel>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[CatMergeTown] 메인 씬에 마을 인벤토리를 추가했다: {PanelObjectName}");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Village Inventory To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var panel = AddToScene(scene);
            if (panel == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = panel.gameObject;
            Debug.Log($"[CatMergeTown] 마을 인벤토리 추가: {CatMergeTownSceneBuilder.ScenePath} / {PanelObjectName}");
        }

        /// <summary>보드와 같은 부모(SafeAreaRoot) 아래에 패널을 만든다. 보드가 없으면 먼저 넣는다. 이미 있으면 설정만 맞춘다.</summary>
        public static VillageInventoryPanel AddToScene(Scene scene)
        {
            BoardView board = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                board = go.GetComponentInChildren<BoardView>(true);
                if (board != null) break;
            }
            if (board == null) board = CatMergeTownBoardSceneSetup.AddToScene(scene, CatMergeTownDataAssets.EnsureAssets());
            if (board == null) return null;

            var root = board.transform.parent;
            var existing = root.Find(PanelObjectName);
            GameObject panelGo = existing != null
                ? existing.gameObject
                : new GameObject(PanelObjectName, typeof(RectTransform));
            panelGo.layer = root.gameObject.layer;

            var rt = panelGo.GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.anchorMin = AnchorMin;
            rt.anchorMax = AnchorMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            panelGo.transform.SetAsLastSibling(); // 꺼내려고 끄는 아이템이 보드 위에 그려지게

            var panel = panelGo.GetComponent<VillageInventoryPanel>();
            if (panel == null) panel = panelGo.AddComponent<VillageInventoryPanel>();
            panel.Board = board;
            // T-073: 패널·칸·버튼·팝업 틀 (모두 9-slice → Sliced)
            panel.SetArt(LoadUi("ui_panel"), LoadUi("ui_slot"), LoadUi("ui_btn_secondary"), LoadUi("ui_btn_primary"), LoadUi("ui_popup"));
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static Sprite LoadUi(string name)
        {
            var path = CatMergeTownSceneBuilder.Root + "/Art/UI/" + name + ".png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) Debug.LogWarning($"[CatMergeTown] 인벤토리 UI 그림이 없다: {path}");
            return sprite;
        }
    }
}
