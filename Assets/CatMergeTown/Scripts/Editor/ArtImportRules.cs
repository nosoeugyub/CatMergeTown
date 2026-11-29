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
            ti.spritePixelsPerUnit = assetPath.Contains("/Restore/") || assetPath.Contains("/Lobby/") || assetPath.Contains("/Opening/") ? 200 : 100;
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
