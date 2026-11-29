using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 사운드 임포트 규칙 (T-074, 안드로이드 무음 점검).
    /// Art/Audio 의 모든 클립에 대해 기본값과 Android·iOS 플랫폼 override 를 같은 규칙으로 맞춘다.
    /// - BGM(bgm_*): Compressed In Memory + Vorbis (긴 곡을 메모리에 풀어 두지 않는다)
    /// - SFX(그 밖): Decompress On Load (짧은 소리를 지연 없이 낸다), 압축 형식은 기존 값 유지
    /// - 공통: Preload Audio Data 켜짐 (꺼져 있으면 기기에서 첫 재생 때 클립이 아직 로드되지 않아 소리가 안 난다),
    ///   Load In Background 꺼짐 (켜져 있으면 로드 끝나기 전 Play 가 무음으로 지나갈 수 있다)
    /// ArtImportRules.OnPreprocessAudio 가 임포트마다 적용하고, 메뉴 CatMergeTown/Setup/Apply Audio Import Settings 로
    /// 이미 들어온 파일에 일괄 적용한다 (에디터를 열 때 어긋난 파일이 있으면 자동으로 한 번 적용).
    /// </summary>
    [InitializeOnLoad]
    public static class AudioImportPolicy
    {
        public const string AudioFolder = "Assets/CatMergeTown/Art/Audio";
        public const string BgmPrefix = "bgm_";

        /// <summary>override 를 두는 모바일 플랫폼 (AudioImporter 플랫폼 이름).</summary>
        public static readonly string[] Platforms = { "Android", "iOS" };

        private const string AutoSessionKey = "CatMergeTown.AudioImportChecked";

        static AudioImportPolicy()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool(AutoSessionKey, false)) return;
                SessionState.SetBool(AutoSessionKey, true);
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                int fixedCount = ApplyAll();
                if (fixedCount > 0) Debug.Log($"[CatMergeTown] 사운드 임포트 설정을 {fixedCount}개 파일에 다시 적용했다 (T-074)");
            };
        }

        public static bool IsAudioPath(string assetPath) =>
            assetPath != null && assetPath.Replace('\\', '/').StartsWith(AudioFolder + "/");

        public static bool IsBgm(string assetPath) =>
            Path.GetFileName(assetPath).StartsWith(BgmPrefix, System.StringComparison.Ordinal);

        public static AudioClipLoadType DesiredLoadType(string assetPath) =>
            IsBgm(assetPath) ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;

        /// <summary>한 설정 묶음을 규칙에 맞춘다.</summary>
        public static AudioImporterSampleSettings Conform(string assetPath, AudioImporterSampleSettings s)
        {
            s.loadType = DesiredLoadType(assetPath);
            s.preloadAudioData = true;
            if (IsBgm(assetPath)) s.compressionFormat = AudioCompressionFormat.Vorbis;
            return s;
        }

        public static bool IsConform(string assetPath, AudioImporterSampleSettings s) =>
            s.loadType == DesiredLoadType(assetPath) && s.preloadAudioData &&
            (!IsBgm(assetPath) || s.compressionFormat == AudioCompressionFormat.Vorbis);

        /// <summary>해당 플랫폼에서 실제로 쓰이는 설정 (override 가 있으면 그것, 없으면 기본값).</summary>
        public static AudioImporterSampleSettings Effective(AudioImporter importer, string platform) =>
            importer.ContainsSampleSettingsOverride(platform)
                ? importer.GetOverrideSampleSettings(platform)
                : importer.defaultSampleSettings;

        /// <summary>임포터에 규칙을 적용한다 (바뀐 게 있으면 true). 저장·재임포트는 부르는 쪽이 한다.</summary>
        public static bool Apply(AudioImporter importer)
        {
            string path = importer.assetPath;
            bool changed = false;

            var def = importer.defaultSampleSettings;
            if (!IsConform(path, def))
            {
                importer.defaultSampleSettings = Conform(path, def);
                changed = true;
            }

            foreach (var platform in Platforms)
            {
                if (!importer.ContainsSampleSettingsOverride(platform)) continue;
                var s = importer.GetOverrideSampleSettings(platform);
                if (IsConform(path, s)) continue;
                importer.SetOverrideSampleSettings(platform, Conform(path, s));
                changed = true;
            }

            if (importer.loadInBackground)
            {
                importer.loadInBackground = false;
                changed = true;
            }
            return changed;
        }

        public static bool IsConform(AudioImporter importer)
        {
            if (importer.loadInBackground) return false;
            if (!IsConform(importer.assetPath, importer.defaultSampleSettings)) return false;
            foreach (var platform in Platforms)
                if (!IsConform(importer.assetPath, Effective(importer, platform))) return false;
            return true;
        }

        /// <summary>Art/Audio 의 모든 클립 경로.</summary>
        public static List<string> AllClipPaths()
        {
            var list = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder }))
                list.Add(AssetDatabase.GUIDToAssetPath(guid));
            list.Sort(System.StringComparer.Ordinal);
            return list;
        }

        /// <summary>규칙에 어긋난 클립을 고쳐 다시 임포트한다. 고친 파일 수를 돌려준다.</summary>
        [MenuItem("CatMergeTown/Setup/Apply Audio Import Settings")]
        public static int ApplyAllFromMenu()
        {
            int n = ApplyAll();
            Debug.Log($"[CatMergeTown] 사운드 임포트 설정 일괄 적용: {n}개 파일 수정");
            return n;
        }

        public static int ApplyAll()
        {
            int count = 0;
            foreach (var path in AllClipPaths())
            {
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) continue;
                if (!Apply(importer)) continue;
                importer.SaveAndReimport();
                count++;
            }
            return count;
        }
    }
}
