using CandyCoded.HapticFeedback;
using UnityEngine;

public static class Vibration
{

    public readonly static float vibrationInterval = 0.48f;
    public readonly static float trigger_vibrationInterval = 0.075f;

    private static bool isHapticOff = InitializeVibrationState();
    public static bool IsHapticOff
    {
        get => isHapticOff;
        set => SetVibrationState(value);
    }

    public static void Vibrate()
    {
        //if (isHapticOff) return;

        //HapticFeedback.LightFeedback();
    }

    // 1-> 진동꺼짐
    // 0-> 진동켜짐
    // 기본적으론 진동 켜져있는 상태로.
    private static bool InitializeVibrationState() => PlayerPrefs.GetInt(Utill_String.PlayerPrefsKey.HAPTIC, 0) == 1;

    private static void SetVibrationState(bool value)
    {
        if (isHapticOff != value)  // 값이 변경될 때만 저장
        {
            isHapticOff = value;
            PlayerPrefs.SetInt(Utill_String.PlayerPrefsKey.HAPTIC, value ? 1 : 0);
        }
    }
}
