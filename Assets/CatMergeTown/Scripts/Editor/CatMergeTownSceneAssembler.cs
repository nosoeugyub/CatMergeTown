using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Loading;
using CatMergeTown.Save;
using CatMergeTown.Startup;
using CatMergeTown.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 메인 씬 전체 조립: 작업마다 만든 "Setup/Add ... To Main Scene" 메뉴를 작업 순서대로 한 번에 실행한다.
    /// 각 단계는 이미 있으면 설정만 다시 맞추므로 여러 번 실행해도 된다.
    /// - 메뉴: CatMergeTown/Setup/Assemble Main Scene (All Steps)
    /// - 명령줄: -executeMethod CatMergeTown.Editor.CatMergeTownSceneAssembler.AssembleBatch
    /// - 빌드(CatMergeTownBuild)는 빌드 직전에 자동으로 실행한다.
    /// 새 화면을 추가하는 작업은 Steps 에 한 줄을 더한다.
    ///
    /// 로딩 씬 (T-064): 앱을 켜면 맨 처음 열리는 Loading.unity 도 조립한다 (메인 씬 Steps 가 모두 끝난 뒤 ExtraSceneSteps 로).
    /// 빌드 목록은 Loading(0번) → 메인 씬(1번) 순서로 맞춘다.
    /// - 메뉴: CatMergeTown/Setup/Assemble Loading Scene
    /// </summary>
    public static class CatMergeTownSceneAssembler
    {
        public const string LoadingScenePath = CatMergeTownSceneBuilder.Root + "/Scenes/Loading.unity";

        // 로딩 씬 루트 오브젝트 이름
        public const string LoadingCanvasName = "LoadingCanvas";
        public const string LoadingControllerName = "LoadingController";
        public const string LoadingCameraName = "Main Camera";
        public const string LoadingEventSystemName = "EventSystem";

        // 로딩 씬 UI 오브젝트 이름 (LoadingCanvas 아래)
        public const string LoadingBackgroundName = "Background";
        public const string LoadingLogoName = "Logo";
        public const string LoadingProgressBarName = "ProgressBar";
        public const string LoadingProgressFillName = "Fill";
        public const string LoadingProgressTextName = "ProgressText";

        // T-066: 터치하여 시작 · 안내 팝업 (시작 버튼은 만들지 않는다)
        public const string LoadingTouchPromptName = "TouchPrompt";
        public const string LoadingPopupName = "StartupPopup";
        public const string LoadingPopupPanelName = "Panel";
        public const string LoadingPopupMessageName = "Message";
        public const string LoadingRetryButtonName = "RetryButton";
        public const string LoadingStoreButtonName = "StoreButton";
        private const float TouchPromptTextSize = 56f;
        private const float PopupTextSize = 44f;
        private const float PopupButtonTextSize = 44f;
        private static readonly Color PopupDimColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color PopupPanelColor = new Color(1f, 0.97f, 0.90f, 1f);
        private static readonly Color PopupButtonColor = new Color(1f, 0.80f, 0.35f, 1f);

        /// <summary>로딩 씬 루트 오브젝트 이름 전체 (조립을 여러 번 해도 이름마다 1개).</summary>
        public static readonly string[] LoadingRootNames =
            { LoadingCameraName, LoadingEventSystemName, LoadingCanvasName, LoadingControllerName };

        private static readonly Color LoadingBackgroundColor = new Color(0.98f, 0.94f, 0.86f, 1f);

        // 시작(로딩) 화면 그림: 인트로와 같은 손그림 톤 (bg_board_village01 + 빵집항구 복구 디오라마 + 모카·보리 합성, 1080x2400).
        // Art/Loading 은 Addressables 규칙 밖이라 로딩 씬이 직접 참조해도 된다 (Addressables 를 읽기 전 화면).
        public const string LoadingBackgroundArtPath = "Assets/CatMergeTown/Art/Loading/loading_bg.png";
        public const string LoadingLogoArtPath = "Assets/CatMergeTown/Art/Loading/loading_logo.png";
        public const string LoadingBackgroundArtName = "Art";
        private static readonly Color LogoFallbackColor = new Color(0.95f, 0.70f, 0.45f, 1f);
        private static readonly Color ProgressTrackColor = new Color(0.35f, 0.22f, 0.12f, 0.45f);
        private static readonly Color ProgressFillColor = new Color(0.95f, 0.62f, 0.30f, 1f);
        private static readonly Color ProgressTextColor = new Color(0.35f, 0.25f, 0.18f, 1f);
        private static readonly Color TouchPromptColor = new Color(0.24f, 0.14f, 0.07f, 1f);
        private const float ProgressTextSize = 40f;

        private static readonly (string name, Action run)[] Steps =
        {
            ("씬·폴더", () => { if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null) CatMergeTownSceneBuilder.Build(openAfterBuild: true); }),
            ("시간 배율 설정", () => CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig()),
            ("데이터 에셋", CatMergeTownDataAssets.EnsureAssetsFromMenu),
            ("대사 에셋", CatMergeTownDialogueAssets.EnsureAssetsFromMenu),
            ("머지 보드", CatMergeTownBoardSceneSetup.AddToMainSceneFromMenu),
            ("보드 화면 HUD", CatMergeTownBoardScreenSetup.AddToMainSceneFromMenu),
            ("마을 인벤토리", CatMergeTownInventorySceneSetup.AddToMainSceneFromMenu),
            ("광고·에너지 바", CatMergeTownAdSceneSetup.AddToMainSceneFromMenu),
            ("증강 화면 프리팹", CatMergeTownAugmentScreenSetup.CreatePrefabFromMenu),
            ("증강 화면", CatMergeTownAugmentScreenSetup.AddToMainSceneFromMenu),
            ("복구 장면", CatMergeTownRestoreSceneSetup.AddToMainSceneFromMenu),
            ("기기 저장", CatMergeTownSaveSetup.AddToMainSceneFromMenu),
            ("타이틀·로비", CatMergeTownLobbySceneSetup.AddToMainSceneFromMenu),
            ("마을 완료 화면", CatMergeTownVillageCompleteSetup.AddToMainSceneFromMenu),
            ("오프닝", CatMergeTownOpeningSetup.AddToMainSceneFromMenu),
            ("주민 대사", CatMergeTownDialogueAssets.AddToMainSceneFromMenu),
            ("튜토리얼", CatMergeTownTutorialSetup.AddToMainSceneFromMenu),
            ("사운드·이펙트", CatMergeTownAudioSetup.AddToMainSceneFromMenu),
            ("UI 셰이더 연출", CatMergeTownUiFxSetup.RegisterShaderVariants), // 12-03 UIEffect 디졸브·광택 변형을 빌드에 포함
            // 마지막에 둔다: UICanvas 첫 자식(형제 순서 0)으로 다시 맞춘다 (T-067)
            ("보드 화면 배경", CatMergeTownBoardBackgroundSetup.AddToMainSceneFromMenu),
            // 저장된 Image 를 규격표 §3 에 맞춘다 (Border → Sliced, 아이콘 → Preserve Aspect). 형제 순서는 바꾸지 않는다 (T-073)
            ("Image 설정", CatMergeTownImageSettings.ApplyToMainSceneAndPrefabs),
            // 로딩 씬(T-064)은 메인 씬 단계가 아니므로 여기 넣지 않는다 — Assemble() 이 Steps 뒤에 따로 조립한다.
            // ("Image 설정" 이 마지막 단계여야 한다: ImageSettingsTests.Assembler_EndsWithImageSettingsStep)
        };

        /// <summary>메인 씬 단계(Steps) 다음에 실행하는 별도 씬 조립 단계.</summary>
        private static readonly (string name, Action run)[] ExtraSceneSteps =
        {
            ("로딩 씬", () => AssembleLoadingScene()),
        };

        [MenuItem("CatMergeTown/Setup/Assemble Main Scene (All Steps)", priority = 0)]
        public static void AssembleFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var ok = Assemble();
            EditorUtility.DisplayDialog("CatMergeTown", ok ? "메인 씬 조립 완료" : "메인 씬 조립 중 오류 — Console 을 확인하세요", "확인");
        }

        /// <summary>명령줄 실행용: 조립 후 Unity 를 종료한다 (성공 0, 실패 1).</summary>
        public static void AssembleBatch()
        {
            var ok = false;
            try { ok = Assemble(); }
            catch (Exception e) { Debug.LogError("[CMT-ASSEMBLE] 예외: " + e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>모든 단계를 실행하고 빌드 목록을 Loading(0) → 메인 씬(1) 으로 맞춘다. 핵심 오브젝트가 있으면 true.</summary>
        public static bool Assemble()
        {
            var failed = 0;
            foreach (var (name, run) in Steps.Concat(ExtraSceneSteps))
            {
                try
                {
                    // 앞 단계가 남긴 수정 사항을 먼저 저장 — 안 그러면 각 단계의 "저장할까요?" 창이
                    // batch 모드에서 자동 취소되어 그 단계가 아무것도 안 하고 끝난다.
                    EditorSceneManager.SaveOpenScenes();
                    run();
                    Debug.Log($"[CMT-ASSEMBLE] ✓ {name}");
                }
                catch (Exception e)
                {
                    failed++;
                    Debug.LogError($"[CMT-ASSEMBLE] ✗ {name}: {e}");
                }
            }
            AssetDatabase.SaveAssets();

            EnsureBuildSceneOrder();

            // 확인: 게임을 시작시키는 저장 부트스트랩이 씬에 있어야 한다
            var path = CatMergeTownSceneBuilder.ScenePath;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var boot = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameSaveBootstrap>(true)).FirstOrDefault();
            var roots = scene.GetRootGameObjects().Length;
            var loading = AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null;
            Debug.Log($"[CMT-ASSEMBLE] 결과: 실패 단계 {failed}개 · 루트 오브젝트 {roots}개 · GameSaveBootstrap {(boot != null ? "있음" : "없음")} · 로딩 씬 {(loading ? "있음" : "없음")}");
            return boot != null && loading;
        }

        // ───────── 빌드 씬 목록 ─────────

        /// <summary>
        /// 빌드 씬 목록을 Loading(0번, 켬) → 메인 씬(1번, 켬) → 그 밖의 씬(원래 순서·켬/끔 유지) 으로 맞춘다.
        /// 로딩 씬 파일이 아직 없으면 메인 씬을 0번에 둔다.
        /// </summary>
        public static void EnsureBuildSceneOrder()
        {
            var main = CatMergeTownSceneBuilder.ScenePath;
            var list = new List<EditorBuildSettingsScene>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null)
                list.Add(new EditorBuildSettingsScene(LoadingScenePath, true));
            list.Add(new EditorBuildSettingsScene(main, true));
            list.AddRange(EditorBuildSettings.scenes.Where(s => s.path != main && s.path != LoadingScenePath));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ───────── 로딩 씬 ─────────

        [MenuItem("CatMergeTown/Setup/Assemble Loading Scene", priority = 1)]
        public static void AssembleLoadingSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AssembleLoadingScene();
            EnsureBuildSceneOrder();
            EditorUtility.DisplayDialog("CatMergeTown", $"로딩 씬 조립 완료\n{LoadingScenePath}\n빌드 목록: Loading(0) → 메인 씬(1)", "확인");
        }

        /// <summary>
        /// Loading.unity 를 열어(없으면 새로 만들어) 오브젝트를 조립하고 저장한다. 여러 번 실행해도 루트 오브젝트는 이름마다 1개.
        /// 씬은 Single 로 열린 채 남는다.
        /// </summary>
        public static LoadingSceneView AssembleLoadingScene()
        {
            CatMergeTownSceneBuilder.EnsureFolders();
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingScenePath) != null
                ? EditorSceneManager.OpenScene(LoadingScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var view = BuildLoadingScene(scene);
            EditorSceneManager.SaveScene(scene, LoadingScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[CatMergeTown] 로딩 씬 조립: {LoadingScenePath}");
            return view;
        }

        /// <summary>
        /// 주어진 씬에 로딩 화면을 조립한다 (저장하지 않음). 이미 있는 오브젝트는 다시 쓰고 설정만 맞춘다.
        /// 로고 Image 에 이미 넣은 그림은 지우지 않는다.
        /// </summary>
        public static LoadingSceneView BuildLoadingScene(Scene scene)
        {
            if (!scene.IsValid()) throw new ArgumentException("씬이 유효하지 않다", nameof(scene));
            var config = CatMergeTownSceneBuilder.EnsureConfig();

            // 카메라·EventSystem
            if (FindSingleRoot(scene, LoadingCameraName) == null)
                SceneManager.MoveGameObjectToScene(CatMergeTownSceneBuilder.CreateCamera(), scene);
            if (FindSingleRoot(scene, LoadingEventSystemName) == null)
                SceneManager.MoveGameObjectToScene(CatMergeTownSceneBuilder.CreateEventSystem(), scene);
            // T-075: 켜진 AudioListener 정확히 1개 (카메라에). 로딩 씬엔 소리 내는 오브젝트를 두지 않는다 —
            // 메인 씬이 Single 로 열리며 이 씬은 통째로 내려가고, 메인 씬의 GameAudio 가 새로 재생을 맡는다.
            CatMergeTownAudioSetup.EnsureSingleListener(scene);

            // Canvas (메인 씬과 같은 1080×1920 기준)
            var canvasGo = FindSingleRoot(scene, LoadingCanvasName);
            if (canvasGo == null)
            {
                canvasGo = new GameObject(LoadingCanvasName, typeof(RectTransform));
                SceneManager.MoveGameObjectToScene(canvasGo, scene);
            }
            SetUiLayer(canvasGo);
            var canvas = GetOrAdd<Canvas>(canvasGo);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetOrAdd<CanvasScaler>(canvasGo);
            ScreenLayoutApplier.ApplyTo(scaler, config);
            GetOrAdd<GraphicRaycaster>(canvasGo);
            GetOrAdd<ScreenLayoutApplier>(canvasGo).Config = config;

            // 배경 (안전 영역 밖까지 채움). T-066: 화면 아무 곳 터치를 받는다 (시작 버튼 없음)
            var background = Child(canvasGo.transform, LoadingBackgroundName, Vector2.zero, Vector2.one);
            CmtImage.CreateSolidImage(background, LoadingBackgroundColor).raycastTarget = true;
            var tapArea = GetOrAdd<TapAnywhere>(background.gameObject);
            background.SetSiblingIndex(0);
            RemoveStartButtons(canvasGo.transform);

            // 배경 그림: 화면을 비율 유지로 꽉 채운다 (넘치는 쪽은 잘림). 그림이 없으면 단색 바탕만.
            var bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LoadingBackgroundArtPath);
            var bgArt = Child(background, LoadingBackgroundArtName, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            var fitter = GetOrAdd<AspectRatioFitter>(bgArt.gameObject);
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = bgSprite != null ? bgSprite.rect.width / bgSprite.rect.height : 9f / 16f;
            var bgImg = CmtImage.CreateIconImage(bgArt.gameObject, bgSprite, Color.clear);
            bgImg.raycastTarget = false;

            // 안전 영역 루트 (T-047)
            var safe = Child(canvasGo.transform, CatMergeTownSceneBuilder.SafeAreaRootName, Vector2.zero, Vector2.one);
            GetOrAdd<SafeAreaFitter>(safe.gameObject);

            // 로고 (그림이 아직 없으면 대체 색 칸)
            var logoRect = Child(safe, LoadingLogoName, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.82f));
            var logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LoadingLogoArtPath);
            var oldLogo = logoRect.GetComponent<Image>();
            if (logoSprite == null && oldLogo != null) logoSprite = oldLogo.sprite;
            var logo = CmtImage.CreateIconImage(logoRect.gameObject, logoSprite, LogoFallbackColor);
            logo.raycastTarget = false;

            // 진행 바: 트랙 + 채움 막대 (anchorMax.x = 진행률)
            var bar = Child(safe, LoadingProgressBarName, new Vector2(0.15f, 0.07f), new Vector2(0.85f, 0.09f)); // 12-02: 그림(마을 디오라마)을 가리지 않게 아래로
            CmtImage.CreateSolidImage(bar, ProgressTrackColor).raycastTarget = false;
            var fill = Child(bar, LoadingProgressFillName, Vector2.zero, new Vector2(0f, 1f));
            CmtImage.CreateSolidImage(fill, ProgressFillColor).raycastTarget = false;

            // 진행 문구
            var textRect = Child(safe, LoadingProgressTextName, new Vector2(0.1f, 0.095f), new Vector2(0.9f, 0.145f));
            TMP_Text text = CmtText.Add(textRect.gameObject, "", ProgressTextSize, ProgressTextColor);

            // "화면을 터치하여 시작" 깜빡임 문구 (검증이 끝나기 전에는 꺼 둔다, T-066)
            var promptRect = Child(safe, LoadingTouchPromptName, new Vector2(0.1f, 0.15f), new Vector2(0.9f, 0.21f));
            TMP_Text prompt = CmtText.Add(promptRect.gameObject, "화면을 터치하여 시작", TouchPromptTextSize, TouchPromptColor);
            prompt.fontStyle = FontStyles.Bold; // 손그림 배경(풀밭) 위에서도 읽히게 진한 갈색 굵게 + 흰 테두리
            CmtText.SetOutline(prompt, Color.white, 0.3f);
            CmtText.SetOutline(text, Color.white, 0.25f);

            // 검증 실패·업데이트 필요 안내 팝업 (다시 시도 / 스토어 이동), 처음에는 꺼 둔다
            var layout = AssetDatabase.LoadAssetAtPath<CatMergeTown.Lobby.LobbyLayout>(CatMergeTownSceneBuilder.Root + "/Data/LobbyLayout.asset");
            var buttonSprite = layout != null ? layout.buttonSprite : null;
            var popup = Child(canvasGo.transform, LoadingPopupName, Vector2.zero, Vector2.one);
            CmtImage.CreateSolidImage(popup, PopupDimColor).raycastTarget = true; // 뒤쪽 터치 막기
            popup.SetAsLastSibling();
            var panel = Child(popup, LoadingPopupPanelName, new Vector2(0.08f, 0.33f), new Vector2(0.92f, 0.67f));
            CmtImage.CreateSlicedImage(panel, null, PopupPanelColor);
            var messageRect = Child(panel, LoadingPopupMessageName, new Vector2(0.06f, 0.38f), new Vector2(0.94f, 0.94f));
            TMP_Text message = CmtText.Add(messageRect.gameObject, "", PopupTextSize, ProgressTextColor);
            var retry = PopupButton(panel, LoadingRetryButtonName, new Vector2(0.06f, 0.08f), new Vector2(0.48f, 0.30f), buttonSprite, "다시 시도");
            var store = PopupButton(panel, LoadingStoreButtonName, new Vector2(0.52f, 0.08f), new Vector2(0.94f, 0.30f), buttonSprite, "스토어 이동");

            var view = GetOrAdd<LoadingSceneView>(canvasGo);
            view.Bind(logo, fill, text);
            view.BindTouchAndPopup(tapArea, prompt, popup.gameObject, message, retry, store);
            view.SetProgress(0f);
            EditorUtility.SetDirty(view);

            // 시작 검증 → 터치 대기 → 메인 씬 (T-066)
            var controllerGo = FindSingleRoot(scene, LoadingControllerName);
            if (controllerGo == null)
            {
                controllerGo = new GameObject(LoadingControllerName);
                SceneManager.MoveGameObjectToScene(controllerGo, scene);
            }
            var runner = GetOrAdd<StartupRunner>(controllerGo);
            var dataSource = AssetDatabase.LoadAssetAtPath<GameDataSource>(CatMergeTownDataAssets.DataSourcePath);
            if (dataSource == null) dataSource = CatMergeTownDataAssets.EnsureAssets();
            var so = new SerializedObject(runner);
            so.FindProperty("dataSource").objectReferenceValue = dataSource;
            so.FindProperty("runOnStart").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            var controller = GetOrAdd<LoadingFlowController>(controllerGo);
            controller.Bind(runner, view);
            EditorUtility.SetDirty(controller);

            EditorSceneManager.MarkSceneDirty(scene);
            return view;
        }

        // ───────── 도우미 ─────────

        /// <summary>팝업 버튼 (틀 그림 + 글자). 이미 있으면 다시 맞춘다. onClick 은 실행 시 LoadingFlowController 가 붙인다.</summary>
        private static Button PopupButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Sprite sprite, string label)
        {
            var rt = Child(parent, name, anchorMin, anchorMax);
            var img = CmtImage.CreateSlicedImage(rt, sprite, PopupButtonColor);
            var btn = GetOrAdd<Button>(rt.gameObject);
            btn.targetGraphic = img;
            var labelRect = Child(rt, "Label", Vector2.zero, Vector2.one);
            CmtText.Add(labelRect.gameObject, label, PopupButtonTextSize, ProgressTextColor);
            return btn;
        }

        /// <summary>예전 시작 버튼이 남아 있으면 지운다 (T-066: 화면 터치로 시작).</summary>
        public static int RemoveStartButtons(Transform root)
        {
            if (root == null) return 0;
            var old = root.GetComponentsInChildren<Transform>(true).Where(t => t != root && t.name == StartButtonName).ToList();
            foreach (var t in old) if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject);
            return old.Count;
        }

        /// <summary>예전 시작 버튼 오브젝트 이름 (T-021). 조립 결과에 있으면 안 된다.</summary>
        public const string StartButtonName = "StartButton";

        /// <summary>이름이 같은 루트 오브젝트를 찾고, 2개 이상이면 첫 번째만 남기고 지운다.</summary>
        private static GameObject FindSingleRoot(Scene scene, string name)
        {
            var found = scene.GetRootGameObjects().Where(g => g.name == name).ToList();
            for (int i = 1; i < found.Count; i++) UnityEngine.Object.DestroyImmediate(found[i]);
            return found.Count > 0 ? found[0] : null;
        }

        /// <summary>이름이 같은 자식 RectTransform 을 다시 쓰거나 새로 만들고, 앵커를 맞춘다 (여백 0).</summary>
        private static RectTransform Child(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var t = parent.Find(name);
            RectTransform rt;
            if (t == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                rt = go.GetComponent<RectTransform>();
                rt.SetParent(parent, false);
            }
            else
            {
                rt = t as RectTransform;
                if (rt == null) rt = t.gameObject.AddComponent<RectTransform>();
            }
            SetUiLayer(rt.gameObject);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        private static void SetUiLayer(GameObject go)
        {
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) go.layer = uiLayer;
        }
    }
}
