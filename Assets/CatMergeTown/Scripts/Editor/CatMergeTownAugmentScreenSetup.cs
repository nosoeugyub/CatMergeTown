using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Ads;
using CatMergeTown.Augments;
using CatMergeTown.Data;
using CatMergeTown.Hud;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 증강 선택 화면 프리팹(T-016)을 만들고 메인 씬 캔버스에 넣는다.
    /// 메뉴: CatMergeTown/Setup/Create Augment Screen Prefab, CatMergeTown/Setup/Add Augment Screen To Main Scene
    /// - 프리팹 = 전체 화면 RectTransform + AugmentSelectionView (아트 참조). UI 는 처음 열 때 코드가 만든다.
    /// - 아트: card_효율·속도·수익(갈래 카드 틀), aug_{effect_type}(공용 아이콘 9), gen_{체인}_*(생산기), ui_panel·ui_slot·ui_btn_*, fx_glow, sfx_augment.
    /// - 씬: 캔버스 바로 아래, 광고 팝업(AdPopups) 바로 뒤 (가짜 광고가 맨 앞). BoardScreenController 를 연결한다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownAugmentScreenSetup
    {
        public const string PrefabPath = CatMergeTownSceneBuilder.Root + "/Prefabs/AugmentSelectionScreen.prefab";
        public const string ObjectName = "AugmentSelectionScreen";

        private const string AutoSessionKey = "CatMergeTown.AugmentScreenChecked";
        private const string ArtRoot = CatMergeTownSceneBuilder.Root + "/Art/";

        // 보드 화면 HUD 자동 추가 다음에 실행한다.
        static CatMergeTownAugmentScreenSetup()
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
                if (go.GetComponentInChildren<AugmentSelectionView>(true) != null) has = true;

            if (!has && AddToScene(scene) != null)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[CatMergeTown] 메인 씬에 증강 선택 화면을 추가했다");
            }

            if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
        }

        [MenuItem("CatMergeTown/Setup/Create Augment Screen Prefab")]
        public static void CreatePrefabFromMenu()
        {
            var prefab = EnsurePrefab(rebuild: true);
            Selection.activeObject = prefab;
            Debug.Log($"[CatMergeTown] 증강 선택 화면 프리팹: {PrefabPath}");
        }

        [MenuItem("CatMergeTown/Setup/Add Augment Screen To Main Scene")]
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
            Debug.Log($"[CatMergeTown] 증강 선택 화면 추가: {CatMergeTownSceneBuilder.ScenePath}");
        }

        /// <summary>프리팹을 만든다 (있으면 rebuild 일 때만 아트를 다시 넣어 저장).</summary>
        public static GameObject EnsurePrefab(bool rebuild = false)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null && !rebuild) return existing;

            CatMergeTownSceneBuilder.EnsureFolders();
            var go = new GameObject(ObjectName, typeof(RectTransform));
            try
            {
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var view = go.AddComponent<AugmentSelectionView>();
                ApplyArt(view);
                return PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>BoardScreenController 를 찾아 캔버스 아래에 프리팹 인스턴스를 놓고 연결한다. 이미 있으면 연결만 맞춘다.</summary>
        public static AugmentSelectionView AddToScene(Scene scene)
        {
            BoardScreenController controller = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                controller = go.GetComponentInChildren<BoardScreenController>(true);
                if (controller != null) break;
            }
            if (controller == null) controller = CatMergeTownBoardScreenSetup.AddToScene(scene);
            if (controller == null) return null;

            var safeRoot = controller.transform;
            var canvas = safeRoot.parent != null ? safeRoot.parent : safeRoot;

            AugmentSelectionView view = null;
            foreach (var go in scene.GetRootGameObjects())
            {
                view = go.GetComponentInChildren<AugmentSelectionView>(true);
                if (view != null) break;
            }
            if (view == null)
            {
                var prefab = EnsurePrefab();
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = ObjectName;
                instance.layer = canvas.gameObject.layer;
                instance.transform.SetParent(canvas, false);
                view = instance.GetComponent<AugmentSelectionView>();
            }

            var rt = (RectTransform)view.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            // 광고 팝업(가짜 광고 화면)이 맨 앞에 오도록 그 바로 뒤에 둔다.
            var ads = canvas.GetComponentInChildren<AdPopupController>(true);
            if (ads != null && ads.transform.parent == canvas) rt.SetSiblingIndex(ads.transform.GetSiblingIndex());
            else rt.SetAsLastSibling();

            view.Controller = controller;
            EditorUtility.SetDirty(view);
            return view;
        }

        /// <summary>프리팹/인스턴스에 아트를 넣는다.</summary>
        public static void ApplyArt(AugmentSelectionView view)
        {
            view.SetCardArt(LoadSprite("Augments/card_효율"), LoadSprite("Augments/card_속도"), LoadSprite("Augments/card_수익"));
            view.SetIcons(EffectIconSprites(), GeneratorSprites());
            view.SetUiArt(LoadSprite("UI/ui_panel"), LoadSprite("UI/ui_slot"), LoadSprite("UI/ui_btn_primary"),
                LoadSprite("UI/ui_btn_disabled"), LoadSprite("Effects/fx_glow"),
                AssetDatabase.LoadAssetAtPath<AudioClip>(ArtRoot + "Audio/sfx_augment.wav"));
            EditorUtility.SetDirty(view);
        }

        /// <summary>effect_type 9종 → Art/Augments/aug_{effect_type}.png.</summary>
        public static List<AugmentSelectionView.KeyedSprite> EffectIconSprites() =>
            EffectTypes.All
                .Select(e => new AugmentSelectionView.KeyedSprite(e, LoadSprite("Augments/aug_" + e)))
                .Where(k => k.sprite != null)
                .ToList();

        /// <summary>generators.csv gen_id → Art/Items/gen_{chain_id}_*.png.</summary>
        public static List<AugmentSelectionView.KeyedSprite> GeneratorSprites()
        {
            var result = new List<AugmentSelectionView.KeyedSprite>();
            var source = CatMergeTownDataAssets.EnsureAssets();
            if (source == null) return result;
            var db = GameDatabase.Load(source);
            var dir = ArtRoot + "Items";
            var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "gen_*.png") : new string[0];
            foreach (var gen in db.Generators)
            {
                var file = files.FirstOrDefault(f => Path.GetFileName(f).StartsWith("gen_" + gen.ChainId + "_"));
                if (file == null) continue;
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(file.Replace('\\', '/'));
                if (sprite != null) result.Add(new AugmentSelectionView.KeyedSprite(gen.GenId, sprite));
            }
            return result;
        }

        private static Sprite LoadSprite(string relative) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relative + ".png");
    }
}
