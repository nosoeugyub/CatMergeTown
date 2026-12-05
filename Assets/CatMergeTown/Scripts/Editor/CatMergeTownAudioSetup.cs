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

            bool hasDirector = false, hasSettings = false, sourcesBound = false;
            foreach (var go in scene.GetRootGameObjects())
            {
                var d = go.GetComponentInChildren<GameAudioDirector>(true);
                if (d != null)
                {
                    hasDirector = true;
                    sourcesBound = d.SerializedSfxSource != null && d.SerializedBgmSource != null;
                }
                if (go.GetComponentInChildren<SettingsScreenView>(true) != null) hasSettings = true;
            }
            // T-075: AudioSource 연결·Listener 1개도 맞아야 한다 (옛 씬이면 다시 조립)
            bool has = hasDirector && hasSettings && sourcesBound && CountActiveListeners(scene) == 1;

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
            BindAudioSources(director);
            EditorUtility.SetDirty(director);

            EnsureSingleListener(scene);
            AddSettingsScreen(screen, lobby);
            return director;
        }

        // ───────── T-075: AudioSource 연결 · AudioListener 1개 ─────────

        /// <summary>
        /// GameAudio 오브젝트에 효과음·배경음 AudioSource 2개를 두고(있으면 재사용) 디렉터에 연결한다.
        /// 음소거 끔 · 볼륨 1 · 자동 재생 끔 · 2D 로 맞춘다. 씬마다 1개(메인 씬)만 두고 DontDestroyOnLoad 는 쓰지 않는다
        /// (로딩 씬 → 메인 씬은 Single 로 넘어가며 로딩 씬에는 소리를 내는 오브젝트가 없다).
        /// </summary>
        public static void BindAudioSources(GameAudioDirector director)
        {
            var go = director.gameObject;
            var sfx = director.SerializedSfxSource;
            var bgm = director.SerializedBgmSource;
            if (sfx != null && sfx.gameObject != go) sfx = null;
            if (bgm != null && bgm.gameObject != go) bgm = null;
            if (sfx != null && ReferenceEquals(sfx, bgm)) bgm = null;

            var existing = new List<AudioSource>(go.GetComponents<AudioSource>());
            existing.Remove(sfx);
            existing.Remove(bgm);
            if (sfx == null) sfx = Take(existing, go);
            if (bgm == null) bgm = Take(existing, go);
            // 남는 AudioSource 는 지운다 (재생기는 2개만 쓴다)
            foreach (var extra in existing) Object.DestroyImmediate(extra);

            foreach (var (src, loop) in new[] { (sfx, false), (bgm, true) })
            {
                src.enabled = true;
                AudioSourceSoundPlayer.Prepare(src, loop);
                src.volume = 1f;
                src.clip = null;
                EditorUtility.SetDirty(src);
            }
            director.BindSources(sfx, bgm);
            EditorUtility.SetDirty(director);
        }

        private static AudioSource Take(List<AudioSource> pool, GameObject go)
        {
            if (pool.Count == 0) return go.AddComponent<AudioSource>();
            var s = pool[0];
            pool.RemoveAt(0);
            return s;
        }

        /// <summary>씬 안에서 켜져 있고(enabled) 활성 오브젝트에 붙은 AudioListener 수.</summary>
        public static int CountActiveListeners(Scene scene)
        {
            int n = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var l in root.GetComponentsInChildren<AudioListener>(true))
                    if (l.enabled && l.gameObject.activeInHierarchy) n++;
            return n;
        }

        /// <summary>
        /// 씬에 켜진 AudioListener 를 정확히 1개 둔다 (T-075). MainCamera 태그 카메라에 붙은 것을 우선 남기고 나머지는 지운다.
        /// 하나도 없으면 활성 카메라(없으면 첫 카메라)에 붙인다. 카메라도 없으면 아무것도 하지 않고 false.
        /// </summary>
        public static bool EnsureSingleListener(Scene scene)
        {
            var all = new List<AudioListener>();
            var cameras = new List<Camera>();
            foreach (var root in scene.GetRootGameObjects())
            {
                all.AddRange(root.GetComponentsInChildren<AudioListener>(true));
                cameras.AddRange(root.GetComponentsInChildren<Camera>(true));
            }

            AudioListener keep = null;
            int Score(AudioListener l) =>
                (l.gameObject.activeInHierarchy ? 4 : 0) + (l.CompareTag("MainCamera") ? 2 : 0) + (l.GetComponent<Camera>() != null ? 1 : 0);
            foreach (var l in all)
                if (keep == null || Score(l) > Score(keep)) keep = l;

            if (keep == null || !keep.gameObject.activeInHierarchy)
            {
                Camera host = cameras.Find(c => c.gameObject.activeInHierarchy && c.CompareTag("MainCamera"));
                if (host == null) host = cameras.Find(c => c.gameObject.activeInHierarchy);
                if (host == null) return false;
                keep = host.GetComponent<AudioListener>();
                if (keep == null) keep = host.gameObject.AddComponent<AudioListener>();
            }

            keep.enabled = true;
            EditorUtility.SetDirty(keep);
            foreach (var l in all)
                if (l != null && l != keep) Object.DestroyImmediate(l);
            EditorSceneManager.MarkSceneDirty(scene);
            return CountActiveListeners(scene) == 1;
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
                // T-054: 클립을 직접 참조하지 않고 Addressables 주소(= 파일 이름)만 넣는다
                if (overwrite || string.IsNullOrEmpty(entry.clipKey)) entry.clipKey = ClipKey(pair.Value);
            }
            if (overwrite || string.IsNullOrEmpty(config.lobbyBgmKey)) config.lobbyBgmKey = ClipKey(LobbyBgmFile);
            if (overwrite || string.IsNullOrEmpty(config.villageBgmKey)) config.villageBgmKey = ClipKey(VillageBgmFile);

            // 이펙트 기본값 (그림 이름은 ART-13 결과물). 길이·크기는 에셋에서 조정한다.
            SetFx(config, overwrite, FxEvent.MergePop, new[] { "fx_ring", "fx_sparkle" }, 0.35f, 1.4f, 0.5f, 1.3f, 30f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.Produce, new[] { "fx_poof" }, 0.3f, 1.2f, 0.6f, 1.2f, 0f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.Deliver, new[] { "fx_heart" }, 0.8f, 0.5f, 0.8f, 1.2f, 0f, new Vector2(0f, 0.2f));
            SetFx(config, overwrite, FxEvent.RestoreStage, new[] { "fx_star", "fx_leaf" }, 1.0f, 0.6f, 0.5f, 1.5f, 45f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.CellUnlockDust, new[] { "fx_poof", "fx_poof" }, 0.45f, 1.5f, 0.6f, 1.6f, 20f, Vector2.zero);
            SetFx(config, overwrite, FxEvent.CellUnlockLeaves, new[] { "fx_leaf", "fx_leaf" }, 0.6f, 1.2f, 0.6f, 1.4f, 90f, Vector2.zero);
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

        /// <summary>Art/Audio/{file}.wav 가 있으면 그 주소(= file), 없으면 null.</summary>
        private static string ClipKey(string file) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(ArtRoot + "Audio/" + file + ".wav") != null ? file : null;
    }
}
