using System;
using UnityEngine;

namespace CatMergeTown.Audio
{
    /// <summary>소리 설정 저장소 (T-046).</summary>
    public interface ISoundSettingsStore
    {
        bool LoadMuted();
        void SaveMuted(bool muted);
    }

    /// <summary>기기에 저장 (PlayerPrefs). 소리 설정은 마을 진행과 무관하므로 진행 저장 파일과 따로 둔다.</summary>
    public sealed class PlayerPrefsSoundSettingsStore : ISoundSettingsStore
    {
        public const string Key = "CatMergeTown.SoundMuted";

        public bool LoadMuted() => PlayerPrefs.GetInt(Key, 0) != 0;

        public void SaveMuted(bool muted)
        {
            PlayerPrefs.SetInt(Key, muted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public sealed class MemorySoundSettingsStore : ISoundSettingsStore
    {
        public bool Muted;
        public int SaveCount;
        public bool LoadMuted() => Muted;

        public void SaveMuted(bool muted)
        {
            Muted = muted;
            SaveCount++;
        }
    }

    /// <summary>
    /// 소리 켜기/끄기 (설정 화면, 볼륨 §2 UI "설정"). 끄면 BGM·SFX 모두 꺼진다 (GameAudioDirector 가 Changed 를 받아 재생기에 알린다).
    /// </summary>
    public sealed class SoundSettings
    {
        private static SoundSettings _current;

        /// <summary>앱 전체가 쓰는 설정 (처음 쓸 때 기기 저장에서 읽는다). 테스트는 새 인스턴스로 바꿔 넣는다.</summary>
        public static SoundSettings Current
        {
            get => _current ?? (_current = new SoundSettings(new PlayerPrefsSoundSettingsStore()));
            set => _current = value;
        }

        private readonly ISoundSettingsStore _store;
        private bool _muted;

        public SoundSettings(ISoundSettingsStore store)
        {
            _store = store;
            _muted = store != null && store.LoadMuted();
        }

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

        /// <summary>켜짐 ↔ 꺼짐. 바뀐 뒤 꺼짐이면 true.</summary>
        public bool ToggleMuted()
        {
            Muted = !Muted;
            return Muted;
        }

        public event Action<bool> Changed;
    }
}
