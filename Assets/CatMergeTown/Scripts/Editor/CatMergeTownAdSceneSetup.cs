using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Generators;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 메인 씬에 광고 팝업(AdPopupController)과 에너지 바(EnergyBarView)를 넣는다 (T-017, M8).
    /// 메뉴: CatMergeTown/Setup/Add Ads And Energy Bar To Main Scene
    /// - 광고 팝업: 캔버스 바로 아래 전체 화면 (가짜 광고 화면이 화면 전체를 덮도록).
    /// - 에너지 바: SafeAreaRoot 맨 위 띠 (HUD 정식 배치 전 임시 위치).
    /// 팝업·버튼은 플레이 시 코드가 만든다 → 씬에는 빈 오브젝트 2개와 참조만 저장된다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownAdSceneSetup
    {
        public const string PopupObjectName = "AdPopups";
        public const string EnergyBarObjectName = "EnergyBar";

        private const string AutoSessionKey = "CatMergeTown.AdSceneChecked";
        private const string UiArtDir = "Assets/CatMergeTown/Art/UI/";

        // 상단 왼쪽 띠. 기획서에 정확한 위치가 없어 HUD(에너지·골드·복구율) 순서대로 왼쪽에 둔다.
        private static readonly Vector2 BarAnchorMin = new Vector2(0.02f, 0.945f);
        private static readonly Vector2 BarAnchorMax = new Vector2(0.40f, 0.995f);

        // 보드·인벤토리 자동 추가 다음에 실행한다.
        static CatMergeTownAdSceneSetup()
        {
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
                if (go.GetComponentInChildren<AdPopupController>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 광고 팝업·에너지 바를 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Ads And Energy Bar To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var popups = AddToScene(scene);
            if (popups == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = popups.gameObject;
            Debug.Log($"[CatMergeTown] 광고 팝업·에너지 바 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>보드(생산기 컨트롤러)를 찾아 광고 팝업과 에너지 바를 만든다. 이미 있으면 설정만 맞춘다.</summary>
        public static AdPopupController AddToScene(Scene scene)
        {
            BoardView board = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                board = go.GetComponentInChildren<BoardView>(true);
                if (board != null) break;
            }
            var source = CatMergeTownDataAssets.EnsureAssets();
            if (board == null) board = CatMergeTownBoardSceneSetup.AddToScene(scene, source);
            if (board == null) return null;

            var generators = board.GetComponent<BoardGeneratorController>();
            if (generators == null) generators = board.gameObject.AddComponent<BoardGeneratorController>();
            generators.AdButtonSprite = Load("ui_btn_primary"); // T-073: 생산기 안내의 광고 버튼 틀 (Sliced)
            EditorUtility.SetDirty(generators);

            var safeRoot = board.transform.parent;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;

            // 광고 팝업 (전체 화면, 맨 앞)
            var popupRt = FindOrCreate(canvas, PopupObjectName);
            popupRt.anchorMin = Vector2.zero;
            popupRt.anchorMax = Vector2.one;
            popupRt.offsetMin = popupRt.offsetMax = Vector2.zero;
            popupRt.SetAsLastSibling();
            var popups = popupRt.GetComponent<AdPopupController>();
            if (popups == null) popups = popupRt.gameObject.AddComponent<AdPopupController>();
            popups.GeneratorController = generators;
            popups.Config = source != null ? source.config : null;
            popups.SetArt(Load("ui_popup"), Load("ui_btn_primary"), Load("ui_btn_secondary"), Load("ui_btn_disabled"),
                Load("ui_btn_close"));
            EditorUtility.SetDirty(popups);

            // 에너지 바 (상단)
            var barRt = FindOrCreate(safeRoot, EnergyBarObjectName);
            barRt.anchorMin = BarAnchorMin;
            barRt.anchorMax = BarAnchorMax;
            barRt.offsetMin = barRt.offsetMax = Vector2.zero;
            barRt.SetAsLastSibling();
            var bar = barRt.GetComponent<EnergyBarView>();
            if (bar == null) bar = barRt.gameObject.AddComponent<EnergyBarView>();
            bar.Popups = popups;
            bar.SetArt(Load("ui_hud_energy"), Load("ui_btn_primary"), Load("ui_btn_disabled"));
            EditorUtility.SetDirty(bar);

            return popups;
        }

        private static RectTransform FindOrCreate(Transform parent, string name)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(UiArtDir + name + ".png");
    }
}
