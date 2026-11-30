using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CatMergeTown.Audio;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-074 안드로이드 무음 점검 1: 프로젝트 설정·오디오 임포트·로드 경로.
    /// 점검 결과 표: QA/T-074_안드로이드_무음_점검표.md
    /// </summary>
    public class AndroidAudioImportTests
    {
        private const string AudioManagerPath = "ProjectSettings/AudioManager.asset";

        // ───────── 프로젝트 설정 ─────────

        [Test]
        public void AudioManager_DisableUnityAudio_IsOff()
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath(AudioManagerPath);
            Assert.IsNotEmpty(objs, "AudioManager.asset 을 읽지 못했다");
            var prop = new SerializedObject(objs[0]).FindProperty("m_DisableAudio");
            Assert.IsNotNull(prop, "m_DisableAudio 항목이 없다");
            Assert.IsFalse(prop.boolValue, "Project Settings > Audio > Disable Unity Audio 가 켜져 있으면 빌드에서 소리가 전혀 안 난다");
        }

        // ───────── 임포트 설정 ─────────

        private static List<string> Clips()
        {
            var paths = AudioImportPolicy.AllClipPaths();
            Assert.IsNotEmpty(paths, "Art/Audio 에 클립이 없다");
            return paths;
        }

        private static AudioImporter Importer(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            Assert.IsNotNull(importer, path + " 의 AudioImporter 가 없다");
            return importer;
        }

        [Test]
        public void AllClips_Android_PreloadOn_BgmCompressedOrStreaming_SfxDecompressOnLoad()
        {
            var bad = new List<string>();
            foreach (var path in Clips())
            {
                var importer = Importer(path);
                bool bgm = AudioImportPolicy.IsBgm(path);
                foreach (var platform in new[] { "Default", "Android" })
                {
                    var s = platform == "Default" ? importer.defaultSampleSettings : AudioImportPolicy.Effective(importer, "Android");
                    if (!s.preloadAudioData) bad.Add($"{path} [{platform}] Preload Audio Data 꺼짐");
                    bool loadOk = bgm
                        ? s.loadType == AudioClipLoadType.Streaming || s.loadType == AudioClipLoadType.CompressedInMemory
                        : s.loadType == AudioClipLoadType.DecompressOnLoad;
                    if (!loadOk) bad.Add($"{path} [{platform}] Load Type {s.loadType}");
                }
                if (importer.loadInBackground) bad.Add($"{path} Load In Background 켜짐");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void AllClips_MatchImportPolicy_AllMobilePlatforms()
        {
            var bad = Clips().Where(p => !AudioImportPolicy.IsConform(Importer(p))).ToList();
            Assert.IsEmpty(bad, "규칙과 다른 클립 (메뉴 CatMergeTown/Setup/Apply Audio Import Settings): " + string.Join(", ", bad));
        }

        [Test]
        public void Policy_ClassifiesBgmAndSfx()
        {
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory, AudioImportPolicy.DesiredLoadType(AudioImportPolicy.AudioFolder + "/bgm_lobby.wav"));
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad, AudioImportPolicy.DesiredLoadType(AudioImportPolicy.AudioFolder + "/sfx_merge.wav"));
            Assert.IsTrue(AudioImportPolicy.IsAudioPath(AudioImportPolicy.AudioFolder + "/sfx_merge.wav"));
            Assert.IsFalse(AudioImportPolicy.IsAudioPath("Assets/Other/sfx_merge.wav"));
        }

        // ───────── 연결표가 빌드에 들어가는지 ─────────

        /// <summary>
        /// T-054: 연결표(AudioFxConfig)는 씬이 직접 참조해 빌드에 들어가고, 클립은 Addressables(CMT_Sound, 라벨 sound)로 들어간다.
        /// 연결표의 모든 주소가 사운드 그룹에 같은 주소로 등록되어 있어야 하고, 씬은 클립을 직접 참조하지 않는다 (중복 포함 방지).
        /// </summary>
        [Test]
        public void SoundTable_ReferencedByBuildScene_ClipsInAddressablesSoundGroup()
        {
            string scene = CatMergeTownSceneBuilder.ScenePath;
            Assert.IsTrue(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == scene),
                scene + " 가 Build Settings 에 켜진 상태로 없다");

            var deps = new HashSet<string>(AssetDatabase.GetDependencies(scene, true));
            Assert.IsTrue(deps.Contains(CatMergeTownAudioSetup.ConfigPath),
                "메인 씬이 사운드 연결표(AudioFxConfig)를 직접 참조하지 않는다 → 빌드에 안 들어간다");

            var config = AssetDatabase.LoadAssetAtPath<AudioFxConfig>(CatMergeTownAudioSetup.ConfigPath);
            Assert.IsNotNull(config);
            var settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.Settings;
            Assert.IsNotNull(settings, "Addressables 설정 없음");
            var soundEntries = CatMergeTownAddressablesUsage.AllEntries(settings)
                .Where(e => e.parentGroup != null && e.parentGroup.Name == CatMergeTownAddressablesSetup.GroupSound)
                .ToDictionary(e => e.address, e => e);
            var keys = config.AllSoundKeys().ToList();
            Assert.AreEqual(config.sfx.Count + 2, keys.Count, "연결표에 빈 주소가 있다");
            foreach (var key in keys)
            {
                Assert.IsTrue(soundEntries.TryGetValue(key, out var entry), $"'{key}' 가 {CatMergeTownAddressablesSetup.GroupSound} 그룹에 없다");
                Assert.IsTrue(entry.labels.Contains(AssetLoading.AssetLabels.Sound), $"'{key}' 에 라벨 sound 가 없다 (미리 불러오기에서 빠진다)");
                Assert.IsFalse(deps.Contains(entry.AssetPath), $"{entry.AssetPath} 를 씬이 직접 참조한다 (번들과 중복 포함)");
            }
        }

        [Test]
        public void SoundTable_ClipPathsMatchRealFileNames_CaseSensitive()
        {
            // 연결표를 채우는 이름(대소문자 포함)과 실제 파일 이름이 같아야 한다 (Windows 는 대소문자를 무시하지만 기기는 아니다).
            var realFiles = new HashSet<string>(Directory.GetFiles(AudioImportPolicy.AudioFolder, "*.wav")
                .Select(Path.GetFileNameWithoutExtension), System.StringComparer.Ordinal);
            var names = CatMergeTownAudioSetup.SfxFiles.Values
                .Concat(new[] { CatMergeTownAudioSetup.LobbyBgmFile, CatMergeTownAudioSetup.VillageBgmFile });
            foreach (var n in names) Assert.IsTrue(realFiles.Contains(n), $"실제 파일 이름과 대소문자까지 같은 '{n}.wav' 가 없다");

            // T-054: 연결표에는 주소(= 파일 이름)가 들어 있다 — 대소문자까지 실제 파일과 같아야 기기에서 찾는다
            var config = AssetDatabase.LoadAssetAtPath<AudioFxConfig>(CatMergeTownAudioSetup.ConfigPath);
            foreach (var key in config.AllSoundKeys())
                Assert.IsTrue(realFiles.Contains(key), $"연결표 주소 '{key}' 가 실제 파일 이름과 다르다");
        }

        [Test]
        public void SoundTable_IsNotLoadedByResourcesPath_OrPathMatchesExactly()
        {
            // 연결표는 씬 직접 참조, 클립은 Addressables 로 들어간다 (T-054). 누군가 Resources.Load 로 사운드를 읽게 바꾸면
            // 그 경로가 Resources 아래 실제 파일과 대소문자까지 같은지 확인한다.
            var re = new Regex(@"Resources\.Load<\s*(AudioClip|AudioFxConfig)\s*>\(\s*""([^""]+)""");
            foreach (var file in Directory.GetFiles("Assets/CatMergeTown/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match m in re.Matches(File.ReadAllText(file)))
                {
                    string resPath = m.Groups[2].Value;
                    bool found = Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories)
                        .SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories)
                            .Where(f => !f.EndsWith(".meta"))
                            .Select(f => f.Substring(d.Length + 1).Replace('\\', '/')))
                        .Any(rel => rel.Substring(0, rel.Length - Path.GetExtension(rel).Length) == resPath);
                    Assert.IsTrue(found, $"{file}: Resources.Load 경로 '{resPath}' 와 대소문자까지 같은 파일이 Resources 에 없다");
                }
            }
        }
    }
}
