using System.IO;
using CatMergeTown.Ads;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 기기 로컬 저장·복원 (T-019).
    /// - CatMergeTown/Setup/Add Save Bootstrap To Main Scene: 메인 씬에 GameSave 오브젝트(GameSaveBootstrap)를 넣고 보드·화면 참조를 연결한다.
    ///   에디터를 열 때 한 번 자동으로 확인한다 (다른 셋업 다음).
    /// - CatMergeTown/Save/Delete Save File: 저장 파일(save.json·.tmp·.bak)을 지운다 → 다음 실행은 첫 실행 상태.
    /// - CatMergeTown/Save/Open Save Folder: 저장 폴더를 연다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownSaveSetup
    {
        public const string ObjectName = "GameSave";
        private const string AutoSessionKey = "CatMergeTown.SaveBootstrapChecked";

        // 보드 화면 HUD 자동 추가(delayCall 4번) 다음에 실행한다.
        static CatMergeTownSaveSetup()
        {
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
                if (go.GetComponentInChildren<GameSaveBootstrap>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 기기 저장(GameSave)을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Save Bootstrap To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var boot = AddToScene(scene);
            if (boot == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = boot.gameObject;
            Debug.Log($"[CatMergeTown] 기기 저장(GameSave) 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>보드 화면(없으면 HUD 셋업으로 먼저 만든다)을 찾아 GameSave 오브젝트를 만들고 참조를 맞춘다.</summary>
        public static GameSaveBootstrap AddToScene(Scene scene)
        {
            BoardScreenController screen = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (screen != null) break;
            }
            if (screen == null) screen = CatMergeTownBoardScreenSetup.AddToScene(scene);
            if (screen == null || screen.Board == null) return null;

            GameSaveBootstrap boot = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                boot = go.GetComponentInChildren<GameSaveBootstrap>(true);
                if (boot != null) break;
            }
            if (boot == null)
            {
                var go = new GameObject(ObjectName);
                SceneManager.MoveGameObjectToScene(go, scene);
                boot = go.AddComponent<GameSaveBootstrap>();
            }

            boot.Board = screen.Board;
            boot.Screen = screen;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (boot.InventoryPanel == null) boot.InventoryPanel = go.GetComponentInChildren<VillageInventoryPanel>(true);
                if (boot.AdPopups == null) boot.AdPopups = go.GetComponentInChildren<AdPopupController>(true);
            }
            EditorUtility.SetDirty(boot);
            return boot;
        }

        [MenuItem("CatMergeTown/Save/Delete Save File")]
        private static void DeleteSaveFile()
        {
            new AtomicFileSaveStorage(GameSaveService.DefaultPath).Delete();
            Debug.Log($"[CatMergeTown] 저장 파일을 지웠다: {GameSaveService.DefaultPath} — 다음 실행은 첫 실행 상태");
        }

        [MenuItem("CatMergeTown/Save/Open Save Folder")]
        private static void OpenSaveFolder()
        {
            var dir = Path.GetDirectoryName(GameSaveService.DefaultPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(File.Exists(GameSaveService.DefaultPath) ? GameSaveService.DefaultPath : dir);
        }
    }
}
