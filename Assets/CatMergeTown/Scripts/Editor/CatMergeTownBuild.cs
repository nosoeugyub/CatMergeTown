using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using CatMergeTown.Timing;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 명령줄(Jenkins) 빌드 진입점.
    ///   Unity.exe -batchmode -nographics -quit -projectPath . -buildTarget Android
    ///     -executeMethod CatMergeTown.Editor.CatMergeTownBuild.BuildAndroid
    ///     -cmtOutput Builds/Android/CatMergeTown.apk -cmtFlavor dev -cmtBuildNumber 12
    /// -cmtFlavor dev     : Development Build + 시간 배율 10 + 디버그 메뉴 (기본)
    /// -cmtFlavor release : 배율 1 고정, 디버그 메뉴 제외
    /// -cmtCheats on|off  : 12-14 치트 드롭다운 넣기/빼기 (기본: dev = on, release = 항상 off)
    /// 서명: 환경 변수 CMT_KEYSTORE_PATH / CMT_KEYSTORE_PASS / CMT_KEY_ALIAS / CMT_KEY_PASS 가 있으면 그 키로,
    ///       없으면 Unity 디버그 키로 서명 (테스트 설치용).
    /// 빌드 설정은 이 실행 안에서만 바꾸고 저장소에 커밋하지 않는다 (Jenkins 작업 폴더 전용).
    /// </summary>
    public static class CatMergeTownBuild
    {
        public static void BuildAndroid()
        {
            var code = 1;
            try
            {
                code = DoBuildAndroid() ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[CMT-BUILD] 예외: " + e);
            }
            EditorApplication.Exit(code);
        }

        private static bool DoBuildAndroid()
        {
            var output = Arg("-cmtOutput") ?? "Builds/Android/CatMergeTown.apk";
            var flavor = (Arg("-cmtFlavor") ?? "dev").ToLowerInvariant();
            var release = flavor == "release";
            var alphaDemoAds = string.Equals(Arg("-cmtAlphaDemo"), "on", StringComparison.OrdinalIgnoreCase);
            if (alphaDemoAds && !release) throw new ArgumentException("Alpha demo ads require -cmtFlavor release.");
            var alphaYouthAds = string.Equals(Arg("-cmtYouthDemo"), "on", StringComparison.OrdinalIgnoreCase);
            if (alphaYouthAds && (!alphaDemoAds || !CatMergeTown.Services.ServicesConfig.Current.HasYouthAdsPrivacyPage))
                throw new ArgumentException("Youth demo requires -cmtAlphaDemo on and the approved HTTPS youth privacy notice in services.json.");
            var closed = ClosedNoAgeQaRequested;
            if (closed && (!release || !alphaDemoAds || alphaYouthAds || !output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Closed no-age QA requires Android AAB, -cmtFlavor release and -cmtAlphaDemo on, without -cmtYouthDemo.");
            if (closed && !CatMergeTown.Services.ServicesConfig.Current.HasClosedNoAgePrivacyPage &&
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CMT_KEYSTORE_PATH")))
                throw new ArgumentException("Upload-signed no-age QA is blocked until its separate HTTPS notice is configured.");
            if (alphaDemoAds) Debug.Log("[CMT-BUILD] CLOSED ALPHA: official demo units only; never promote this artifact.");
            var buildNumber = int.TryParse(Arg("-cmtBuildNumber"), out var n) && n > 0 ? n : 1;
            var aab = output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            // 개발·QA / 출시 설정 (CatMergeTownBuildFlavorSettings 와 같은 규칙)
            var defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android)
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(d => d != BuildFlavor.ReleaseDefine && d != BuildFlavor.AlphaDemoAdsDefine && d != BuildFlavor.AlphaYouthAdsDefine
                  && d != BuildFlavor.ClosedNoAgeAdsDefine && d != CatMergeTown.Debugging.Cheats.NoCheatsDefine).ToList();
            if (release) defines.Add(BuildFlavor.ReleaseDefine);
            var cheats = !release && (Arg("-cmtCheats") ?? "on").ToLowerInvariant() != "off";
            if (!cheats) defines.Add(CatMergeTown.Debugging.Cheats.NoCheatsDefine);
            Debug.Log($"[CMT-BUILD] 치트: {(cheats ? "켬" : "끔")}");
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Android, string.Join(";", defines));
            CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig();

            // 64비트 전용 기기도 설치되도록 IL2CPP + ARM64
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.bundleVersionCode = buildNumber;
            EditorUserBuildSettings.buildAppBundle = aab;

            var ks = Environment.GetEnvironmentVariable("CMT_KEYSTORE_PATH");
            if (!string.IsNullOrEmpty(ks) && File.Exists(ks))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = ks;
                PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("CMT_KEYSTORE_PASS") ?? "";
                PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("CMT_KEY_ALIAS") ?? "";
                PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("CMT_KEY_PASS") ?? "";
                Debug.Log("[CMT-BUILD] 서명: 지정한 키스토어");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.Log("[CMT-BUILD] 서명: Unity 디버그 키 (테스트 설치용)");
            }

            // 작업별 "Add ... To Main Scene" 단계를 모두 실행해 메인 씬을 완성한다 (빈 씬으로 빌드되는 것 방지)
            if (!CatMergeTownSceneAssembler.Assemble())
            {
                Debug.LogError("[CMT-BUILD] 메인 씬 조립 실패 — 게임을 시작시키는 GameSaveBootstrap 이 씬에 없습니다.");
                return false;
            }

            // 아이콘·배경·사운드는 Addressables 로 불러온다 (T-054). 명령줄 BuildPlayer 는 Addressables 콘텐츠를
            // 자동으로 빌드하지 않아 APK 에 assets/aa 가 빠지고 기기에서 회색 상자로 나온다 → 직접 먼저 빌드한다.
            var aaError = CatMergeTownAddressablesSetup.BuildContent();
            if (aaError != null)
            {
                Debug.LogError("[CMT-BUILD] Addressables 빌드 실패: " + aaError);
                return false;
            }
            Debug.Log("[CMT-BUILD] Addressables 빌드 완료");

            var scenes =EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { CatMergeTownSceneBuilder.ScenePath };
            scenes = scenes.Where(File.Exists).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[CMT-BUILD] 빌드할 씬이 없습니다: " + CatMergeTownSceneBuilder.ScenePath);
                return false;
            }

            var dir = Path.GetDirectoryName(Path.GetFullPath(output));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                extraScriptingDefines = closed ? new[] { BuildFlavor.AlphaDemoAdsDefine, BuildFlavor.ClosedNoAgeAdsDefine }
                    : alphaYouthAds
                    ? new[] { BuildFlavor.AlphaDemoAdsDefine, BuildFlavor.AlphaYouthAdsDefine }
                    : alphaDemoAds ? new[] { BuildFlavor.AlphaDemoAdsDefine } : Array.Empty<string>(),
                options = release ? BuildOptions.None : BuildOptions.Development,
            };
            Debug.Log($"[CMT-BUILD] 시작: {flavor} #{buildNumber} → {output} (씬 {string.Join(", ", scenes)})");
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[CMT-BUILD] 결과: {summary.result} · 크기 {summary.totalSize / (1024f * 1024f):0.0}MB · 시간 {summary.totalTime} · 오류 {summary.totalErrors}");
            return summary.result == BuildResult.Succeeded;
        }

        internal static bool ClosedNoAgeQaRequested =>
            string.Equals(Arg("-cmtClosedNoAgeDemo"), "on", StringComparison.OrdinalIgnoreCase);

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }
    }

    public sealed class ClosedNoAgeAndroidSealing : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!CatMergeTownBuild.ClosedNoAgeQaRequested) return;

            // Unity gives us the generated unityLibrary path.
            var root = Directory.GetParent(path)?.FullName ?? throw new InvalidOperationException("Missing Gradle root.");
            var manifestPath = Path.Combine(root, "launcher", "src", "main", "AndroidManifest.xml");
            var manifest = XDocument.Load(manifestPath);
            var element = manifest.Root ?? throw new InvalidOperationException("Missing launcher manifest.");
            XNamespace android = "http://schemas.android.com/apk/res/android";
            XNamespace tools = "http://schemas.android.com/tools";
            const string permission = "com.google.android.gms.permission.AD_ID";
            element.Elements().Where(e => (string)e.Attribute(android + "name") == permission).Remove();
            element.Add(new XElement("uses-permission", new XAttribute(android + "name", permission),
                new XAttribute(tools + "node", "remove")));
            manifest.Save(manifestPath);

            // Exclude the whole mediation/partner Android runtime graph from this variant,
            // even if EDM regenerated package dependencies during this build.
            var gradle = Path.Combine(root, "build.gradle");
            File.AppendAllText(gradle, @"\nallprojects {
    configurations.configureEach {
        exclude group: 'com.google.ads.mediation'
        exclude group: 'com.unity3d.ads'
        exclude group: 'com.applovin'
        exclude group: 'com.applovin.mediation'
    }
}
".Replace(@"\n", "\n"));
        }
    }
}
