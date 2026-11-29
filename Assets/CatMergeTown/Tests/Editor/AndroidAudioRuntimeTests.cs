using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Audio;
using CatMergeTown.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// T-075 안드로이드 무음 점검 2: AudioListener 개수 · 볼륨/음소거 기본값·보정 · 씬 조립의 AudioSource 연결 · 디버그 테스트 효과음.
    /// </summary>
    public class AndroidAudioRuntimeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private GameAudioDirector _director;

        [OneTimeSetUp]
        public void PrepareScenes()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneBuilder.ScenePath) == null)
                Assert.Inconclusive("메인 씬이 없다. 메뉴 CatMergeTown/Setup/Assemble Main Scene (All Steps) 를 먼저 실행할 것.");
            // 옛 조립 결과(AudioSource 미연결)면 사운드 단계를 다시 실행한다 (에디터를 열 때 자동 점검과 같은 경로)
            CatMergeTownAudioSetup.EnsureInMainScene();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CatMergeTownSceneAssembler.LoadingScenePath) == null)
            {
                CatMergeTownSceneAssembler.AssembleLoadingScene();
                CatMergeTownSceneAssembler.EnsureBuildSceneOrder();
                // 저장된 씬을 활성 씬으로 남기지 않는다 — 뒤 테스트가 만드는 임시 오브젝트가 메인 씬을 오염시킨다
                RestoreUntitledScene();
            }
        }

        /// <summary>테스트 러너처럼 저장 안 된 빈 Untitled 씬 하나만 열린 상태로 되돌린다.</summary>
        private static void RestoreUntitledScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [TearDown]
        public void TearDown()
        {
            if (_director != null) _director.Shutdown();
            _director = null;
            foreach (var o in _cleanup)
                if (o != null) Object.DestroyImmediate(o);
            _cleanup.Clear();
        }

        // ───────── 완료 기준 1: AudioListener 1개 ─────────

        [Test]
        public void AssembledLoadingScene_HasExactlyOneActiveListener()
        {
            WithScene(CatMergeTownSceneAssembler.LoadingScenePath, scene =>
                Assert.AreEqual(1, CatMergeTownAudioSetup.CountActiveListeners(scene), "로딩 씬의 켜진 AudioListener 수"));
        }

        [Test]
        public void AssembledMainScene_HasExactlyOneActiveListener()
        {
            WithScene(CatMergeTownSceneBuilder.ScenePath, scene =>
                Assert.AreEqual(1, CatMergeTownAudioSetup.CountActiveListeners(scene), "메인 씬의 켜진 AudioListener 수"));
        }

        [Test]
        public void EnsureSingleListener_RemovesExtras_AndAddsWhenMissing()
        {
            var scene = NewTempScene();
            try
            {
                var a = new GameObject("CamA", typeof(Camera), typeof(AudioListener));
                var b = new GameObject("CamB", typeof(Camera), typeof(AudioListener));
                b.tag = "MainCamera";
                SceneManager.MoveGameObjectToScene(a, scene);
                SceneManager.MoveGameObjectToScene(b, scene);
                Assert.AreEqual(2, CatMergeTownAudioSetup.CountActiveListeners(scene));

                Assert.IsTrue(CatMergeTownAudioSetup.EnsureSingleListener(scene));
                Assert.AreEqual(1, CatMergeTownAudioSetup.CountActiveListeners(scene));
                Assert.IsNotNull(b.GetComponent<AudioListener>(), "MainCamera 태그 카메라의 것을 남긴다");

                Object.DestroyImmediate(b.GetComponent<AudioListener>());
                Assert.AreEqual(0, CatMergeTownAudioSetup.CountActiveListeners(scene));
                Assert.IsTrue(CatMergeTownAudioSetup.EnsureSingleListener(scene), "없으면 카메라에 붙인다");
                Assert.AreEqual(1, CatMergeTownAudioSetup.CountActiveListeners(scene));
            }
            finally
            {
                CloseTempScene(scene);
            }
        }

        [Test]
        public void BuildLoadingScene_LeavesOneListener_EvenIfExtraCameraHadOne()
        {
            var scene = NewTempScene();
            try
            {
                CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                var cam = scene.GetRootGameObjects().First(g => g.name == CatMergeTownSceneAssembler.LoadingCameraName);
                var extra = new GameObject("ExtraListener", typeof(AudioListener));
                extra.transform.SetParent(cam.transform, false);
                Assert.AreEqual(2, CatMergeTownAudioSetup.CountActiveListeners(scene));
                CatMergeTownSceneAssembler.BuildLoadingScene(scene);
                Assert.AreEqual(1, CatMergeTownAudioSetup.CountActiveListeners(scene));
            }
            finally
            {
                CloseTempScene(scene);
            }
        }

        // ───────── 완료 기준 2·3: 볼륨·음소거 기본값과 보정 ─────────

        [Test]
        public void EmptySave_VolumesPositive_NotMuted()
        {
            var store = new MemorySoundSettingsStore(); // 볼륨 NaN = 저장값 없음, 음소거 false
            var s = new SoundSettings(store);
            Assert.Greater(s.BgmVolume, 0f, "BGM 볼륨");
            Assert.Greater(s.SfxVolume, 0f, "SFX 볼륨");
            Assert.AreEqual(SoundSettings.DefaultVolume, s.BgmVolume);
            Assert.AreEqual(SoundSettings.DefaultVolume, s.SfxVolume);
            Assert.IsFalse(s.Muted, "음소거 꺼짐");
            Assert.AreEqual(0, store.SaveCount, "저장값이 없으면 시작할 때 저장하지 않는다");
        }

        [Test]
        public void NullStore_StartsWithDefaults()
        {
            var s = new SoundSettings(null);
            Assert.AreEqual(1f, s.BgmVolume);
            Assert.AreEqual(1f, s.SfxVolume);
            Assert.IsFalse(s.Muted);
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.NegativeInfinity)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidSavedVolume_CorrectedToDefault_AndResaved(float bad)
        {
            var store = new MemorySoundSettingsStore { BgmVolume = bad, SfxVolume = bad };
            if (float.IsNaN(bad)) store.BgmVolume = 0.5f; // 한쪽만 NaN (다른 쪽은 정상 저장값) — 저장 흔적이 있는 경우
            var s = new SoundSettings(store);
            Assert.AreEqual(SoundSettings.DefaultVolume, s.SfxVolume, $"SFX {bad} → 기본값");
            if (float.IsNaN(bad)) Assert.AreEqual(0.5f, s.BgmVolume, "정상 값은 그대로");
            else Assert.AreEqual(SoundSettings.DefaultVolume, s.BgmVolume, $"BGM {bad} → 기본값");
            Assert.AreEqual(SoundSettings.DefaultVolume, store.SfxVolume, "보정값을 다시 저장");
        }

        [Test]
        public void SavedVolumeNaNOrMinusOne_EachChannel_CorrectedToDefault()
        {
            var s = new SoundSettings(new MemorySoundSettingsStore { BgmVolume = -1f, SfxVolume = float.NaN });
            Assert.AreEqual(SoundSettings.DefaultVolume, s.BgmVolume, "BGM -1 → 기본값");
            Assert.AreEqual(SoundSettings.DefaultVolume, s.SfxVolume, "SFX NaN → 기본값");
        }

        [Test]
        public void Setter_SanitizesInvalidAndClampsAboveOne()
        {
            var store = new MemorySoundSettingsStore();
            var s = new SoundSettings(store);
            s.BgmVolume = 0.3f;
            Assert.AreEqual(0.3f, s.BgmVolume, 1e-6f);
            Assert.AreEqual(0.3f, store.BgmVolume, 1e-6f, "저장");
            s.BgmVolume = float.NaN;
            Assert.AreEqual(SoundSettings.DefaultVolume, s.BgmVolume);
            s.SfxVolume = 5f;
            Assert.AreEqual(1f, s.SfxVolume, "1 초과 → 1");
            s.SfxVolume = 0f;
            Assert.AreEqual(0f, s.SfxVolume, "0 은 허용 (사용자가 끈 값)");
        }

        [Test]
        public void VolumeChange_ReachesPlayer()
        {
            var player = new FakeSoundPlayer();
            var settings = new SoundSettings(new MemorySoundSettingsStore { BgmVolume = 0.4f, SfxVolume = 0.6f });
            var d = NewDirector(player, settings);
            Assert.AreEqual(0.4f, player.BgmVolume, 1e-6f, "시작 시 저장 볼륨 전달");
            Assert.AreEqual(0.6f, player.SfxVolume, 1e-6f);
            settings.SetVolumes(0.2f, 0.9f);
            Assert.AreEqual(0.2f, player.BgmVolume, 1e-6f);
            Assert.AreEqual(0.9f, player.SfxVolume, 1e-6f);
            Assert.IsNotNull(d);
        }

        // ───────── 완료 기준 4: 메인 씬 GameAudioDirector 의 AudioSource 연결 ─────────

        [Test]
        public void AssembledMainScene_DirectorHasBgmAndSfxSources_NotMuted_VolumePositive()
        {
            WithScene(CatMergeTownSceneBuilder.ScenePath, scene =>
            {
                var directors = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GameAudioDirector>(true)).ToArray();
                Assert.AreEqual(1, directors.Length, "메인 씬의 GameAudioDirector 는 1개");
                var d = directors[0];
                Assert.IsTrue(d.gameObject.activeSelf, "GameAudio 켬");
                Assert.IsNotNull(d.Config, "AudioFxConfig 연결");
                foreach (var (label, src) in new[] { ("BGM", d.SerializedBgmSource), ("SFX", d.SerializedSfxSource) })
                {
                    Assert.IsNotNull(src, $"{label} AudioSource 참조");
                    Assert.IsTrue(src.enabled, $"{label} AudioSource 켬");
                    Assert.IsFalse(src.mute, $"{label} AudioSource.mute 꺼짐");
                    Assert.Greater(src.volume, 0f, $"{label} AudioSource.volume");
                    Assert.IsFalse(src.playOnAwake, $"{label} 자동 재생 끔");
                    Assert.AreEqual(0f, src.spatialBlend, $"{label} 2D");
                }
                Assert.AreNotSame(d.SerializedBgmSource, d.SerializedSfxSource, "BGM·SFX 는 다른 AudioSource");
                Assert.IsTrue(d.SerializedBgmSource.loop, "BGM 반복");
                Assert.AreEqual(2, d.GetComponents<AudioSource>().Length, "AudioSource 2개만");
            });
        }

        [Test]
        public void BindAudioSources_TwiceDoesNotDuplicate()
        {
            var go = Track(new GameObject("GameAudio"));
            var d = go.AddComponent<GameAudioDirector>();
            CatMergeTownAudioSetup.BindAudioSources(d);
            var bgm = d.SerializedBgmSource;
            go.AddComponent<AudioSource>(); // 남는 것
            CatMergeTownAudioSetup.BindAudioSources(d);
            Assert.AreEqual(2, go.GetComponents<AudioSource>().Length);
            Assert.AreSame(bgm, d.SerializedBgmSource, "이미 연결된 것은 그대로");
        }

        [Test]
        public void Director_UsesBoundSources_DoesNotAddMore()
        {
            var go = Track(new GameObject("GameAudio"));
            var d = go.AddComponent<GameAudioDirector>();
            CatMergeTownAudioSetup.BindAudioSources(d);
            d.HookAllButtons = false;
            d.Settings = new SoundSettings(new MemorySoundSettingsStore());
            _director = d;
            d.Initialize();
            Assert.AreSame(d.SerializedBgmSource, d.BgmSource, "조립에서 연결한 BGM AudioSource 를 쓴다");
            Assert.AreSame(d.SerializedSfxSource, d.SfxSource);
            Assert.AreEqual(2, go.GetComponents<AudioSource>().Length, "실행 시 새로 붙이지 않는다");
            Assert.IsFalse(d.BgmSource.mute);
            Assert.Greater(d.BgmSource.volume, 0f);
        }

        // ───────── 완료 기준 5: 디버그 메뉴 테스트 효과음 ─────────

        [Test]
        public void DebugTestSfx_SendsPlayRequestToPlayer()
        {
            var player = new FakeSoundPlayer();
            NewDirector(player, new SoundSettings(new MemorySoundSettingsStore()));
            Assert.IsTrue(AudioDiagnostics.PlayTestSfx(), "디렉터가 있으면 요청이 나간다");
            CollectionAssert.AreEqual(new[] { SfxEvent.Button }, player.Sfx, "재생 요청 1번 (바로)");
        }

        [Test]
        public void DebugTestSfx_NoDirector_ReturnsFalse()
        {
            if (GameAudio.Active != null) Assert.Inconclusive("다른 GameAudioDirector 가 켜져 있다");
            Assert.IsFalse(AudioDiagnostics.PlayTestSfx());
        }

        [Test]
        public void DebugStatus_ReportsVolumeMuteAndListener()
        {
            var player = new FakeSoundPlayer();
            var settings = new SoundSettings(new MemorySoundSettingsStore { BgmVolume = 0.5f, Muted = true });
            NewDirector(player, settings);
            var status = AudioDiagnostics.Capture();
            Assert.IsTrue(status.HasDirector);
            Assert.AreEqual(0.5f, status.BgmVolume, 1e-6f);
            Assert.AreEqual(1f, status.SfxVolume, 1e-6f);
            Assert.IsTrue(status.Muted);
            Assert.GreaterOrEqual(status.ActiveListenerCount, 0);
            StringAssert.Contains("Listeners", status.ToString());
            StringAssert.Contains("Muted", status.ToString());
        }

        // ───────── 도우미 ─────────

        private GameAudioDirector NewDirector(ISoundPlayer player, SoundSettings settings)
        {
            var go = Track(new GameObject("GameAudio"));
            _director = go.AddComponent<GameAudioDirector>();
            _director.HookAllButtons = false;
            _director.Settings = settings;
            _director.Player = player;
            _director.Initialize();
            return _director;
        }

        private GameObject Track(GameObject go)
        {
            _cleanup.Add(go);
            return go;
        }

        /// <summary>
        /// 빈 임시 씬을 Additive 로 연다. 테스트 러너가 남긴 저장 안 된 Untitled 씬이 열려 있으면
        /// Unity 가 Additive NewScene 을 거부하므로, 먼저 저장된 메인 씬을 Single 로 연다.
        /// </summary>
        private static Scene NewTempScene()
        {
            bool hasUntitled = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) hasUntitled = true;
            // Untitled 씬이 열려 있으면 Additive 대신 Single 로 새 빈 씬을 만든다 (메인 씬을 활성 씬으로 열어 두지 않는다).
            // 닫을 때도 빈 Untitled 씬으로 되돌리므로 뒤 테스트의 임시 오브젝트가 저장된 씬에 들어가지 않는다.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                hasUntitled ? NewSceneMode.Single : NewSceneMode.Additive);
            Assert.IsTrue(scene.IsValid(), "임시 씬을 만들지 못했다");
            return scene;
        }

        private static void CloseTempScene(Scene scene)
        {
            if (!scene.IsValid()) return;
            if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            else RestoreUntitledScene(); // 유일한 씬이면 비운다 (테스트 오브젝트를 남기지 않는다)
        }

        /// <summary>저장된 씬 파일을 Additive 로 열어 검사하고, 이 테스트가 연 것이면 닫는다.</summary>
        private static void WithScene(string path, System.Action<Scene> check)
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(path), $"씬 파일 없음: {path}");
            var scene = SceneManager.GetSceneByPath(path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                check(scene);
            }
            finally
            {
                if (!wasOpen && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
