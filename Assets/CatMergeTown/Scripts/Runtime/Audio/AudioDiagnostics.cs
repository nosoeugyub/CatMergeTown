using UnityEngine;

namespace CatMergeTown.Audio
{
    /// <summary>지금 소리 상태 한 장 (T-075 기기 무음 점검용).</summary>
    public struct AudioStatus
    {
        public bool HasDirector;
        public float BgmVolume;
        public float SfxVolume;
        public bool Muted;
        public int ActiveListenerCount;
        public bool BgmSourceOk;   // AudioSource 있음 · mute 꺼짐 · volume > 0 (음소거 설정일 때는 mute 켜짐이 정상)
        public bool SfxSourceOk;
        public float AudioListenerVolume;
        public bool AudioListenerPaused;
        public BgmTrack CurrentBgm;

        public override string ToString() =>
            $"Audio director: {(HasDirector ? "OK" : "NONE")}  BGM: {CurrentBgm}\n" +
            $"Volume BGM {BgmVolume:0.00} / SFX {SfxVolume:0.00}  Muted: {(Muted ? "ON" : "off")}\n" +
            $"Listeners(active): {ActiveListenerCount}  Listener vol {AudioListenerVolume:0.00}{(AudioListenerPaused ? " PAUSED" : "")}\n" +
            $"BGM source: {(BgmSourceOk ? "OK" : "BAD")}  SFX source: {(SfxSourceOk ? "OK" : "BAD")}";
    }

    /// <summary>
    /// 디버그 메뉴(T-075)에서 쓰는 소리 점검 기능: 테스트 효과음 재생 · 현재 볼륨·음소거·Listener 상태.
    /// 화면 코드와 분리해 EditMode 테스트로 확인한다.
    /// </summary>
    public static class AudioDiagnostics
    {
        /// <summary>테스트 효과음 재생 요청 (씬의 GameAudioDirector 로). 디렉터가 없으면 false.</summary>
        public static bool PlayTestSfx()
        {
            var d = GameAudio.Active;
            if (d == null) return false;
            d.PlayTestSfx(SfxEvent.Button);
            return true;
        }

        /// <summary>켜져 있고(enabled) 활성 오브젝트에 붙은 AudioListener 수 (열린 모든 씬).</summary>
        public static int CountActiveListeners()
        {
            int n = 0;
            foreach (var l in Object.FindObjectsOfType<AudioListener>(false))
                if (l != null && l.enabled && l.gameObject.activeInHierarchy) n++;
            return n;
        }

        public static AudioStatus Capture()
        {
            var d = GameAudio.Active;
            var s = d != null ? d.Settings : SoundSettings.Current;
            return new AudioStatus
            {
                HasDirector = d != null,
                BgmVolume = s.BgmVolume,
                SfxVolume = s.SfxVolume,
                Muted = s.Muted,
                ActiveListenerCount = CountActiveListeners(),
                BgmSourceOk = d != null && SourceOk(d.BgmSource, s.Muted),
                SfxSourceOk = d != null && SourceOk(d.SfxSource, s.Muted),
                AudioListenerVolume = AudioListener.volume,
                AudioListenerPaused = AudioListener.pause,
                CurrentBgm = d != null ? d.CurrentBgm : BgmTrack.None,
            };
        }

        private static bool SourceOk(AudioSource src, bool muted) =>
            src != null && src.enabled && src.gameObject.activeInHierarchy && src.mute == muted && src.volume > 0f;
    }
}
