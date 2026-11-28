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

        private const string AutoSessionKey = "CatMergeTown.DataAssetsChecked";

        static CatMergeTownDataAssets()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (AssetDatabase.LoadAssetAtPath<GameDataSource>(DataSourcePath) == null) EnsureAssets();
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

            if (dirty) EditorUtility.SetDirty(source);
            AssetDatabase.SaveAssets();
            return source;
        }

        private static bool Link<T>(ref T field, T value) where T : Object
        {
            if (field != null || value == null) return false;
            field = value;
            return true;
        }
    }
}
