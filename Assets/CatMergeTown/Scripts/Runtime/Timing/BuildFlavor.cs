using UnityEngine;

namespace CatMergeTown.Timing
{
    /// <summary>
    /// 빌드 종류 판별.
    /// - 개발·QA 빌드 = 에디터 또는 Development Build (Debug.isDebugBuild) 이고 CMT_RELEASE 가 없는 경우.
    /// - 출시 빌드 = 그 밖의 모든 경우 (Development Build 꺼짐, 또는 CMT_RELEASE 정의).
    ///   출시 빌드는 시간 배율 1 고정, 디버그 메뉴 없음.
    /// 빌드 설정 전환: 메뉴 CatMergeTown/Build Settings/...
    /// </summary>
    public static class BuildFlavor
    {
        /// <summary>출시 빌드 강제 스크립팅 심볼. 정의되면 디버그 메뉴 코드도 빌드에서 빠진다.</summary>
        public const string ReleaseDefine = "CMT_RELEASE";
        public const string AlphaDemoAdsDefine = "CMT_ALPHA_DEMO_ADS";
        public const string ClosedNoAgeAdsDefine = "CMT_CLOSED_QA_NO_AGE_ADS";
        public static bool HasClosedNoAgeAds
        {
            get
            {
#if CMT_CLOSED_QA_NO_AGE_ADS && CMT_ALPHA_DEMO_ADS && CMT_RELEASE && UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        public const string AlphaYouthAdsDefine = "CMT_ALPHA_YOUTH_ADS";

        public static bool HasAlphaYouthAds
        {
            get
            {
#if CMT_ALPHA_YOUTH_ADS && CMT_ALPHA_DEMO_ADS && CMT_RELEASE && UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static bool HasAlphaDemoAds
        {
            get
            {
#if CMT_ALPHA_DEMO_ADS && UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static bool HasReleaseDefine
        {
            get
            {
#if CMT_RELEASE
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>지금 실행 중인 빌드가 개발·QA 빌드인가.</summary>
        public static bool IsDevOrQa => Resolve(HasReleaseDefine, Debug.isDebugBuild);

        /// <summary>판별 규칙 (테스트용으로 분리).</summary>
        public static bool Resolve(bool hasReleaseDefine, bool isDebugBuild)
        {
            return !hasReleaseDefine && isDebugBuild;
        }
    }
}
