using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Hud;
using CatMergeTown.Restore;
using CatMergeTown.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 머지 보드 화면 배경 (T-067).
    /// - 에셋: BoardBackgroundSet (마을 ID → 배경 그림). 비어 있는 마을은 RestoreArtSet(Art/Restore) 의 그 마을 그림으로 채운다
    ///   (배경 1장이 있으면 그것, 없으면 복구 단계 0 그림). 보드 전용 배경(N5)이 나오면 에셋 칸만 바꾸면 된다.
    /// - 씬: UICanvas 의 첫 자식(형제 순서 0)에 화면 전체로 늘린 BoardBackground 를 넣는다 → SafeAreaRoot(보드·HUD) 보다 뒤에 그려진다.
    /// 메뉴: CatMergeTown/Setup/Add Board Background To Main Scene
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownBoardBackgroundSetup
    {
        public const string BackgroundObjectName = "BoardBackground";
        public const string BackgroundSetPath = CatMergeTownDataAssets.DataFolder + "/BoardBackgroundSet.asset";

        private const string AutoSessionKey = "CatMergeTown.BoardBackgroundChecked";

        // 보드·보드 화면 HUD 자동 추가 다음에 실행한다.
        static CatMergeTownBoardBackgroundSetup()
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

            bool has = scene.GetRootGameObjects().Any(go => go.GetComponentInChildren<BoardBackgroundView>(true) != null);
            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[CatMergeTown] 메인 씬에 보드 화면 배경을 추가했다: {BackgroundObjectName}");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Board Background To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var view = AddToScene(scene);
            if (view == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = view.gameObject;
            Debug.Log($"[CatMergeTown] 보드 화면 배경 추가: {CatMergeTownSceneBuilder.ScenePath} / {BackgroundObjectName}");
        }

        /// <summary>
        /// BoardBackgroundSet 에셋을 만들거나 연다. 배경은 첫 마을 것 1개만 두고 (12-12), 그림이 비어 있으면(또는 relink)
        /// Art/Restore 그림으로 채운다. 이미 넣어 둔 그림(N5 보드 전용 배경 등)은 relink 가 아니면 그대로 둔다.
        /// </summary>
        public static BoardBackgroundSet EnsureBackgroundSet(bool relink = false)
        {
            var set = AssetDatabase.LoadAssetAtPath<BoardBackgroundSet>(BackgroundSetPath);
            if (set == null)
            {
                CatMergeTownSceneBuilder.EnsureFolders();
                set = ScriptableObject.CreateInstance<BoardBackgroundSet>();
                AssetDatabase.CreateAsset(set, BackgroundSetPath);
            }

            var restoreArt = CatMergeTownRestoreSceneSetup.EnsureArtSet(false);
            foreach (var village in restoreArt.villages.Take(1))
            {
                if (village == null || string.IsNullOrEmpty(village.villageId)) continue;
                var entry = set.Get(village.villageId);
                if (entry == null)
                {
                    entry = new BoardBackgroundSet.VillageBackground { villageId = village.villageId };
                    set.villages.Add(entry);
                }
                // 보드 전용 배경(T-068 Art/Backgrounds)이 있으면 Art/Restore 임시 그림보다 우선한다.
                // T-054: 그림을 직접 참조하지 않고 Addressables 주소(= 파일 이름에서 확장자를 뺀 것)만 넣는다.
                var dedicated = LoadBoardBackground(village.villageId) != null
                    ? System.IO.Path.GetFileNameWithoutExtension(BoardBackgroundPath(village.villageId))
                    : null;
                bool has = !string.IsNullOrEmpty(entry.backgroundKey);
                bool isFallback = has && entry.backgroundKey != dedicated && IsRestoreKey(restoreArt, entry.backgroundKey);
                if (!relink && has && !(isFallback && dedicated != null)) continue;
                entry.backgroundKey = dedicated ?? DefaultBackgroundKey(restoreArt, village.villageId);
            }

            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        /// <summary>보드 전용 배경 경로 (T-068): 마을 ID V01 → Art/Backgrounds/bg_board_village01.png</summary>
        public static string BoardBackgroundPath(string villageId)
        {
            var digits = new string((villageId ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length == 0) return null;
            return CatMergeTownSceneBuilder.Root + "/Art/Backgrounds/bg_board_village" + int.Parse(digits).ToString("00") + ".png";
        }

        /// <summary>보드 전용 배경 그림. 없으면 null.</summary>
        public static Sprite LoadBoardBackground(string villageId)
        {
            var path = BoardBackgroundPath(villageId);
            return path == null ? null : AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Art/Restore 그림 중 보드 배경으로 쓸 것의 주소: 배경 1장이 있으면 그것, 없으면 복구 단계 0(복구 전) 그림.</summary>
        public static string DefaultBackgroundKey(RestoreArtSet restoreArt, string villageId)
        {
            var v = restoreArt != null ? restoreArt.Get(villageId) : null;
            if (v == null) return null;
            if (!string.IsNullOrEmpty(v.backgroundKey)) return v.backgroundKey;
            return restoreArt.GetStageLayerKey(villageId, 0);
        }

        private static bool IsRestoreKey(RestoreArtSet restoreArt, string key)
        {
            if (restoreArt == null) return false;
            foreach (var v in restoreArt.villages)
                if (v != null && (v.backgroundKey == key || (v.stageLayerKeys != null && v.stageLayerKeys.Contains(key))))
                    return true;
            return false;
        }

        /// <summary>UICanvas 첫 자식으로 배경을 만든다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static BoardBackgroundView AddToScene(Scene scene)
        {
            SafeAreaFitter fitter = CatMergeTownSceneBuilder.FindSafeAreaRoot(scene);
            BoardView board = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (board == null) board = go.GetComponentInChildren<BoardView>(true);
            }
            if (fitter == null || fitter.transform.parent == null)
            {
                Debug.LogError("[CatMergeTown] UICanvas/SafeAreaRoot 가 없다. CatMergeTown/Setup/Create Folders + Main Scene 을 먼저 실행할 것");
                return null;
            }
            if (board == null) board = CatMergeTownBoardSceneSetup.AddToScene(scene, CatMergeTownDataAssets.EnsureAssets());

            return AddToCanvas(fitter.transform.parent, board, EnsureBackgroundSet());
        }

        /// <summary>canvas 첫 자식(형제 순서 0)에 화면 전체로 늘린 배경을 만든다 (테스트에서도 쓴다).</summary>
        public static BoardBackgroundView AddToCanvas(Transform canvas, BoardView board, BoardBackgroundSet set)
        {
            var existing = canvas.Find(BackgroundObjectName);
            var go = existing != null ? existing.gameObject : new GameObject(BackgroundObjectName, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            // 배경은 노치·홈 바 아래까지 덮어야 하므로 안전 영역에 맞추지 않는다 (T-047).
            var strayFitter = go.GetComponent<SafeAreaFitter>();
            if (strayFitter != null) Object.DestroyImmediate(strayFitter);
            BoardBackgroundView.Stretch(rt);
            rt.SetAsFirstSibling(); // 보드·HUD(SafeAreaRoot) 보다 뒤

            var view = go.GetComponent<BoardBackgroundView>();
            if (view == null) view = go.AddComponent<BoardBackgroundView>();
            view.Board = board;
            view.Backgrounds = set;
            view.EnsureParts();
            // 에디터에서도 보드 시작 마을 배경이 보이게 미리 넣어 둔다 (플레이 시 마을이 바뀌면 다시 바뀐다).
            if (board != null) view.Show(board.VillageId);
            EditorUtility.SetDirty(view);
            if (view.Art != null) EditorUtility.SetDirty(view.Art);
            return view;
        }
    }
}
