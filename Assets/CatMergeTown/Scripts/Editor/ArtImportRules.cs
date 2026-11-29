using UnityEditor;
using UnityEngine;

namespace CatMergeTown.EditorTools
{
    /// <summary>Assets/CatMergeTown/Art 아래 이미지를 2D 스프라이트로, 사운드를 기본 설정으로 가져온다 (아트 총괄 봇이 추가).</summary>
    public class ArtImportRules : AssetPostprocessor
    {
        const string ArtRoot = "Assets/CatMergeTown/Art/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            // PPU·Mesh Type 은 Art/README_ResourceSpec.md 규격표 §2 와 같아야 한다.
            // UI 틀은 2배(@2x)로 그리므로 PPU 200, 9-slice 가 되도록 Full Rect. Border 값은 .meta 에 둔다(여기서 건드리지 않음).
            bool ui = assetPath.Contains("/UI/");
            ti.spritePixelsPerUnit = ui || assetPath.Contains("/Restore/") || assetPath.Contains("/Lobby/") || assetPath.Contains("/Opening/") ? 200 : 100;
            if (assetPath.Contains("/Backgrounds/")) ti.maxTextureSize = 4096; // 1080x2400 배경이 줄지 않게
            if (ui)
            {
                var st = new TextureImporterSettings();
                ti.ReadTextureSettings(st);
                st.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(st);
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            // T-074: 기본값만 바꾸던 것을 Android·iOS override 와 Preload Audio Data 까지 같은 규칙으로 맞춘다.
            if (!CatMergeTown.Editor.AudioImportPolicy.IsAudioPath(assetPath)) return;
            CatMergeTown.Editor.AudioImportPolicy.Apply((AudioImporter)assetImporter);
        }
    }
}
