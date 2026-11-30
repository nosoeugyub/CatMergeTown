using System.Collections.Generic;
using CatMergeTown.Audio;
using CatMergeTown.Editor;
using CatMergeTown.Lobby;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>가짜 재생기: 재생 요청을 기록만 한다 (T-046).</summary>
    internal sealed class FakeSoundPlayer : ISoundPlayer
    {
        public readonly List<SfxEvent> Sfx = new List<SfxEvent>();
        public readonly List<AudioClip> SfxClips = new List<AudioClip>();
        public readonly List<BgmTrack> Bgm = new List<BgmTrack>();
        public AudioClip LastBgmClip;
        public bool Muted;
        public int MuteCalls;

        public void PlaySfx(SfxEvent evt, AudioClip clip, float volume)
        {
            Sfx.Add(evt);
            SfxClips.Add(clip);
        }

        public void PlayBgm(BgmTrack track, AudioClip clip, float volume, float fadeSec)
        {
            Bgm.Add(track);
            LastBgmClip = clip;
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            MuteCalls++;
        }

        public float BgmVolume = -1f;
        public float SfxVolume = -1f;

        public void SetVolumes(float bgm, float sfx)
        {
            BgmVolume = bgm;
            SfxVolume = sfx;
        }

        public void Tick(float unscaledDt) { }

        public int Count(SfxEvent evt) => Sfx.FindAll(e => e == evt).Count;
    }

    /// <summary>
    /// T-046 완료 기준: 사운드 ID → 클립 연결표에 빈 칸 없음 · 이벤트마다 재생 요청 1번 · 로비/마을 BGM 교체(겹침 없음) · 소리 끄기.
    /// 이벤트별(머지·생산·납품·복구 단계·증강 선택·버튼) 실제 흐름 검사는 AudioFxTests 가 같은 가짜 재생기로 한다.
    /// </summary>
    public class SoundConnectionTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private AudioFxConfig _fxConfig;
        private FakeSoundPlayer _player;
        private SoundSettings _settings;
        private MemorySoundSettingsStore _store;
        private GameAudioDirector _director;

        [SetUp]
        public void SetUp()
        {
            _fxConfig = ScriptableObject.CreateInstance<AudioFxConfig>();
            CatMergeTownAudioSetup.Fill(_fxConfig, overwrite: true);
            _cleanup.Add(_fxConfig);
            _player = new FakeSoundPlayer();
            _store = new MemorySoundSettingsStore();
            _settings = new SoundSettings(_store);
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

        private GameAudioDirector NewDirector(ISoundPlayer player)
        {
            var go = new GameObject("GameAudio");
            _cleanup.Add(go);
            _director = go.AddComponent<GameAudioDirector>();
            _director.Config = _fxConfig;
            _director.HookAllButtons = false;
            _director.Settings = _settings;
            if (player != null) _director.Player = player;
            _director.Initialize();
            return _director;
        }

        private T NewUi<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            _cleanup.Add(go);
            return go.AddComponent<T>();
        }

        // ───────── 완료 기준 1: 연결표 ─────────

        [Test]
        public void SetupTable_CoversEverySfxEvent()
        {
            foreach (SfxEvent e in System.Enum.GetValues(typeof(SfxEvent)))
                Assert.IsTrue(CatMergeTownAudioSetup.SfxFiles.ContainsKey(e), $"{e} → 파일 이름 연결 없음");
        }

        [Test]
        public void ConfigAsset_EverySoundIdHasClip_NoNull()
        {
            var asset = AssetDatabase.LoadAssetAtPath<AudioFxConfig>(CatMergeTownAudioSetup.ConfigPath);
            Assert.IsNotNull(asset, $"연결표 에셋 없음: {CatMergeTownAudioSetup.ConfigPath}");
            foreach (SfxEvent e in System.Enum.GetValues(typeof(SfxEvent)))
            {
                var entry = asset.GetSfx(e);
                Assert.IsNotNull(entry, $"{e} 항목 없음");
                Assert.IsNotNull(entry.Clip, $"{e} 클립이 비었다 (주소 '{entry.clipKey}')");
                Assert.Greater(entry.volume, 0f, $"{e} 볼륨 0");
            }
            foreach (var entry in asset.sfx)
            {
                Assert.IsNotNull(entry, "빈 항목");
                Assert.IsNotNull(entry.Clip, $"{entry.evt} 클립이 비었다 (주소 '{entry.clipKey}')");
            }
            foreach (BgmTrack t in new[] { BgmTrack.Lobby, BgmTrack.Village })
                Assert.IsNotNull(asset.GetBgm(t), $"{t} BGM 이 비었다 (주소 '{asset.GetBgmKey(t)}')");
            Assert.AreNotSame(asset.LobbyBgm, asset.VillageBgm, "로비·마을 BGM 은 다른 곡");
        }

        // ───────── 완료 기준 2: 이벤트 → 재생 요청 1번 (ID·클립) ─────────

        [Test]
        public void EachSoundId_RequestOnce_PlayerGetsThatIdWithMappedClipOnce()
        {
            var d = NewDirector(_player);
            foreach (SfxEvent e in System.Enum.GetValues(typeof(SfxEvent)))
            {
                _player.Sfx.Clear();
                _player.SfxClips.Clear();
                d.RequestSfx(e);
                d.FlushSfx();
                CollectionAssert.AreEqual(new[] { e }, _player.Sfx, $"{e}: 재생 요청 1번");
                Assert.AreSame(_fxConfig.GetSfx(e).Clip, _player.SfxClips[0], $"{e}: 연결표의 클립");
                Assert.IsNotNull(_player.SfxClips[0], $"{e}: 미리 불러온 클립");
                d.FlushSfx();
                Assert.AreEqual(1, _player.Sfx.Count, $"{e}: 다음 프레임에 다시 나지 않는다");
            }
        }

        // ───────── 완료 기준 3: BGM ─────────

        [Test]
        public void Bgm_LobbyThenVillage_SwitchesOnce_NoDoublePlay()
        {
            var lobby = NewUi<LobbyScreenView>("Lobby");
            var title = NewUi<TitleScreenView>("Title");
            var d = NewDirector(_player);
            d.Title = title;
            d.Lobby = lobby;

            title.Show();
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm());
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm());
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm());
            CollectionAssert.AreEqual(new[] { BgmTrack.Lobby }, _player.Bgm, "로비 진입 → 로비 BGM 1번만");
            Assert.AreSame(_fxConfig.LobbyBgm, _player.LastBgmClip);

            title.StartGame(); // 타이틀 닫힘, 로비·마을 없음 → 지금 곡 유지
            Assert.AreEqual(BgmTrack.Lobby, d.RefreshBgm());
            Assert.AreEqual(1, _player.Bgm.Count, "화면 사이 빈 틈에서는 곡을 다시 틀지 않는다");
        }

        [Test]
        public void DefaultPlayer_SwitchUsesSingleBgmSource()
        {
            var title = NewUi<TitleScreenView>("Title");
            var d = NewDirector(null);
            d.Title = title;
            title.Show();
            d.RefreshBgm();
            d.RefreshBgm();
            Assert.AreSame(_fxConfig.LobbyBgm, d.BgmSource.clip);
            Assert.AreEqual(2, d.GetComponents<AudioSource>().Length, "효과음 1 + 배경음 1 (곡마다 새로 만들지 않는다)");
            Assert.AreEqual(1, d.BgmChangeCount);
        }

        // ───────── 완료 기준 4: 설정 화면 소리 끄기 ─────────

        [Test]
        public void SettingsScreen_SoundOff_MutesBgmAndSfx_AndSaves()
        {
            var d = NewDirector(_player);
            var settingsView = NewUi<SettingsScreenView>("Settings");
            settingsView.Settings = _settings;
            settingsView.BuildUi();
            Assert.IsFalse(_player.Muted);

            settingsView.OpenButton.onClick.Invoke();
            Assert.IsTrue(settingsView.IsOpen);
            Assert.AreEqual("소리: 켜짐", settingsView.SoundLabelText);

            settingsView.SoundButton.onClick.Invoke();
            Assert.IsTrue(_settings.Muted);
            Assert.IsTrue(_player.Muted, "재생기에 소리 끄기 전달 (BGM·SFX 공통)");
            Assert.IsTrue(_store.Muted, "기기에 저장");
            Assert.AreEqual("소리: 꺼짐", settingsView.SoundLabelText);

            settingsView.SoundButton.onClick.Invoke();
            Assert.IsFalse(_player.Muted, "다시 켜기");
            settingsView.CloseButton.onClick.Invoke();
            Assert.IsFalse(settingsView.IsOpen);
        }

        [Test]
        public void DefaultPlayer_Mute_AppliesToBothSources()
        {
            var d = NewDirector(null);
            Assert.IsFalse(d.BgmSource.mute);
            Assert.IsFalse(d.SfxSource.mute);
            _settings.Muted = true;
            Assert.IsTrue(d.BgmSource.mute, "BGM 꺼짐");
            Assert.IsTrue(d.SfxSource.mute, "SFX 꺼짐");
            _settings.Muted = false;
            Assert.IsFalse(d.BgmSource.mute);
            Assert.IsFalse(d.SfxSource.mute);
        }

        [Test]
        public void SavedMute_AppliedOnStart()
        {
            _store.Muted = true;
            _settings = new SoundSettings(_store);
            var d = NewDirector(null);
            Assert.IsTrue(d.BgmSource.mute);
            Assert.IsTrue(d.SfxSource.mute);
        }

        [Test]
        public void AfterShutdown_SettingsChangeNoLongerReachesPlayer()
        {
            var d = NewDirector(_player);
            int calls = _player.MuteCalls;
            d.Shutdown();
            _settings.Muted = true;
            Assert.AreEqual(calls, _player.MuteCalls, "끈 디렉터는 설정 이벤트를 받지 않는다");
        }
    }
}
