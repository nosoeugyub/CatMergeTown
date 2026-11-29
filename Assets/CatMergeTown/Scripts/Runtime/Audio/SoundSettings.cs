using System;
using UnityEngine;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 소리 설정 저장소 (T-046, T-075 볼륨 추가).
    /// 볼륨은 저장값이 없으면 float.NaN 을 돌려준다 (보정은 SoundSettings 가 한다).
    /// </summary>
    public interface ISoundSettingsStore
    {
        bool LoadMuted();
        void SaveMuted(bool muted);

        /// <summary>저장된 BGM 볼륨 (없으면 NaN).</summary>
        float LoadBgmVolume();

        /// <summary>저장된 SFX 볼륨 (없으면 NaN).</summary>
        float LoadSfxVolume();

        void SaveVolumes(float bgm, float sfx);
    }

    /// <summary>기기에 저장 (PlayerPrefs). 소리 설정은 마을 진행과 무관하므로 진행 저장 파일과 따로 둔다.</summary>
    public sealed class PlayerPrefsSoundSettingsStore : ISoundSettingsStore
    {
        public const string Key = "CatMergeTown.SoundMuted";
        public const string BgmVolumeKey = "CatMergeTown.BgmVolume";
        public const string SfxVolumeKey = "CatMergeTown.SfxVolume";

        public bool LoadMuted() => PlayerPrefs.GetInt(Key, 0) == 1;

        public void SaveMuted(bool muted)
        {
            PlayerPrefs.SetInt(Key, muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        public float LoadBgmVolume() => PlayerPrefs.HasKey(BgmVolumeKey) ? PlayerPrefs.GetFloat(BgmVolumeKey) : float.NaN;
        public float LoadSfxVolume() => PlayerPrefs.HasKey(SfxVolumeKey) ? PlayerPrefs.GetFloat(SfxVolumeKey) : float.NaN;

        public void SaveVolumes(float bgm, float sfx)
        {
            PlayerPrefs.SetFloat(BgmVolumeKey, bgm);
            PlayerPrefs.SetFloat(SfxVolumeKey, sfx);
            PlayerPrefs.Save();
        }
    }

    /// <summary>메모리 저장소 (테스트용). 볼륨 NaN = 저장값 없음.</summary>
    public sealed class MemorySoundSettingsStore : ISoundSettingsStore
    {
        public bool Muted;
        public float BgmVolume = float.NaN;
        public float SfxVolume = float.NaN;
        public int SaveCount;

        public bool LoadMuted() => Muted;

        public void SaveMuted(bool muted)
        {
            Muted = muted;
            SaveCount++;
        }

        public float LoadBgmVolume() => BgmVolume;
        public float LoadSfxVolume() => SfxVolume;

        public void SaveVolumes(float bgm, float sfx)
        {
            BgmVolume = bgm;
            SfxVolume = sfx;
            SaveCount++;
        }
    }

    /// <summary>
    /// 소리 켜기/끄기 (설정 화면, 볼륨 §2 UI "설정"). 끄면 BGM·SFX 모두 꺼진다 (GameAudioDirector 가 Changed 를 받아 재생기에 알린다).
    /// T-075: BGM·SFX 볼륨(0~1). 저장값이 없거나 잘못되면(NaN·무한대·0 미만) 기본값 1, 1 초과는 1 로 맞춘다.
    /// 음소거 저장값이 0/1 이 아니면 꺼짐(소리 켜짐)으로 본다.
    /// </summary>
    public sealed class SoundSettings
    {
        /// <summary>저장값이 없을 때 볼륨 (최대).</summary>
        public const float DefaultVolume = 1f;

        private static SoundSettings _current;

        /// <summary>앱 전체가 쓰는 설정 (처음 쓸 때 기기 저장에서 읽는다). 테스트는 새 인스턴스로 바꿔 넣는다.</summary>
        public static SoundSettings Current
        {
            get => _current ?? (_current = new SoundSettings(new PlayerPrefsSoundSettingsStore()));
            set => _current = value;
        }

        private readonly ISoundSettingsStore _store;
        private bool _muted;
        private float _bgmVolume = DefaultVolume;
        private float _sfxVolume = DefaultVolume;

        public SoundSettings(ISoundSettingsStore store)
        {
            _store = store;
            if (store == null) return;
            _muted = store.LoadMuted();
            float rawBgm = store.LoadBgmVolume();
            float rawSfx = store.LoadSfxVolume();
            _bgmVolume = SanitizeVolume(rawBgm);
            _sfxVolume = SanitizeVolume(rawSfx);
            // 잘못 저장된 값은 보정값으로 다시 저장해 둔다 (저장값이 아예 없으면 그대로 둔다)
            bool hadValue = !float.IsNaN(rawBgm) || !float.IsNaN(rawSfx);
            if (hadValue && (!SameValue(rawBgm, _bgmVolume) || !SameValue(rawSfx, _sfxVolume)))
                store.SaveVolumes(_bgmVolume, _sfxVolume);
        }

        /// <summary>볼륨 보정: NaN·무한대·0 미만 → 기본값, 1 초과 → 1.</summary>
        public static float SanitizeVolume(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v) || v < 0f) return DefaultVolume;
            return Mathf.Min(1f, v);
        }

        private static bool SameValue(float raw, float fixedValue) => !float.IsNaN(raw) && raw == fixedValue;

        public bool Muted
        {
            get => _muted;
            set
            {
                if (_muted == value) return;
                _muted = value;
                _store?.SaveMuted(value);
                Changed?.Invoke(value);
            }
        }

        /// <summary>배경음 볼륨 0~1 (넣는 값은 보정된다).</summary>
        public float BgmVolume
        {
            get => _bgmVolume;
            set => SetVolumes(value, _sfxVolume);
        }

        /// <summary>효과음 볼륨 0~1 (넣는 값은 보정된다).</summary>
        public float SfxVolume
        {
            get => _sfxVolume;
            set => SetVolumes(_bgmVolume, value);
        }

        public void SetVolumes(float bgm, float sfx)
        {
            bgm = SanitizeVolume(bgm);
            sfx = SanitizeVolume(sfx);
            if (bgm == _bgmVolume && sfx == _sfxVolume) return;
            _bgmVolume = bgm;
            _sfxVolume = sfx;
            _store?.SaveVolumes(bgm, sfx);
            VolumeChanged?.Invoke(bgm, sfx);
        }

        /// <summary>켜짐 ↔ 꺼짐. 바뀐 뒤 꺼짐이면 true.</summary>
        public bool ToggleMuted()
        {
            Muted = !Muted;
            return Muted;
        }

        /// <summary>음소거가 바뀌었다 (true = 꺼짐).</summary>
        public event Action<bool> Changed;

        /// <summary>볼륨이 바뀌었다 (bgm, sfx).</summary>
        public event Action<float, float> VolumeChanged;
    }
}
