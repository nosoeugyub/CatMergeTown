using ALBUSDEV.Sound;
using UnityEngine;


public class SoundIniter : MonoBehaviour
{
    void Start()
    {
        int SFXFlag = PlayerPrefs.GetInt(Utill_String.PlayerPrefsKey.SFX_MUTE, 0);
        int BGMFlag = PlayerPrefs.GetInt(Utill_String.PlayerPrefsKey.BGM_MUTE, 0);

        SoundManager.Instance.IsSFXMute = SFXFlag == 0 ? false : true;
        SoundManager.Instance.IsBGMMute = BGMFlag == 0 ? false : true;

        AudioSettings.OnAudioConfigurationChanged += ALBUSDEV.Sound.SoundManager.Instance.OnAudioConfigurationChanged;
    }
}