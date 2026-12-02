using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Save;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 타이틀·로비 화면 (T-021) 을 메인 씬에 넣고, 화면 배치 에셋(LobbyLayout)을 만든다.
    /// 메뉴: CatMergeTown/Setup/Add Title And Lobby To Main Scene
    /// - 캔버스 바로 아래 전체 화면 오브젝트 2개: Lobby(LobbyScreenView), Title(TitleScreenView). 화면은 플레이 시 코드가 만든다.
    /// - LobbyLayout: Art/Lobby 지도·핀(T-037), 나비 스탠딩(T-034), 버튼(T-038) 을 연결하고 마을 핀 위치를 넣는다.
    /// 에디터를 열 때 한 번 자동으로 확인한다 (기기 저장 셋업 다음).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownLobbySceneSetup
    {
        public const string LobbyObjectName = "Lobby";
        public const string TitleObjectName = "Title";
        public const string LayoutPath = CatMergeTownDataAssets.DataFolder + "/LobbyLayout.asset";

        private const string AutoSessionKey = "CatMergeTown.LobbySceneChecked";
        private const string ArtRoot = "Assets/CatMergeTown/Art/";

        // 로비 지도 = 강으로 나뉜 5지역·최대 20마을 섬 (Tools/Blender/island_b.py → Art/Lobby/lobby_world.jpg 8192, 끌어서 둘러본다).
        // 마을 핀 위치 = 렌더할 때 계산한 구역 중심 (lobby_pins.txt, 왼쪽 아래 0,0). 남쪽 해안 = 마을 1 빵집 항구, 동쪽 언덕 = 마을 2 과수원.
        // 예전 손그림 지도는 Lobby/lobby_map (핀: V01 0.174,0.365 / V02 0.41,0.517).
        private const string MapArt = "Lobby/lobby_world";
        private static readonly (string id, Vector2 pos)[] DefaultPins =
        {
            ("V01", new Vector2(0.5715f, 0.3049f)), // island_b.py 8192 렌더 lobby_pins.txt 와 같게 (빌드 전 다시 연결해도 안 밀리게)
            ("V02", new Vector2(0.4506f, 0.3031f)),
        };

        // 기기 저장 셋업(delayCall 5번) 다음에 실행한다.
        static CatMergeTownLobbySceneSetup()
        {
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
                if (go.GetComponentInChildren<LobbyScreenView>(true) != null) has = true;

            if (!has && AddToScene(scene, EnsureLayout(false)) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 타이틀·로비 화면을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Title And Lobby To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var lobby = AddToScene(scene, EnsureLayout(true));
            if (lobby == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = lobby.gameObject;
            Debug.Log($"[CatMergeTown] 타이틀·로비 화면 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>LobbyLayout 에셋을 만들거나 연다. relink 이거나 비어 있으면 그림·핀 위치를 다시 채운다.</summary>
        public static LobbyLayout EnsureLayout(bool relink)
        {
            var layout = AssetDatabase.LoadAssetAtPath<LobbyLayout>(LayoutPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<LobbyLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
                relink = true;
            }

            if (relink || layout.mapSprite == null) layout.mapSprite = Load(MapArt);
            if (relink || layout.pinOpen == null) layout.pinOpen = Load("Lobby/pin_now");
            if (relink || layout.pinCompleted == null) layout.pinCompleted = Load("Lobby/pin_done");
            if (relink || layout.pinLocked == null) layout.pinLocked = Load("Lobby/pin_lock");
            if (relink || layout.guideSprite == null) layout.guideSprite = Load("Characters/N09_나비_기본");
            if (relink || layout.buttonSprite == null) layout.buttonSprite = Load("UI/ui_btn_primary");

            foreach (var (id, pos) in DefaultPins)
            {
                var pin = layout.GetPin(id);
                if (pin == null) layout.pins.Add(new LobbyLayout.VillagePin { villageId = id, mapPosition = pos });
                else if (relink) pin.mapPosition = pos;
            }

            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
            return layout;
        }

        /// <summary>캔버스 아래에 Lobby·Title 오브젝트를 만들고 참조를 맞춘다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static LobbyScreenView AddToScene(Scene scene, LobbyLayout layout)
        {
            BoardScreenController screen = null;
            GameSaveBootstrap boot = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (boot == null) boot = go.GetComponentInChildren<GameSaveBootstrap>(true);
            }
            if (boot == null) boot = CatMergeTownSaveSetup.AddToScene(scene);
            if (boot == null || boot.Screen == null)
            {
                Debug.LogError("[CatMergeTown] 보드 화면·기기 저장(GameSave)이 없어 로비를 넣지 못했다");
                return null;
            }
            if (screen == null) screen = boot.Screen;

            var safeRoot = screen.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;
            var source = CatMergeTownDataAssets.EnsureAssets();

            var lobbyRt = FindOrCreate(canvas, LobbyObjectName);
            var lobby = lobbyRt.GetComponent<LobbyScreenView>();
            if (lobby == null) lobby = lobbyRt.gameObject.AddComponent<LobbyScreenView>();
            lobby.Boot = boot;
            lobby.Screen = screen;
            lobby.Layout = layout;
            lobby.Config = source != null ? source.config : null;
            EditorUtility.SetDirty(lobby);

            var titleRt = FindOrCreate(canvas, TitleObjectName);
            var title = titleRt.GetComponent<TitleScreenView>();
            if (title == null) title = titleRt.gameObject.AddComponent<TitleScreenView>();
            title.Layout = layout;
            // T-066: 시작 버튼은 만들지 않는다 (화면 아무 곳 터치). 예전에 저장된 버튼이 있으면 지운다.
            CatMergeTownSceneAssembler.RemoveStartButtons(titleRt);
            EditorUtility.SetDirty(title);

            // 그리는 순서는 각 화면의 Canvas sortingOrder 가 정한다 (로비 50 < 타이틀 100). 계층에서도 맨 뒤에 둔다.
            lobbyRt.SetAsLastSibling();
            titleRt.SetAsLastSibling();

            // 로비 화면이 LobbyRequested 를 받으므로 "로비 없이 다음 마을 바로 시작" 임시 동작은 끈다.
            boot.StartNextVillageWithoutLobby = false;
            EditorUtility.SetDirty(boot);
            return lobby;
        }

        private static RectTransform FindOrCreate(Transform parent, string name)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        /// <summary>
        /// 그림 불러오기 (.png, 없으면 .jpg). 섬 지도(lobby_world)는 8192 라 .jpg 다.
        /// .png 만 찾으면 빌드 전 씬 조립(EnsureLayout(true))이 지도 참조를 비워 폰에서 지도가 안 보인다.
        /// </summary>
        public static Sprite Load(string relativeNoExt)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relativeNoExt + ext);
                if (s != null) return s;
            }
            Debug.LogError($"[CatMergeTown] 로비 그림 없음: {ArtRoot}{relativeNoExt}(.png/.jpg)");
            return null;
        }
    }
}
