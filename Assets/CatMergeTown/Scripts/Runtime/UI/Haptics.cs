using UnityEngine;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 짧은 진동 (T-087 손맛). 안드로이드는 Vibrator 를 ms 단위로 직접 부른다 (Handheld.Vibrate 는 0.5초로 너무 길다).
    /// iOS·에디터는 강한 피드백(Heavy)만 Handheld.Vibrate, 나머지는 무시.
    /// 같은 프레임에 여러 번 불러도 1번만 울린다. Enabled(PlayerPrefs) 로 끌 수 있다.
    /// </summary>
    public static class Haptics
    {
        private const string PrefKey = "cmt.haptics";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(PrefKey, 1) == 1;
            set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private static int _lastFrame = -1;

        /// <summary>버튼·드래그 집기 (약하게).</summary>
        public static void Light() => Vibrate(12);

        /// <summary>머지·생산 (중간).</summary>
        public static void Medium() => Vibrate(25);

        /// <summary>납품·보상 (강하게).</summary>
        public static void Heavy() => Vibrate(45, true);

        private static void Vibrate(long ms, bool heavy = false)
        {
            if (!Application.isPlaying || !Enabled || Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    vibrator?.Call("vibrate", ms);
                }
            }
            catch (System.Exception)
            {
                if (heavy) Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (heavy) Handheld.Vibrate();
#else
            // 에디터·PC: 진동 없음. (Handheld.Vibrate 참조가 있어야 안드로이드 VIBRATE 권한이 자동으로 들어간다 — 위 catch 참고)
#endif
        }
    }
}
