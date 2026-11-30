using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using CatMergeTown.Timing;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
#endif

namespace CatMergeTown.Editor
{
    /// <summary>
    /// T-058 Apple 로그인(iOS) 빌드 설정 도구.
    /// - Xcode 프로젝트 후처리: AuthenticationServices.framework 연결 + 권한 파일(.entitlements)에 Sign in with Apple 추가
    ///   (iOS 빌드 대상일 때만 컴파일된다 — iOS Build Support 모듈이 없는 PC 에서도 이 파일은 컴파일된다)
    /// - 메뉴 CatMergeTown/iOS/Switch Build Target To iOS · Check Apple Sign-In Setup · Build Xcode Project
    /// - 명령줄: -buildTarget iOS -executeMethod CatMergeTown.Editor.CatMergeTownAppleSignInSetup.BuildIOS -cmtOutput Builds/iOS
    /// 설정 방법: Assets/CatMergeTown/Docs/T-058_Apple로그인_설정방법.md
    /// </summary>
    public static class CatMergeTownAppleSignInSetup
    {
        public const string ExpectedBundleId = "com.nosoeugyub.catmergetown";
        public const string PluginFile = "Assets/CatMergeTown/Plugins/iOS/CmtAppleSignIn.mm";
        public const string EntitlementKey = "com.apple.developer.applesignin";
        public const string EntitlementValue = "Default";
        /// <summary>권한 파일이 아직 없을 때 만들 위치 (Xcode 프로젝트 폴더 기준).</summary>
        public const string DefaultEntitlementsPath = "Unity-iPhone/CatMergeTown.entitlements";
        public const string Framework = "AuthenticationServices.framework";
        public const string DefaultOutput = "Builds/iOS";

        // ───────── 권한 파일(plist) — 순수 함수 (EditMode 테스트) ─────────

        /// <summary>권한 파일 내용에 Sign in with Apple(Default) 이 있는가.</summary>
        public static bool HasSignInWithApple(string plistXml)
        {
            if (string.IsNullOrWhiteSpace(plistXml)) return false;
            try
            {
                var dict = ParsePlist(plistXml).Root?.Element("dict");
                var array = ValueAfterKey(dict, EntitlementKey);
                return array != null && array.Name == "array" &&
                       array.Elements("string").Any(s => s.Value == EntitlementValue);
            }
            catch (System.Xml.XmlException)
            {
                return false;
            }
        }

        /// <summary>
        /// 권한 파일 내용에 Sign in with Apple 을 넣은 결과 (다른 권한은 그대로 둔다).
        /// existing 이 비었거나 깨졌으면 새 plist 를 만든다.
        /// </summary>
        public static string EnsureSignInWithApple(string existing)
        {
            XDocument doc = null;
            if (!string.IsNullOrWhiteSpace(existing))
            {
                try { doc = ParsePlist(existing); }
                catch (System.Xml.XmlException) { doc = null; }
            }
            if (doc?.Root == null || doc.Root.Name != "plist")
            {
                doc = new XDocument(
                    new XDocumentType("plist", "-//Apple//DTD PLIST 1.0//EN", "http://www.apple.com/DTDs/PropertyList-1.0.dtd", null),
                    new XElement("plist", new XAttribute("version", "1.0"), new XElement("dict")));
            }
            var dict = doc.Root.Element("dict");
            if (dict == null)
            {
                dict = new XElement("dict");
                doc.Root.Add(dict);
            }

            var value = ValueAfterKey(dict, EntitlementKey);
            if (value == null)
            {
                dict.Add(new XElement("key", EntitlementKey), new XElement("array", new XElement("string", EntitlementValue)));
            }
            else if (value.Name != "array")
            {
                value.ReplaceWith(new XElement("array", new XElement("string", EntitlementValue)));
            }
            else if (!value.Elements("string").Any(s => s.Value == EntitlementValue))
            {
                value.Add(new XElement("string", EntitlementValue));
            }

            var decl = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n";
            return decl + doc.ToString() + "\n";
        }

        /// <summary>plist 파싱 (DOCTYPE 의 외부 DTD 는 읽지 않는다).</summary>
        private static XDocument ParsePlist(string xml)
        {
            var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Ignore, XmlResolver = null };
            using (var sr = new StringReader(xml))
            using (var reader = System.Xml.XmlReader.Create(sr, settings))
                return XDocument.Load(reader);
        }

        private static XElement ValueAfterKey(XElement dict, string key)
        {
            if (dict == null) return null;
            var keyEl = dict.Elements("key").FirstOrDefault(k => k.Value == key);
            return keyEl?.ElementsAfterSelf().FirstOrDefault();
        }

        // ───────── 설정 점검 ─────────

        /// <summary>문제 목록 (비면 정상). EditMode 테스트도 쓴다.</summary>
        public static List<string> Validate()
        {
            var issues = new List<string>();
            var id = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.iOS);
            if (id != ExpectedBundleId)
                issues.Add($"iOS 번들 ID 가 {ExpectedBundleId} 가 아니다 (현재 {id}). Apple 개발자 계정의 App ID 와 같아야 한다.");
            if (!File.Exists(PluginFile))
                issues.Add($"Apple 로그인 플러그인 파일 없음: {PluginFile}");
            return issues;
        }

        [MenuItem("CatMergeTown/iOS/Check Apple Sign-In Setup")]
        public static void CheckMenu()
        {
            var issues = Validate();
            if (issues.Count == 0) Debug.Log("[CMT-APPLE] Apple 로그인 빌드 설정 이상 없음.");
            foreach (var i in issues) Debug.LogWarning("[CMT-APPLE] " + i);
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                Debug.LogWarning("[CMT-APPLE] 이 Unity 에 iOS Build Support 모듈이 없다 → Unity Hub 에서 2022.3.62f3 에 모듈 추가.");
            var team = PlayerSettings.iOS.appleDeveloperTeamID;
            Debug.Log(string.IsNullOrEmpty(team)
                ? "[CMT-APPLE] Player Settings > iOS > Signing Team ID 가 비어 있다 → Xcode 에서 Team 을 고르거나 여기 입력."
                : $"[CMT-APPLE] Team ID: {team}");
            Debug.Log($"[CMT-APPLE] Apple Developer → Identifiers → App ID {PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.iOS)} 에서 Sign In with Apple 을 켠다.");
        }

        [MenuItem("CatMergeTown/iOS/Switch Build Target To iOS")]
        public static void SwitchToIOS()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS)
            {
                Debug.Log("[CMT-APPLE] 이미 iOS 빌드 대상이다.");
                return;
            }
            bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
            Debug.Log(ok ? "[CMT-APPLE] iOS 빌드 대상으로 전환했다." : "[CMT-APPLE] iOS 전환 실패 (iOS Build Support 모듈 설치 확인).");
        }

        // ───────── Xcode 프로젝트 만들기 ─────────

        [MenuItem("CatMergeTown/iOS/Build Xcode Project")]
        public static void BuildMenu()
        {
            if (DoBuildIOS(DefaultOutput, release: false))
                EditorUtility.RevealInFinder(DefaultOutput);
        }

        /// <summary>명령줄 진입점. -cmtOutput 폴더(기본 Builds/iOS), -cmtFlavor dev|release.</summary>
        public static void BuildIOS()
        {
            var code = 1;
            try
            {
                var output = Arg("-cmtOutput") ?? DefaultOutput;
                var release = (Arg("-cmtFlavor") ?? "dev").ToLowerInvariant() == "release";
                code = DoBuildIOS(output, release) ? 0 : 1;
            }
            catch (Exception e)
            {
                Debug.LogError("[CMT-APPLE] 예외: " + e);
            }
            EditorApplication.Exit(code);
        }

        /// <summary>Xcode 프로젝트를 만들고, 권한 파일에 Sign in with Apple 이 들어갔는지 확인한다.</summary>
        public static bool DoBuildIOS(string output, bool release)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                Debug.LogError("[CMT-APPLE] iOS Build Support 모듈이 없어 Xcode 프로젝트를 만들 수 없다.");
                return false;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);

            var defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.iOS)
                .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(d => d != BuildFlavor.ReleaseDefine).ToList();
            if (release) defines.Add(BuildFlavor.ReleaseDefine);
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.iOS, string.Join(";", defines));
            CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig();

            if (!CatMergeTownSceneAssembler.Assemble())
            {
                Debug.LogError("[CMT-APPLE] 메인 씬 조립 실패.");
                return false;
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).Where(File.Exists).ToArray();
            if (scenes.Length == 0) scenes = new[] { CatMergeTownSceneBuilder.ScenePath }.Where(File.Exists).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[CMT-APPLE] 빌드할 씬이 없다.");
                return false;
            }

            Directory.CreateDirectory(output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = release ? BuildOptions.None : BuildOptions.Development,
            });
            Debug.Log($"[CMT-APPLE] Xcode 프로젝트 결과: {report.summary.result} · 오류 {report.summary.totalErrors} → {output}");
            if (report.summary.result != BuildResult.Succeeded) return false;

            var ent = Path.Combine(output, DefaultEntitlementsPath);
            var found = FindEntitlementsFile(output);
            if (found == null || !HasSignInWithApple(File.ReadAllText(found)))
            {
                Debug.LogError($"[CMT-APPLE] 권한 파일에 Sign in with Apple 이 없다 ({found ?? ent}).");
                return false;
            }
            Debug.Log($"[CMT-APPLE] 권한 파일 확인: {found} 에 {EntitlementKey} = [{EntitlementValue}]");
            return true;
        }

        /// <summary>Xcode 프로젝트 폴더에서 .entitlements 파일 찾기 (우리가 만든 기본 위치 우선).</summary>
        public static string FindEntitlementsFile(string xcodeProjectDir)
        {
            var preferred = Path.Combine(xcodeProjectDir, DefaultEntitlementsPath);
            if (File.Exists(preferred)) return preferred;
            if (!Directory.Exists(xcodeProjectDir)) return null;
            return Directory.GetFiles(xcodeProjectDir, "*.entitlements", SearchOption.AllDirectories).FirstOrDefault();
        }

        private static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

#if UNITY_IOS
        // ───────── Xcode 프로젝트 후처리 (iOS 빌드 때 자동) ─────────

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string buildPath)
        {
            if (target != BuildTarget.iOS) return;

            var projPath = PBXProject.GetPBXProjectPath(buildPath);
            var proj = new PBXProject();
            proj.ReadFromFile(projPath);
            var mainGuid = proj.GetUnityMainTargetGuid();
            var frameworkGuid = proj.GetUnityFrameworkTargetGuid();

            // 플러그인(.mm)은 UnityFramework 대상에 들어간다. iOS 12 기기에서도 실행되도록 약하게(weak) 연결.
            proj.AddFrameworkToProject(frameworkGuid, Framework, true);

            var entRel = proj.GetBuildPropertyForAnyConfig(mainGuid, "CODE_SIGN_ENTITLEMENTS");
            if (string.IsNullOrEmpty(entRel)) entRel = DefaultEntitlementsPath;
            proj.WriteToFile(projPath);

            // Signing & Capabilities 에 Sign in with Apple 추가 + 권한 파일 연결
            var caps = new ProjectCapabilityManager(projPath, entRel, null, mainGuid);
            caps.AddSignInWithApple();
            caps.WriteToFile();

            // 확인 + 보정: 권한 파일에 키가 없으면 직접 넣는다
            var entAbs = Path.Combine(buildPath, entRel);
            var text = File.Exists(entAbs) ? File.ReadAllText(entAbs) : null;
            if (!HasSignInWithApple(text))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entAbs));
                File.WriteAllText(entAbs, EnsureSignInWithApple(text));
                proj = new PBXProject();
                proj.ReadFromFile(projPath);
                if (!proj.ContainsFileByProjectPath(entRel)) proj.AddFile(entRel, entRel);
                proj.SetBuildProperty(mainGuid, "CODE_SIGN_ENTITLEMENTS", entRel);
                proj.WriteToFile(projPath);
            }
            Debug.Log($"[CMT-APPLE] Xcode 후처리: {Framework} 연결, 권한 파일 {entRel} 에 Sign in with Apple 추가.");
        }
#endif
    }
}
