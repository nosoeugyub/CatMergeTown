using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 설정 에셋(GameConfig.asset)과 테이블 묶음 에셋(GameDataSource.asset)을 만들고 CSV 를 연결한다.
    /// 메뉴: CatMergeTown/Data/Create or Relink Data Assets, CatMergeTown/Data/Validate Tables
    /// 에셋이 없으면 에디터 로드 시 한 번 자동으로 만든다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownDataAssets
    {
        public const string DataFolder = CatMergeTownSceneBuilder.Root + "/Data";
        public const string TablesFolder = DataFolder + "/Tables";
        public const string GameConfigPath = DataFolder + "/GameConfig.asset";
        public const string DataSourcePath = DataFolder + "/GameDataSource.asset";

        public const string ItemsPath = TablesFolder + "/items.csv";
        public const string GeneratorsPath = TablesFolder + "/generators.csv";
        public const string VillagesPath = TablesFolder + "/villages.csv";
        public const string OrdersPath = TablesFolder + "/orders.csv";
        public const string AugmentsPath = TablesFolder + "/augments.csv";

        /// <summary>아이템·생산기 아이콘 묶음 (T-045). 내용 = IconArtFolder 의 Sprite 전부.</summary>
        public const string IconCatalogPath = DataFolder + "/IconCatalog.asset";
        public const string IconArtFolder = CatMergeTownSceneBuilder.Root + "/Art/Items";

        private const string AutoSessionKey = "CatMergeTown.DataAssetsChecked";

        static CatMergeTownDataAssets()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var existing = AssetDatabase.LoadAssetAtPath<GameDataSource>(DataSourcePath);
                if (existing == null || existing.icons == null) EnsureAssets();
            };
        }

        [MenuItem("CatMergeTown/Data/Create or Relink Data Assets")]
        public static void EnsureAssetsFromMenu()
        {
            var source = EnsureAssets();
            Selection.activeObject = source;
            Debug.Log($"[CatMergeTown] 데이터 에셋 준비 완료: {DataSourcePath}");
        }

        [MenuItem("CatMergeTown/Data/Validate Tables")]
        public static void ValidateFromMenu()
        {
            var source = EnsureAssets();
            var db = GameDatabase.Load(source);
            int errors = DataValidator.ValidateAndLog(db);
            Debug.Log($"[CatMergeTown] 데이터 검증 끝: 오류 {errors}개 · items {db.Items.Count} · generators {db.Generators.Count} · " +
                      $"villages {db.Villages.Count} · orders {db.Orders.Count} · augments {db.Augments.Count} · " +
                      $"보드 {db.BoardSize.x}×{db.BoardSize.y}");
        }

        /// <summary>설정·테이블 묶음 에셋이 없으면 만들고, 비어 있는 CSV 연결을 채운다.</summary>
        public static GameDataSource EnsureAssets()
        {
            CatMergeTownSceneBuilder.EnsureFolders();

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(config, GameConfigPath);
            }

            var source = AssetDatabase.LoadAssetAtPath<GameDataSource>(DataSourcePath);
            if (source == null)
            {
                source = ScriptableObject.CreateInstance<GameDataSource>();
                AssetDatabase.CreateAsset(source, DataSourcePath);
            }

            bool dirty = false;
            dirty |= Link(ref source.config, config);
            dirty |= Link(ref source.items, AssetDatabase.LoadAssetAtPath<TextAsset>(ItemsPath));
            dirty |= Link(ref source.generators, AssetDatabase.LoadAssetAtPath<TextAsset>(GeneratorsPath));
            dirty |= Link(ref source.villages, AssetDatabase.LoadAssetAtPath<TextAsset>(VillagesPath));
            dirty |= Link(ref source.orders, AssetDatabase.LoadAssetAtPath<TextAsset>(OrdersPath));
            dirty |= Link(ref source.augments, AssetDatabase.LoadAssetAtPath<TextAsset>(AugmentsPath));
            dirty |= Link(ref source.icons, EnsureIconCatalog());

            if (dirty) EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssets();
            return source;
        }

        /// <summary>
        /// IconCatalog.asset 을 만들고 Art/Items 폴더의 Sprite 전부(item_*·gen_*)로 다시 채운다.
        /// CSV sprite 칸의 키 = Sprite 이름 (파일 이름에서 .png 를 뺀 것).
        /// </summary>
        public static IconCatalog EnsureIconCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<IconCatalog>(IconCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<IconCatalog>();
                AssetDatabase.CreateAsset(catalog, IconCatalogPath);
            }

            var sprites = new List<Sprite>();
            if (AssetDatabase.IsValidFolder(IconArtFolder))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { IconArtFolder }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (sprite != null && !sprites.Contains(sprite)) sprites.Add(sprite);
                }
            }
            sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            bool changed = catalog.sprites == null || !catalog.sprites.SequenceEqual(sprites);
            if (changed)
            {
                catalog.sprites = sprites;
                EditorUtility.SetDirty(catalog);
            }
            return catalog;
        }

        private static bool Link<T>(ref T field, T value) where T : Object
        {
            if (field != null || value == null) return false;
            field = value;
            return true;
        }
    }
}
