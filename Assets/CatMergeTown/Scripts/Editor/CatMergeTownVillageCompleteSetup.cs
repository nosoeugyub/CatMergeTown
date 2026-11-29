using CatMergeTown.Ads;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Villages;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 마을 완료 화면 (T-022) 을 메인 씬에 넣는다.
    /// 메뉴: CatMergeTown/Setup/Add Village Complete Screen To Main Scene
    /// - 캔버스 바로 아래 전체 화면 오브젝트 VillageComplete(VillageCompleteScreenView). 화면은 플레이 시 코드가 만든다.
    /// - 보드 화면·광고 팝업·UI 아트(T-038/T-039)를 연결하고, 로비(LobbyScreenView.CompleteScreen)가 이 화면을 기다리게 한다.
    /// 에디터를 열 때 한 번 자동으로 확인한다 (타이틀·로비 셋업 다음).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownVillageCompleteSetup
    {
        public const string ObjectName = "VillageComplete";

        private const string AutoSessionKey = "CatMergeTown.VillageCompleteSceneChecked";
        private const string ArtRoot = "Assets/CatMergeTown/Art/";

        // 타이틀·로비 셋업(delayCall 6번) 다음에 실행한다.
        static CatMergeTownVillageCompleteSetup()
        {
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
                if (go.GetComponentInChildren<VillageCompleteScreenView>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 마을 완료 화면을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Village Complete Screen To Main Scene")]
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
            Debug.Log($"[CatMergeTown] 마을 완료 화면 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>캔버스 아래에 VillageComplete 오브젝트를 만들고 참조를 맞춘다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static VillageCompleteScreenView AddToScene(Scene scene)
        {
            BoardScreenController screen = null;
            AdPopupController ads = null;
            LobbyScreenView lobby = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (ads == null) ads = go.GetComponentInChildren<AdPopupController>(true);
                if (lobby == null) lobby = go.GetComponentInChildren<LobbyScreenView>(true);
            }
            if (screen == null)
            {
                Debug.LogError("[CatMergeTown] 보드 화면(BoardScreenController)이 없어 마을 완료 화면을 넣지 못했다");
                return null;
            }
            if (lobby == null)
            {
                lobby = CatMergeTownLobbySceneSetup.AddToScene(scene, CatMergeTownLobbySceneSetup.EnsureLayout(false));
                if (lobby == null) return null;
            }
            if (ads == null) Debug.LogWarning("[CatMergeTown] 광고 팝업(AdPopupController)이 없어 보상 2배 광고 버튼이 꺼진다");

            var safeRoot = screen.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;

            var existing = canvas.Find(ObjectName);
            var go2 = existing != null ? existing.gameObject : new GameObject(ObjectName, typeof(RectTransform));
            go2.layer = canvas.gameObject.layer;
            var rt = go2.GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            var view = go2.GetComponent<VillageCompleteScreenView>();
            if (view == null) view = go2.AddComponent<VillageCompleteScreenView>();
            view.Screen = screen;
            view.AdPopups = ads;
            // 골드·에너지 단독 아이콘 아트는 아직 없다 (ui_hud_gold/energy 는 HUD 바 전체) → 단색 아이콘.
            view.SetArt(Load("UI/ui_popup"), Load("UI/ui_btn_primary"), Load("UI/ui_btn_secondary"), Load("UI/ui_btn_disabled"),
                null, null);
            EditorUtility.SetDirty(view);

            lobby.CompleteScreen = view;
            EditorUtility.SetDirty(lobby);

            // 그리는 순서는 Canvas sortingOrder (로비 50 < 완료 60 < 타이틀 100). 계층에서는 로비 바로 뒤에 둔다.
            if (lobby.transform.parent == canvas) rt.SetSiblingIndex(lobby.transform.GetSiblingIndex() + 1);
            return view;
        }

        private static Sprite Load(string relativeNoExt) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relativeNoExt + ".png");
    }
}
