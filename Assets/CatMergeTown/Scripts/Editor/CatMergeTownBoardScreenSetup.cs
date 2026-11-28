using CatMergeTown.Ads;
using CatMergeTown.Board;
using CatMergeTown.Dialogue;
using CatMergeTown.Generators;
using CatMergeTown.Hud;
using CatMergeTown.Inventory;
using CatMergeTown.Restore;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 머지 보드 화면 HUD·주문 패널·생산기 표시를 메인 씬에 넣고 화면 배치를 맞춘다 (T-020).
    /// 메뉴: CatMergeTown/Setup/Add Board Screen HUD To Main Scene
    /// - 보드·인벤토리·대표 장소·광고/에너지 바가 없으면 각 작업의 셋업으로 먼저 넣는다.
    /// - SafeAreaRoot 에 BoardScreenLayoutApplier(영역 배치)·BoardScreenController(주문·복구·골드 연결)를 붙인다.
    /// - 상단 HUD(TopHud + HudGold + HudRestore, 에너지 바는 기존 EnergyBar), 주문 패널(OrderPanel),
    ///   보드에 생산기 상태 표시(GeneratorStatusOverlay)를 붙인다.
    /// 안쪽 UI 는 플레이 시 코드가 만든다 → 씬에는 빈 영역과 참조만 저장된다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownBoardScreenSetup
    {
        public const string LayoutConfigPath = CatMergeTownDataAssets.DataFolder + "/BoardScreenLayoutConfig.asset";
        public const string HudObjectName = "TopHud";
        public const string HudGoldObjectName = "HudGold";
        public const string HudRestoreObjectName = "HudRestore";
        public const string OrderPanelObjectName = "OrderPanel";

        private const string AutoSessionKey = "CatMergeTown.BoardScreenChecked";
        private const string UiArtDir = "Assets/CatMergeTown/Art/UI/";

        // 보드·인벤토리·복구·광고 자동 추가 다음에 실행한다.
        static CatMergeTownBoardScreenSetup()
        {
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
                if (go.GetComponentInChildren<BoardScreenController>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 머지 보드 화면 HUD·주문 패널·생산기 표시를 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Add Board Screen HUD To Main Scene")]
        public static void AddToMainSceneFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                CatMergeTownSceneBuilder.Build(openAfterBuild: true);

            var scene = EditorSceneManager.OpenScene(CatMergeTownSceneBuilder.ScenePath, OpenSceneMode.Single);
            var controller = AddToScene(scene);
            if (controller == null) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeObject = controller.gameObject;
            Debug.Log($"[CatMergeTown] 머지 보드 화면 HUD 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>BoardScreenLayoutConfig 에셋을 만들거나 연다.</summary>
        public static BoardScreenLayoutConfig EnsureLayoutConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<BoardScreenLayoutConfig>(LayoutConfigPath);
            if (config != null) return config;
            CatMergeTownSceneBuilder.EnsureFolders();
            config = ScriptableObject.CreateInstance<BoardScreenLayoutConfig>();
            AssetDatabase.CreateAsset(config, LayoutConfigPath);
            AssetDatabase.SaveAssets();
            return config;
        }

        /// <summary>HUD·주문 패널·생산기 표시·배치를 만든다. 이미 있으면 설정만 다시 맞춘다.</summary>
        public static BoardScreenController AddToScene(Scene scene)
        {
            var source = CatMergeTownDataAssets.EnsureAssets();
            var board = Find<BoardView>(scene);
            if (board == null) board = CatMergeTownBoardSceneSetup.AddToScene(scene, source);
            if (board == null) return null;
            var safeRoot = board.transform.parent;

            var inventory = Find<VillageInventoryPanel>(scene);
            if (inventory == null) inventory = CatMergeTownInventorySceneSetup.AddToScene(scene);
            var restoreView = Find<RestoreSceneView>(scene);
            if (restoreView == null) restoreView = CatMergeTownRestoreSceneSetup.AddToScene(scene, CatMergeTownRestoreSceneSetup.EnsureArtSet(false));
            var energyBar = Find<EnergyBarView>(scene);
            if (energyBar == null)
            {
                CatMergeTownAdSceneSetup.AddToScene(scene);
                energyBar = Find<EnergyBarView>(scene);
            }
            var dialogue = Find<NpcDialogueView>(scene);
            var layoutConfig = EnsureLayoutConfig();

            // 상단 HUD 띠 + 골드·복구율 칸 (에너지 칸은 T-017 EnergyBar 를 그대로 쓴다)
            var hudRt = FindOrCreate(safeRoot, HudObjectName);
            var hud = hudRt.GetComponent<TopHudView>();
            if (hud == null) hud = hudRt.gameObject.AddComponent<TopHudView>();
            var goldRt = FindOrCreate(safeRoot, HudGoldObjectName);
            var restoreBarRt = FindOrCreate(safeRoot, HudRestoreObjectName);
            hud.SetRoots(goldRt, restoreBarRt);
            hud.SetArt(Load("ui_hud_gold"), Load("ui_hud_restore"));
            EditorUtility.SetDirty(hud);

            // 주문 패널
            var ordersRt = FindOrCreate(safeRoot, OrderPanelObjectName);
            var orderPanel = ordersRt.GetComponent<OrderPanelView>();
            if (orderPanel == null) orderPanel = ordersRt.gameObject.AddComponent<OrderPanelView>();
            orderPanel.SetArt(Load("ui_order_card"), Load("ui_slot"), Load("ui_btn_primary"), Load("ui_btn_disabled"));
            EditorUtility.SetDirty(orderPanel);

            // 생산기 상태 표시 (보드 조각 위)
            if (board.GetComponent<BoardGeneratorController>() == null) board.gameObject.AddComponent<BoardGeneratorController>();
            var overlay = board.GetComponent<GeneratorStatusOverlay>();
            if (overlay == null) overlay = board.gameObject.AddComponent<GeneratorStatusOverlay>();
            overlay.Layout = layoutConfig;
            overlay.ClockSprite = Load("ui_badge_timer");
            EditorUtility.SetDirty(overlay);

            // 배치
            var applier = safeRoot.GetComponent<BoardScreenLayoutApplier>();
            if (applier == null) applier = safeRoot.gameObject.AddComponent<BoardScreenLayoutApplier>();
            applier.Config = layoutConfig;
            applier.SetRegions((RectTransform)board.transform,
                inventory != null ? (RectTransform)inventory.transform : null,
                ordersRt,
                restoreView != null ? (RectTransform)restoreView.transform : null,
                hudRt);
            applier.SetHudItems(energyBar != null ? (RectTransform)energyBar.transform : null, goldRt, restoreBarRt);
            applier.Apply();
            EditorUtility.SetDirty(applier);

            // 연결
            var controller = safeRoot.GetComponent<BoardScreenController>();
            if (controller == null) controller = safeRoot.gameObject.AddComponent<BoardScreenController>();
            controller.Board = board;
            controller.Hud = hud;
            controller.OrderPanel = orderPanel;
            controller.RestoreView = restoreView;
            controller.Dialogue = dialogue;
            EditorUtility.SetDirty(controller);

            // 그리는 순서: 대표 장소 → HUD → 주문 → 보드 → 인벤토리 → 대사 → 복구 스킵 영역 (뒤가 위)
            int i = 0;
            if (restoreView != null) restoreView.transform.SetSiblingIndex(i++);
            hudRt.SetSiblingIndex(i++);
            goldRt.SetSiblingIndex(i++);
            restoreBarRt.SetSiblingIndex(i++);
            if (energyBar != null && energyBar.transform.parent == safeRoot) energyBar.transform.SetSiblingIndex(i++);
            ordersRt.SetSiblingIndex(i++);
            board.transform.SetSiblingIndex(i++);
            if (inventory != null) inventory.transform.SetSiblingIndex(i++);
            if (dialogue != null && dialogue.transform.parent == safeRoot) dialogue.transform.SetAsLastSibling();
            var skip = safeRoot.Find(CatMergeTownRestoreSceneSetup.SkipOverlayName);
            if (skip != null) skip.SetAsLastSibling();

            return controller;
        }

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                var c = go.GetComponentInChildren<T>(true);
                if (c != null) return c;
            }
            return null;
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
