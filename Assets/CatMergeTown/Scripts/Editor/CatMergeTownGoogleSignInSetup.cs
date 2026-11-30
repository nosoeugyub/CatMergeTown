using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-057 구글 로그인(Android) 빌드 설정 점검 도구.
    /// - 메뉴 CatMergeTown/Android/Switch Build Target To Android : 빌드 대상 전환
    /// - 메뉴 CatMergeTown/Android/Check Google Sign-In Setup : 패키지 이름·플러그인·서명 키 점검 + SHA-1 확인 방법 출력
    /// 서명 키 값은 저장소에 넣지 않는다 — 빌드 스크립트(CatMergeTownBuild)가 환경 변수 CMT_KEYSTORE_PATH 등에서 읽는다.
    /// 설정 방법: Assets/CatMergeTown/Docs/T-057_구글로그인_설정방법.md
    /// </summary>
    public static class CatMergeTownGoogleSignInSetup
    {
        public const string ExpectedPackageName = "com.nosoeugyub.catmergetown";
        public const string PluginFolder = "Assets/CatMergeTown/Plugins/Android/CmtGoogleSignIn.androidlib";
        public const int MinAndroidSdk = 21; // play-services-auth 20.x 최소 요구보다 넉넉히

        public static readonly string[] PluginFiles =
        {
            "AndroidManifest.xml",
            "build.gradle",
            "project.properties",
            "proguard-rules.pro",
            "src/com/nosoeugyub/catmergetown/googlesignin/CmtGoogleSignIn.java",
            "src/com/nosoeugyub/catmergetown/googlesignin/CmtGoogleSignInActivity.java",
        };

        [MenuItem("CatMergeTown/Android/Switch Build Target To Android")]
        public static void SwitchToAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
            {
                Debug.Log("[CMT-GOOGLE] 이미 Android 빌드 대상이다.");
                return;
            }
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Debug.Log(ok ? "[CMT-GOOGLE] Android 빌드 대상으로 전환했다." : "[CMT-GOOGLE] Android 전환 실패 (Android Build Support 모듈 설치 확인).");
        }

        [MenuItem("CatMergeTown/Android/Check Google Sign-In Setup")]
        public static void CheckMenu()
        {
            var issues = Validate();
            if (issues.Count == 0) Debug.Log("[CMT-GOOGLE] 구글 로그인 빌드 설정 이상 없음.");
            foreach (var i in issues) Debug.LogWarning("[CMT-GOOGLE] " + i);

            var ks = System.Environment.GetEnvironmentVariable("CMT_KEYSTORE_PATH");
            Debug.Log(string.IsNullOrEmpty(ks)
                ? "[CMT-GOOGLE] 서명: 환경 변수 CMT_KEYSTORE_PATH 없음 → Unity 디버그 키로 서명된다. 디버그 키 SHA-1:\n" +
                  "  keytool -list -v -keystore \"%USERPROFILE%\\.android\\debug.keystore\" -alias androiddebugkey -storepass android -keypass android"
                : $"[CMT-GOOGLE] 서명: {ks}. SHA-1:\n  keytool -list -v -keystore \"{ks}\" -alias <CMT_KEY_ALIAS>");
            Debug.Log($"[CMT-GOOGLE] 구글 클라우드 콘솔 → OAuth 클라이언트 ID (Android) 에 패키지 이름 {PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android)} 와 위 SHA-1 을 등록한다.");
        }

        /// <summary>문제 목록 (비면 정상). EditMode 테스트도 쓴다.</summary>
        public static List<string> Validate()
        {
            var issues = new List<string>();
            var id = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
            if (id != ExpectedPackageName)
                issues.Add($"Android 패키지 이름이 {ExpectedPackageName} 가 아니다 (현재 {id}). 구글 콘솔 등록값과 같아야 한다.");
            if ((int)PlayerSettings.Android.minSdkVersion < MinAndroidSdk)
                issues.Add($"Android 최소 SDK 가 {MinAndroidSdk} 미만이다 (현재 {PlayerSettings.Android.minSdkVersion}).");
            foreach (var f in PluginFiles)
                if (!File.Exists(Path.Combine(PluginFolder, f)))
                    issues.Add($"구글 로그인 플러그인 파일 없음: {PluginFolder}/{f}");
            return issues;
        }
    }
}
