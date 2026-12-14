using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 윈도우 사용자 이름이 한글이면 유니티 6 안드로이드 빌드가 실패한다
    /// (CMake 단계가 C:\Users\한글\.gradle 경로를 읽지 못함, CXX1429).
    /// 그럴 때만 Gradle 폴더와 임시 폴더를 프로젝트 드라이브의 영문 경로(예: D:\GradleCache)로 바꾼다. 이 유니티 실행 안에서만 적용된다.
    /// </summary>
    internal sealed class CatMergeTownGradleHome : IPreprocessBuildWithReport
    {
        private const string Variable = "GRADLE_USER_HOME";
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            string now = Environment.GetEnvironmentVariable(Variable);
            if (string.IsNullOrEmpty(now))
                now = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gradle");
            if (now.All(c => c < 128)) return;
            string home = Path.Combine(Path.GetPathRoot(Path.GetFullPath(Application.dataPath)), "GradleCache");
            string temp = Path.Combine(home, "tmp"); // 임시 폴더도 C:\Users\한글 아래라 같은 오류가 난다
            Directory.CreateDirectory(temp);
            Environment.SetEnvironmentVariable(Variable, home);
            Environment.SetEnvironmentVariable("TEMP", temp);
            Environment.SetEnvironmentVariable("TMP", temp);
            Debug.Log("[CMT-BUILD] Gradle 폴더: " + home + " (사용자 폴더 이름이 한글)");
        }
    }
}
