using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 12-16 배칭 최적화: UI 그림을 스프라이트 아틀라스(V2)로 묶어 같은 텍스처끼리 한 번에 그리게 한다.
    /// uGUI 는 같은 텍스처·재질이 이어질 때만 묶어 그리므로, 보드 칸 덮개·배지·아이템 아이콘이 각자 텍스처면 칸마다 따로 그린다.
    ///
    /// 아틀라스는 Addressables 그룹마다 하나씩 (그룹을 넘나들면 아틀라스 텍스처가 번들마다 복사된다):
    ///   cmt_atlas_items  = Art/Items (CMT_ItemsGenerators)
    ///   cmt_atlas_ui     = Art/UI 중 Addressables 에 든 그림 (CMT_CommonUI)
    ///   cmt_atlas_ui_scene = Art/UI 중 씬·데이터가 직접 참조하는 그림 (플레이어 빌드에 들어감) — 한 아틀라스로 묶으면 번들과 빌드에 두 번 들어간다
    ///   cmt_atlas_covers = 잠긴 칸 덮개 2장 (CMT_Village_V01)
    /// 화질: 원본 크기 그대로(줄이지 않음), 회전·촘촘히 담기 끔 (uGUI Image 는 촘촘히 담기를 지원하지 않는다), 여백 4px,
    /// Android 는 지금 개별 그림과 같은 ASTC 6x6.
    /// 메뉴: CatMergeTown/Build/Setup Sprite Atlases · 배치: -executeMethod CatMergeTown.Editor.CatMergeTownSpriteAtlasSetup.RunBatch
    /// </summary>
    public static class CatMergeTownSpriteAtlasSetup
    {
        public const string Folder = CatMergeTownSceneBuilder.Root + "/Art/Atlases";

        public struct AtlasSpec
        {
            public string Name;
            public string[] Sources; // 폴더 또는 PNG 경로
            public int MaxSize;
        }

        public static AtlasSpec[] Specs => new[]
        {
            new AtlasSpec { Name = "cmt_atlas_items", Sources = new[] { CatMergeTownSceneBuilder.Root + "/Art/Items" }, MaxSize = 4096 },
            new AtlasSpec { Name = "cmt_atlas_ui", Sources = UiSprites(addressable: true), MaxSize = 2048 },
            new AtlasSpec { Name = "cmt_atlas_ui_scene", Sources = UiSprites(addressable: false), MaxSize = 2048 },
            new AtlasSpec
            {
                Name = "cmt_atlas_covers",
                Sources = new[]
                {
                    CatMergeTownSceneBuilder.Root + "/Art/Backgrounds/cover_board_village01_fog.png",
                    CatMergeTownSceneBuilder.Root + "/Art/Backgrounds/cover_board_village01_seal.png",
                },
                MaxSize = 1024,
            },
        };

        /// <summary>Art/UI PNG 중 Addressables 항목인 것(또는 아닌 것). 새 UI 그림을 넣으면 이 설정을 다시 돌린다.</summary>
        public static string[] UiSprites(bool addressable)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            return AssetDatabase.FindAssets("t:Texture2D", new[] { CatMergeTownSceneBuilder.Root + "/Art/UI" })
                .Where(g => (settings != null && settings.FindAssetEntry(g) != null) == addressable)
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
        }

        [MenuItem("CatMergeTown/Build/Setup Sprite Atlases")]
        public static void Setup()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            Directory.CreateDirectory(Folder);
            foreach (var spec in Specs) CreateOrUpdate(spec);
            AssetDatabase.SaveAssets();
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            Debug.Log("[CatMergeTown] 스프라이트 아틀라스 " + Specs.Length + "개 준비 완료 (Sprite Packer = V2)");
        }

        public static void RunBatch()
        {
            try
            {
                Setup();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[CatMergeTown] 아틀라스 준비 실패: " + e);
                EditorApplication.Exit(1);
            }
        }

        public static string PathFor(AtlasSpec spec) => $"{Folder}/{spec.Name}.spriteatlasv2";

        private static void CreateOrUpdate(AtlasSpec spec)
        {
            string path = PathFor(spec);
            var objects = new List<Object>();
            foreach (var src in spec.Sources)
            {
                var o = AssetDatabase.LoadAssetAtPath<Object>(src);
                if (o == null) throw new FileNotFoundException("아틀라스 원본이 없다: " + src);
                objects.Add(o);
            }

            var atlas = new SpriteAtlasAsset();
            atlas.Add(objects.ToArray());
            SpriteAtlasAsset.Save(atlas, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(path);
            importer.includeInBuild = true;
            importer.packingSettings = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                enableAlphaDilation = true,
                padding = 4,
            };
            importer.textureSettings = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
            };
            var def = importer.GetPlatformSettings("DefaultTexturePlatform");
            def.maxTextureSize = spec.MaxSize;
            def.textureCompression = TextureImporterCompression.Compressed;
            def.compressionQuality = 60;
            importer.SetPlatformSettings(def);
            var android = importer.GetPlatformSettings("Android");
            android.overridden = true;
            android.maxTextureSize = spec.MaxSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.compressionQuality = 60;
            importer.SetPlatformSettings(android);
            importer.SaveAndReimport();
        }
    }
}
