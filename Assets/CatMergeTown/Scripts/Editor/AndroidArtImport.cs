using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    // 원본 이미지와 다른 플랫폼의 기본 설정은 유지한다.
    public sealed class AndroidArtImport : AssetPostprocessor
    {
        const string Root = "Assets/CatMergeTown/Art/";
        public override uint GetVersion() => 4;
        public override int GetPostprocessOrder() => 100;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            string path = assetPath.Substring(Root.Length);
            var android = ti.GetPlatformTextureSettings("Android");
            int limit = ti.maxTextureSize;
            var format = TextureImporterFormat.ASTC_6x6;
            if (path.StartsWith("Characters/Anim/")) limit = 256;
            else if (path.StartsWith("Items/")) limit = 512;
            else if (path.StartsWith("Restore/"))
            {
                bool background = path.EndsWith("/bg.png");
                limit = background ? 2048 : 1024;
                if (background) format = TextureImporterFormat.ASTC_8x8;
            }
            else if (path == "Lobby/lobby_world.jpg") limit = 4096;
            else if (path.StartsWith("Backgrounds/") || path.StartsWith("Loading/")) limit = 4096;
            else if (path.StartsWith("UI/") || path.StartsWith("Effects/")) format = TextureImporterFormat.ASTC_4x4;
            else if (!path.StartsWith("Opening/") && !path.StartsWith("Characters/")) return;

            android.name = "Android";
            android.overridden = true;
            android.format = format;
            android.maxTextureSize = Mathf.Min(limit, ti.maxTextureSize);
            android.compressionQuality = 60;
            ti.SetPlatformTextureSettings(android);
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root + "Audio/bgm_", System.StringComparison.Ordinal)) return;
            var audio = (AudioImporter)assetImporter;
            var settings = audio.GetOverrideSampleSettings("Android");
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.55f;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.preloadAudioData = true;
            audio.SetOverrideSampleSettings("Android", settings);
        }
    }
}
