using UnityEngine;

namespace CatMergeTown.Audio
{
    /// <summary>
    /// 실제로 소리를 내는 쪽 (T-046). GameAudioDirector 는 "무엇을 언제" 만 정하고 재생은 여기에 맡긴다.
    /// EditMode 테스트는 가짜 재생기를 넣어 재생 요청 횟수를 센다.
    /// </summary>
    public interface ISoundPlayer
    {
        /// <summary>효과음 1회 재생 요청. clip 이 없어도(아직 에셋이 없을 때) 요청은 온다.</summary>
        void PlaySfx(SfxEvent evt, AudioClip clip, float volume);

        /// <summary>배경음 교체 요청 (곡이 바뀔 때만 1번). fadeSec 동안 줄였다 키운다.</summary>
        void PlayBgm(BgmTrack track, AudioClip clip, float volume, float fadeSec);

        /// <summary>소리 끄기 — BGM·SFX 모두에 적용.</summary>
        void SetMuted(bool muted);

        /// <summary>설정 볼륨(0~1, T-075). 연결표 볼륨에 곱해 적용한다.</summary>
        void SetVolumes(float bgm, float sfx);

        /// <summary>매 프레임 (페이드 진행, 실제 시간).</summary>
        void Tick(float unscaledDt);
    }

    /// <summary>AudioSource 2개(효과음·배경음)로 재생하는 기본 재생기. 곡 교체 시 페이드(설정 bgmFadeSec).</summary>
    public sealed class AudioSourceSoundPlayer : ISoundPlayer
    {
        private readonly AudioSource _sfx;
        private readonly AudioSource _bgm;
        private AudioClip _targetClip;
        private float _trackVolume = 1f;   // 연결표 볼륨 (AudioFxConfig.bgmVolume)
        private float _bgmSetting = 1f;    // 설정 볼륨 (T-075)
        private float _sfxSetting = 1f;
        private float _volume = 1f;        // 배경음 목표 볼륨 = 연결표 × 설정
        private float _fadeSec;
        private bool _fadingOut;
        private bool _fadingIn;

        /// <summary>host 에 AudioSource 2개를 새로 붙인다 (씬 조립이 안 된 경우·테스트).</summary>
        public AudioSourceSoundPlayer(GameObject host)
            : this(host.AddComponent<AudioSource>(), host.AddComponent<AudioSource>())
        {
        }

        /// <summary>씬 조립에서 연결한 AudioSource 2개를 쓴다 (T-075).</summary>
        public AudioSourceSoundPlayer(AudioSource sfx, AudioSource bgm)
        {
            _sfx = sfx;
            _bgm = bgm;
            Prepare(_sfx, loop: false);
            Prepare(_bgm, loop: true);
        }

        /// <summary>
        /// 재생기가 쓰는 AudioSource 기본 설정 (씬 조립도 같은 값을 넣는다, T-075):
        /// 자동 재생 끔 · 음소거 끔 · 2D · 볼륨이 0 이하/NaN 이면 1.
        /// </summary>
        public static void Prepare(AudioSource source, bool loop)
        {
            if (source == null) return;
            source.playOnAwake = false;
            source.loop = loop;
            source.mute = false;
            source.spatialBlend = 0f;
            if (float.IsNaN(source.volume) || source.volume <= 0f) source.volume = 1f;
        }

        public AudioSource SfxSource => _sfx;
        public AudioSource BgmSource => _bgm;
        public bool Muted { get; private set; }
        public float BgmSetting => _bgmSetting;
        public float SfxSetting => _sfxSetting;

        public void PlaySfx(SfxEvent evt, AudioClip clip, float volume)
        {
            if (Muted || clip == null || _sfx == null || !Application.isPlaying) return;
            _sfx.PlayOneShot(clip, volume * _sfxSetting);
        }

        public void PlayBgm(BgmTrack track, AudioClip clip, float volume, float fadeSec)
        {
            if (_bgm == null) return;
            _targetClip = clip;
            _trackVolume = volume;
            _volume = volume * _bgmSetting;
            _fadeSec = fadeSec;
            if (fadeSec <= 0f || _bgm.clip == null || !_bgm.isPlaying)
            {
                ApplyClip();
                _bgm.volume = _volume;
                _fadingOut = _fadingIn = false;
            }
            else
            {
                _fadingOut = true;
                _fadingIn = false;
            }
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            // 곡은 계속 흘러가게 두고 소리만 끈다 (다시 켜면 이어서 들린다).
            if (_sfx != null) _sfx.mute = muted;
            if (_bgm != null) _bgm.mute = muted;
        }

        public void SetVolumes(float bgm, float sfx)
        {
            _bgmSetting = SoundSettings.SanitizeVolume(bgm);
            _sfxSetting = SoundSettings.SanitizeVolume(sfx);
            _volume = _trackVolume * _bgmSetting;
            if (_bgm != null && !_fadingOut && !_fadingIn) _bgm.volume = _volume;
        }

        public void Tick(float dt)
        {
            if (_bgm == null || (!_fadingOut && !_fadingIn)) return;
            float half = Mathf.Max(0.01f, _fadeSec * 0.5f);
            float step = Mathf.Max(0.0001f, _volume) * dt / half;
            if (_fadingOut)
            {
                _bgm.volume = Mathf.Max(0f, _bgm.volume - step);
                if (_bgm.volume > 0f) return;
                ApplyClip();
                _fadingOut = false;
                _fadingIn = true;
                return;
            }
            _bgm.volume = Mathf.Min(_volume, _bgm.volume + step);
            if (_bgm.volume >= _volume) _fadingIn = false;
        }

        private void ApplyClip()
        {
            _bgm.clip = _targetClip;
            _bgm.loop = true;
            if (_targetClip != null && Application.isPlaying) _bgm.Play();
            else _bgm.Stop();
        }
    }
}
