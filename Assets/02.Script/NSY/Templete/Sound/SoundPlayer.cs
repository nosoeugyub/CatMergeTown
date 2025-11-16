using UnityEngine;

namespace ALBUSDEV.Sound
{
    public class SoundPlayer : MonoBehaviour
    {
        [HideInInspector] public AudioSource source;

        private void Awake()
        {
            source = GetComponent<AudioSource>();
        }

        public void Play(AudioClip clip, Vector3? position = null, bool isMuted = false)
        {
            if (position.HasValue)
            {
                transform.position = position.Value;
                source.spatialBlend = 1f;
            }
            else
            {
                source.spatialBlend = 0f;
            }

            source.mute = isMuted;
            source.PlayOneShot(clip);
        }

        public void PlayLoop(AudioClip clip, Transform parent = null)
        {
            if (parent != null)
            {
                transform.SetParent(parent);
                transform.localPosition = Vector3.zero;
                source.spatialBlend = 1f;
            }
            else
            {
                source.spatialBlend = 0f;
            }

            source.clip = clip;
            source.loop = true;
            source.Play();
        }

        public void Stop()
        {
            source.Stop();
            source.clip = null;
        }

        public void SetMute(bool isMuted) => source.mute = isMuted;
    }
}