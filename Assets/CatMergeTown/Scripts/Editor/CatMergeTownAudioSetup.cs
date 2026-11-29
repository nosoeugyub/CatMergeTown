using System.Collections.Generic;
using CatMergeTown.Audio;
using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 연출 이펙트·사운드 연결 (T-026).
    /// 메뉴: CatMergeTown/Setup/Add Audio And Fx To Main Scene
    /// - 설정 에셋 Data/AudioFxConfig.asset 을 만들고 ART-13 이펙트(Art/Effects/fx_*)·ART-14 사운드(Art/Audio/sfx_*, bgm_*)를 넣는다.
    /// - 메인 씬 루트에 GameAudio 오브젝트(GameAudioDirector)를 두고 보드 화면·로비·타이틀·오프닝을 연결한다.
    /// 에디터를 열 때 메인 씬에 없으면 자동으로 한 번 추가한다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownAudioSetup
    {
        public const string ConfigPath = CatMergeTownDataAssets.DataFolder + "/AudioFxConfig.asset";
        public const string ObjectName = "GameAudio";

        private const string AutoSessionKey = "CatMergeTown.AudioSetupChecked";
        private const string ArtRoot = CatMergeTownSceneBuilder.Root + "/Art/";

        /// <summary>효과음 이벤트 → Art/Audio 파일 이름.</summary>
        public static readonly Dictionary<SfxEvent, string> SfxFiles = new Dictionary<SfxEvent, string>
        {
            { SfxEvent.Button, "sfx_click" },
            { SfxEvent.Merge, "sfx_merge" },
            { SfxEvent.Produce, "sfx_produce" },
            { SfxEvent.Deliver, "sfx_deliver" },
            { SfxEvent.RestoreStage, "sfx_restore" },
            { SfxEvent.AugmentSelect, "sfx_augment" },
        };

        public const string LobbyBgmFile = "bgm_lobby";
        public const string VillageBgmFile = "bgm_village";

        // 다른 화면 자동 추가(보드 HUD·증강 화면·로비 등) 다음에 실행한다.
        static CatMergeTownAudioSetup()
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

            bool hasDirector = false, hasSettings = false;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.GetComponentInChildren<GameAudioDirector>(true) != null) hasDirector = true;
                if (go.GetComponentInChildren<SettingsScreenView>(true) != null) hasSettings = true;
            }
            bool has = hasDirector && hasSettings;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 연출 이펙트·사운드(GameAudio)를 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Audio And Fx To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            EnsureConfig(rebuild: true);
            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var director = AddToScene(scene);
            if (director == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = director.gameObject;
            Debug.Log($"[CatMergeTown] 연출 이펙트·사운드 연결: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>메인 씬 루트에 GameAudioDirector 를 두고(있으면 재사용) 설정·화면을 연결한다.</summary>
        public static GameAudioDirector AddToScene(Scene scene)
        {
            GameAudioDirector director = null;
            BoardScreenController screen = null;
            LobbyScreenView lobby = null;
            TitleScreenView title = null;
            OpeningView opening = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (director == null) director = go.GetComponentInChildren<GameAudioDirector>(true);
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (lobby == null) lobby = go.GetComponentInChildren<LobbyScreenView>(true);
                if (title == null) title = go.GetComponentInChildren<TitleScreenView>(true);
                if (opening == null) opening = go.GetComponentInChildren<OpeningView>(true);
            }

            if (director == null)
            {
                var go = new GameObject(ObjectName);
                SceneManager.MoveGameObjectToScene(go, scene);
                director = go.AddComponent<GameAudioDirector>();
            }

            director.Config = EnsureConfig();
            director.Screen = screen;
            director.Lobby = lobby;
            director.Title = title;
            director.Opening = opening;
            EditorUtility.SetDirty(director);

            AddSettingsScreen(screen, lobby);
            return director;
        }

        public const string SettingsObjectName = "Settings";

        /// <summary>설정 화면(소리 끄기, T-046)을 캔버스 바로 아래 전체 화면 오브젝트로 둔다 (있으면 아트만 다시 맞춘다).</summary>
        public static SettingsScreenView AddSettingsScreen(BoardScreenController screen, LobbyScreenView lobby)
        {
            Transform canvas = null;
            if (lobby != null) canvas = lobby.transform.parent;
            if (canvas == null && screen != null) canvas = screen.transform.parent != null ? screen.transform.parent : screen.transform;
            if (canvas == null)
            {
                Debug.LogWarning("[CatMergeTown] 캔버스를 찾지 못해 설정 화면을 넣지 못했다");
                return null;
            }

            var existing = canvas.Find(SettingsObjectName);
            var go = existing != null ? existing.gameObject : new GameObject(SettingsObjectName, typeof(RectTransform));
            go.layer = canvas.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var view = go.GetComponent<SettingsScreenView>();
            if (view == null) view = go.AddComponent<SettingsScreenView>();
            view.ButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + "UI/ui_btn_secondary.png");
            view.PanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + "UI/ui_panel.png"); // T-073: 설정 상자 틀 (Sliced)
            rt.SetAsLastSibling(); // 그리는 순서는 Canvas sortingOrder(80)가 정한다
            EditorUtility.SetDirty(view);
            return view;
        }

        /// <summary>설정 에셋을 만든다. 이미 있으면 비어 있는 클립·그림만 채운다 (rebuild = 기본값으로 모두 다시 넣음).</summary>
        public static AudioFxConfig EnsureConfig(bool rebuild = false)
        {
            CatMergeTownSceneBuilder.EnsureFolders();
            var config = AssetDatabase.LoadAssetAtPath<AudioFxConfig>(ConfigPath);
            bool created = config == null;
            if (created)
            {
                config = ScriptableObject.CreateInstance<AudioFxConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            Fill(config, overwrite: created || rebuild);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        /// <summary>효과음 6종·BGM 2곡·이펙트 4종 기본값을 넣는다.</summary>
        public static void Fill(AudioFxConfig config, bool overwrite)
        {
            foreach (var pair in SfxFiles)
            {
                var entry = config.GetSfx(pair.Key);
                if (entry == null)
                {
                    entry = new AudioFxConfig.SfxEntry { evt = pair.Key };
                    config.sfx.Add(entry);
                }
                if (overwrite || entry.clip == null) entry.clip = LoadClip(pair.Value);
            }
            if (overwrite || config.lobbyBgm == null) config.lobbyBgm = LoadClip(LobbyBgmFile);
            if (overwrite || config.villageBgm == null) config.villageBgm = LoadClip(VillageBgmFile);

            // 이펙트 기본값 (그림 이름은 ART-13 결과물). 길이·크기는 에셋에서 조정한다.
            SetFx(config, overwrite, FxEvent.MergePop, new[] { "fx_ring", "fx_sparkle" }, 0.35f, 1.4f, 0.5f, 1.3f, 30f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.Produce, new[] { "fx_poof" }, 0.3f, 1.2f, 0.6f, 1.2f, 0f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.Deliver, new[] { "fx_heart" }, 0.8f, 0.5f, 0.8f, 1.2f, 0f, new Vector2(0f, 0.2f));
            SetFx(config, overwrite, FxEvent.RestoreStage, new[] { "fx_star", "fx_leaf" }, 1.0f, 0.6f, 0.5f, 1.5f, 45f, Vector2.zero);
        }

        private static void SetFx(AudioFxConfig config, bool overwrite, FxEvent evt, string[] sprites, float sec, float size,
            float startScale, float endScale, float spin, Vector2 offset)
        {
            var entry = config.GetFx(evt);
            bool isNew = entry == null;
            if (isNew)
            {
                entry = new AudioFxConfig.FxEntry { evt = evt };
                config.fx.Add(entry);
            }
            bool missingArt = entry.sprites == null || entry.sprites.TrueForAll(s => s == null);
            if (overwrite || isNew || missingArt)
            {
                entry.sprites = new List<Sprite>();
                foreach (var name in sprites)
                {
                    var s = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + "Effects/" + name + ".png");
                    if (s != null) entry.sprites.Add(s);
                }
            }
            if (!overwrite && !isNew) return;
            entry.tint = Color.white;
            entry.durationSec = sec;
            entry.sizeScale = size;
            entry.startScale = startScale;
            entry.endScale = endScale;
            entry.spinDeg = spin;
            entry.offset = offset;
        }

        private static AudioClip LoadClip(string file) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(ArtRoot + "Audio/" + file + ".wav");
    }
}
