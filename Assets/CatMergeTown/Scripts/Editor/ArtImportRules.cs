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
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            s.loadType = assetPath.Contains("/bgm_") ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            ai.defaultSampleSettings = s;
        }
    }
}
