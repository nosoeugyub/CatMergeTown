using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 폰에 보이는 앱 이름과 아이콘 (12-14 성엽님: "모카의 섬마을", 민트 아이콘).
    /// 그림은 Tools/ArtSpec/app_icon_logo_1214.py 가 만든다. 패키지 이름(com.nosoeugyub.catmergetown)은 그대로 둔다.
    /// </summary>
    public static class CatMergeTownAppIdentity
    {
        public const string AppName = "모카의 섬마을";
        public const string Folder = "Assets/CatMergeTown/AppIcon/";
        public const string IconPath = Folder + "app_icon_512.png";
        public const string BackPath = Folder + "app_icon_back.png";
        public const string ForePath = Folder + "app_icon_fore.png";

        [MenuItem("CatMergeTown/Setup/App Name And Icon")]
        public static void Apply()
        {
            var full = Load(IconPath);
            var back = Load(BackPath);
            var fore = Load(ForePath);
            PlayerSettings.productName = AppName;
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { full });
            Set(AndroidPlatformIconKind.Legacy, full);
            Set(AndroidPlatformIconKind.Round, full);
            Set(AndroidPlatformIconKind.Adaptive, back, fore);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CMT-APP] 앱 이름 '{PlayerSettings.productName}', 아이콘 적용");
        }

        private static void Set(PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind);
            foreach (var icon in icons) icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, kind, icons);
        }

        private static Texture2D Load(string path)
        {
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter imp &&
                (imp.textureType != TextureImporterType.Default || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed || imp.npotScale != TextureImporterNPOTScale.None))
            {
                imp.textureType = TextureImporterType.Default;
                imp.mipmapEnabled = false;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) throw new System.IO.FileNotFoundException("아이콘 그림이 없습니다: " + path);
            return tex;
        }
    }
}
