using UnityEngine;

namespace CatMergeTown.Timing
{
    /// <summary>
    /// 게임 전체가 공유하는 시간 서비스 진입점. 에너지·쿨타임 코드는 GameTime.Now 를 쓴다.
    /// 설정은 Resources/CatMergeTown/TimeScaleConfig 에서 읽는다.
    /// </summary>
    public static class GameTime
    {
        public const string ConfigResourcePath = "CatMergeTown/TimeScaleConfig";

        private static GameTimeService _service;

        public static GameTimeService Service => _service ??= CreateDefault();

        /// <summary>게임 시각 (Unix 초).</summary>
        public static double Now => Service.Now;

        public static float Scale => Service.Scale;

        public static TimeScaleConfig LoadConfig()
        {
            var config = Resources.Load<TimeScaleConfig>(ConfigResourcePath);
            if (config != null) return config;

            Debug.LogWarning($"[CatMergeTown] Resources/{ConfigResourcePath} 가 없어 기본값을 씁니다. " +
                             "메뉴 CatMergeTown/Setup/Create Time Scale Config 를 실행하세요.");
            return ScriptableObject.CreateInstance<TimeScaleConfig>();
        }

        private static GameTimeService CreateDefault()
        {
            return new GameTimeService(LoadConfig(), BuildFlavor.IsDevOrQa,
                new SystemRealClock(), new PlayerPrefsTimeStateStore());
        }

        /// <summary>테스트 등에서 서비스를 바꿔 끼운다. null 이면 다음 접근 때 기본 서비스를 다시 만든다.</summary>
        public static void SetService(GameTimeService service)
        {
            _service = service;
        }

        // Enter Play Mode 에서 도메인 리로드를 꺼도 이전 상태가 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _service = null;
        }
    }
}
