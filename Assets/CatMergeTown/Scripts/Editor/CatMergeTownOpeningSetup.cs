using CatMergeTown.Hud;
using CatMergeTown.Lobby;
using CatMergeTown.Opening;
using CatMergeTown.Save;
using CatMergeTown.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 오프닝 (T-023) 을 메인 씬에 넣고, 대본 에셋(OpeningScript)을 만든다.
    /// 메뉴: CatMergeTown/Setup/Add Opening To Main Scene
    /// - 캔버스 바로 아래 전체 화면 오브젝트 Opening(OpeningView). 화면은 플레이 시 코드가 만든다.
    /// - OpeningScript: 안 A 5컷 대본(T-081) + 컷 그림(Art/Opening·보드 배경)·보리 표정. 그림 파일이 없으면 그 장면은 텍스트로 나온다.
    ///   에셋의 대본 판(scriptVersion)이 오래되었으면 에디터를 열 때 새 대본으로 바꾼다.
    /// - T-062: 캐릭터 그림 세트(Data/CharacterSpriteSet.asset)를 Art/Characters 파일 이름({id}_{이름}_{표정})으로 채워 대본에 연결한다.
    ///   컷의 cast·speakerId·expression 은 DefaultPages 대본 판 5 에 들어 있다.
    /// 에디터를 열 때 한 번 자동으로 확인한다 (마을 완료 화면 셋업 다음).
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownOpeningSetup
    {
        public const string ObjectName = "Opening";
        public const string ScriptPath = CatMergeTownDataAssets.DataFolder + "/OpeningScript.asset";

        private const string AutoSessionKey = "CatMergeTown.OpeningSceneChecked";
        private const string ArtRoot = "Assets/CatMergeTown/Art/";

        /// <summary>천둥 효과음 파일 자리 (T-083). 아직 없다 — 있으면 셋업이 OpeningScript.thunderClip 에 연결한다.</summary>
        public const string ThunderClipPath = ArtRoot + "Audio/sfx_thunder.wav";

        // 장면 순서대로 컷 그림 (안 A 5컷, T-078~T-080·T-068) — 없으면 null 로 두고 텍스트 오프닝.
        private static readonly string[] CutPaths =
        {
            "Opening/opening_0_storm_night",
            "Opening/opening_1_태풍지난바닷가",
            "Opening/opening_2b_moka_arrive",
            "Opening/opening_3_보리의부탁",
            null, // 컷 5: 보드 배경 컷 — 그림은 BoardBackgroundSet 주소로 에셋 저장소에서 얻는다 (T-054, 직접 참조 안 함)
        };

        // 컷 그림이 없을 때 장면별 스탠딩 (T-032·T-033). 내레이션 장면은 없음.
        private static readonly string[] PortraitPaths =
        {
            null,
            null,
            "Characters/PC01_모카_놀람",
            "Characters/N01_보리_기본",
            null,
        };

        /// <summary>보드 배경 컷(⑤)이 그리는 마을 = 튜토리얼 마을 (마을 1, T-084).</summary>
        public static string BoardVillageId => TutorialScript.DefaultInstance.villageId;

        /// <summary>첫 생산기 반짝임 그림 (T-041).</summary>
        private const string SparklePath = "Effects/fx_sparkle";

        // 컷 4 (index 3) 보리 대사 2줄의 표정: 기본 → 웃음.
        private const int BoriPageIndex = 3;
        private static readonly string[] BoriLinePortraits =
        {
            "Characters/N01_보리_기본",
            "Characters/N01_보리_웃음",
        };

        // 마을 완료 화면 셋업(delayCall 7번) 다음에 실행한다.
        static CatMergeTownOpeningSetup()
        {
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
                                            UpgradeScriptIfOld();
                                            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) return;
                                            EnsureInMainScene();
                                        };
        }

        /// <summary>이미 있는 OpeningScript.asset 의 대본 판이 오래되었으면 새 대본·그림으로 바꾼다 (T-081). 에셋이 없으면 아무것도 안 한다.</summary>
        public static void UpgradeScriptIfOld()
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(ScriptPath);
            if (asset == null || asset.scriptVersion >= OpeningScript.CurrentScriptVersion) return;
            EnsureScript(false);
            Debug.Log($"[CatMergeTown] 오프닝 대본을 판 {OpeningScript.CurrentScriptVersion} (안 A 5컷) 으로 바꿨다");
        }

        public static void EnsureInMainScene()
        {
            var scene = SceneManager.GetSceneByPath(CatMergeTownSceneBuilder.ScenePath);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (wasOpen && scene.isDirty) return;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Additive);

            bool has = false;
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponentInChildren<OpeningView>(true) != null) has = true;

            if (!has && AddToScene(scene, EnsureScript(false)) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 오프닝을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Opening To Main Scene")]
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
            Debug.Log($"[CatMergeTown] 오프닝 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>OpeningScript 에셋을 만들거나 연다. relink 이거나 새로 만들었으면 대사·그림을 다시 채운다.</summary>
        public static OpeningScript EnsureScript(bool relink)
        {
            var asset = AssetDatabase.LoadAssetAtPath<OpeningScript>(ScriptPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<OpeningScript>();
                AssetDatabase.CreateAsset(asset, ScriptPath);
                relink = true;
            }

            // 대본 판이 오래되었으면(예: T-023 3장면) 안 A 5컷 대본으로 새로 채운다 (T-081).
            if (asset.scriptVersion < OpeningScript.CurrentScriptVersion) relink = true;
            if (relink || asset.pages == null || asset.pages.Count == 0) asset.pages = OpeningScript.DefaultPages();
            asset.scriptVersion = OpeningScript.CurrentScriptVersion;
            for (int i = 0; i < asset.pages.Count; i++)
            {
                var page = asset.pages[i];
                if (i < CutPaths.Length && CutPaths[i] != null && (relink || page.cut == null)) page.cut = Load(CutPaths[i]);
                if (i < PortraitPaths.Length && PortraitPaths[i] != null && (relink || page.portrait == null))
                    page.portrait = Load(PortraitPaths[i]);
                if (i == BoriPageIndex && page.lines != null)
                    for (int l = 0; l < page.lines.Count && l < BoriLinePortraits.Length; l++)
                        if (relink || page.lines[l].portrait == null) page.lines[l].portrait = Load(BoriLinePortraits[l]);
            }
            // 보드로 이어지기 (T-084): 보드 화면과 같은 배경 세트를 쓴다.
            // T-054: 보드 배경 그림은 Addressables(마을 그룹)에 있으므로 컷에 직접 넣지 않는다 (cut 은 비워 둠 → BoardBackgroundSet 주소로 그린다).
            var backgrounds = AssetDatabase.LoadAssetAtPath<BoardBackgroundSet>(CatMergeTownBoardBackgroundSetup.BackgroundSetPath);
            if (backgrounds == null) backgrounds = CatMergeTownBoardBackgroundSetup.EnsureBackgroundSet();
            asset.boardBackgrounds = backgrounds;
            foreach (var page in asset.pages)
                if (page != null && page.useBoardBackground && page.cut != null && CatMergeTownAddressablesUsage.IsRuntimeLoaded(page.cut))
                    page.cut = null;
            if (relink || asset.sparkleSprite == null) asset.sparkleSprite = Load(SparklePath);
            // 캐릭터 스탠딩 애니메이션 (T-062): 컷 cast 의 캐릭터·표정 → Art/Characters 그림
            if (relink || asset.characters == null) asset.characters = EnsureCharacterSet();
            if (asset.characterMotion == null) asset.characterMotion = new CharacterMotionSettings();

            if (relink || asset.textBoxSprite == null) asset.textBoxSprite = Load("UI/ui_panel");
            if (relink || asset.buttonSprite == null) asset.buttonSprite = Load("UI/ui_btn_secondary");
            // 천둥 효과음 자리 (T-083): 파일이 생기면 연결, 없으면 null → 소리 없이 번쩍임만.
            if (relink || asset.thunderClip == null) asset.thunderClip = AssetDatabase.LoadAssetAtPath<AudioClip>(ThunderClipPath);

            WarnIfCutOffSpec(asset);

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        // ───────── 캐릭터 스프라이트 세트 (T-062) ─────────

        public const string CharacterSetPath = CatMergeTownDataAssets.DataFolder + "/CharacterSpriteSet.asset";
        public const string CharactersFolder = ArtRoot + "Characters";

        /// <summary>그림 파일 이름 규칙: {id}_{이름}_{표정}.png (예: PC01_모카_놀람, N01_보리_웃음).</summary>
        private static readonly System.Text.RegularExpressions.Regex CharacterFile =
            new System.Text.RegularExpressions.Regex("^(PC\\d+|N\\d+)_(.+)_([^_]+)$");

        /// <summary>
        /// Data/CharacterSpriteSet.asset 을 만들거나 열고 Art/Characters 그림으로 다시 채운다.
        /// 파일 이름 끝 표정 글자(기본·웃음·놀람·곤란)를 모르면 경고만 남기고 건너뛴다.
        /// </summary>
        [MenuItem("CatMergeTown/Setup/Relink Character Sprites")]
        public static void RelinkCharacterSpritesMenu()
        {
            var set = EnsureCharacterSet();
            Selection.activeObject = set;
            Debug.Log($"[CatMergeTown] 캐릭터 그림 세트: {set.characters.Count}명 ({CharacterSetPath})");
        }

        public static CharacterSpriteSet EnsureCharacterSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<CharacterSpriteSet>(CharacterSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CharacterSpriteSet>();
                AssetDatabase.CreateAsset(set, CharacterSetPath);
            }
            set.characters = new System.Collections.Generic.List<CharacterSpriteSet.Entry>();
            var guids = AssetDatabase.IsValidFolder(CharactersFolder)
                ? AssetDatabase.FindAssets("t:Sprite", new[] { CharactersFolder })
                : new string[0];
            var paths = new System.Collections.Generic.List<string>();
            foreach (var g in guids) paths.Add(AssetDatabase.GUIDToAssetPath(g));
            paths.Sort(System.StringComparer.Ordinal);
            foreach (var path in paths)
            {
                var m = CharacterFile.Match(System.IO.Path.GetFileNameWithoutExtension(path));
                if (!m.Success) continue;
                if (!CharacterExpressions.TryParseSuffix(m.Groups[3].Value, out var expression))
                {
                    Debug.LogWarning($"[CatMergeTown] 캐릭터 그림 표정 글자를 모른다 (기본·웃음·놀람·곤란): {path}");
                    continue;
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;
                string id = m.Groups[1].Value;
                var entry = set.Find(id);
                if (entry == null)
                {
                    entry = new CharacterSpriteSet.Entry { characterId = id, displayName = m.Groups[2].Value };
                    set.characters.Add(entry);
                }
                entry.Set(expression, sprite);
            }
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }

        /// <summary>오프닝 컷 규격 (규격표 §5): 세로 전체 화면 1080 x 1920.</summary>
        public static readonly Vector2Int CutSize = new Vector2Int(1080, 1920);

        /// <summary>Art/Opening 컷 그림이 비었거나 1080x1920 이 아니면 경고를 남긴다 (T-086). 보드 배경 컷은 보드 배경 규격이라 빼고 본다.</summary>
        private static void WarnIfCutOffSpec(OpeningScript asset)
        {
            for (int i = 0; i < asset.pages.Count; i++)
            {
                var page = asset.pages[i];
                if (page == null || page.useBoardBackground) continue;
                if (page.cut == null)
                {
                    Debug.LogWarning($"[CatMergeTown] 오프닝 컷 {i + 1} 그림이 없어 텍스트로 나온다 ({(i < CutPaths.Length ? CutPaths[i] : "-")})");
                    continue;
                }
                var tex = page.cut.texture;
                if (tex != null && (tex.width != CutSize.x || tex.height != CutSize.y))
                    Debug.LogWarning($"[CatMergeTown] 오프닝 컷 {i + 1} 그림 크기 {tex.width}x{tex.height} ≠ 규격 {CutSize.x}x{CutSize.y} ({AssetDatabase.GetAssetPath(page.cut)})");
            }
        }

        /// <summary>캔버스 아래에 Opening 오브젝트를 만들고 참조를 맞춘다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static OpeningView AddToScene(Scene scene, OpeningScript script)
        {
            BoardScreenController screen = null;
            GameSaveBootstrap boot = null;
            TitleScreenView title = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (screen == null) screen = go.GetComponentInChildren<BoardScreenController>(true);
                if (boot == null) boot = go.GetComponentInChildren<GameSaveBootstrap>(true);
                if (title == null) title = go.GetComponentInChildren<TitleScreenView>(true);
            }
            if (title == null)
            {
                CatMergeTownLobbySceneSetup.AddToScene(scene, CatMergeTownLobbySceneSetup.EnsureLayout(false));
                foreach (var go in scene.GetRootGameObjects())
                {
                    if (boot == null) boot = go.GetComponentInChildren<GameSaveBootstrap>(true);
                    if (title == null) title = go.GetComponentInChildren<TitleScreenView>(true);
                }
            }
            if (boot == null || boot.Screen == null)
            {
                Debug.LogError("[CatMergeTown] 보드 화면·기기 저장(GameSave)이 없어 오프닝을 넣지 못했다");
                return null;
            }
            if (screen == null) screen = boot.Screen;

            var safeRoot = screen.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;
            var source = CatMergeTownDataAssets.EnsureAssets();

            var existing = canvas.Find(ObjectName);
            var obj = existing != null ? existing.gameObject : new GameObject(ObjectName, typeof(RectTransform));
            obj.layer = canvas.gameObject.layer;
            var rt = obj.GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);

            var view = obj.GetComponent<OpeningView>();
            if (view == null) view = obj.AddComponent<OpeningView>();
            view.Boot = boot;
            view.Title = title;
            view.Script = script;
            view.Config = source != null ? source.config : null;
            // 오프닝 다음 화면(ExitScreen) 확인용 (T-084). 없으면 플레이 시 씬에서 찾는다.
            foreach (var go in scene.GetRootGameObjects())
            {
                if (view.Lobby == null) view.Lobby = go.GetComponentInChildren<LobbyScreenView>(true);
                if (view.Tutorial == null) view.Tutorial = go.GetComponentInChildren<TutorialGuideView>(true);
            }
            EditorUtility.SetDirty(view);

            // 그리는 순서는 Canvas sortingOrder (완료 60 < 오프닝 95 < 타이틀 100). 계층에서는 타이틀 바로 앞에 둔다.
            if (title != null && title.transform.parent == canvas) rt.SetSiblingIndex(title.transform.GetSiblingIndex());
            else rt.SetAsLastSibling();
            return view;
        }

        private static Sprite Load(string relativeNoExt) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relativeNoExt + ".png");
    }
}
