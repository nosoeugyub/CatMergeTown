using TMPro;
using UnityEngine;

namespace CatMergeTown
{
    internal static class AndroidFontMemory
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ReleaseStaticAtlasCopy()
        {
            var font = Resources.Load<TMP_FontAsset>("CatMergeTown/Fonts/CatMergeTownKR SDF");
            if (!font || font.atlasPopulationMode != AtlasPopulationMode.Static) return;
            foreach (var atlas in font.atlasTextures)
                if (atlas && atlas.isReadable) atlas.Apply(false, true);
        }
#endif
    }
}
