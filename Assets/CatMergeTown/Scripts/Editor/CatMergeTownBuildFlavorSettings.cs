using System;
using System.Linq;
using CatMergeTown.Timing;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 개발·QA / 출시 빌드 설정 전환 (메커닉 §3 time_scale, 조정 주체 = 빌드 설정).
    /// - Dev-QA: Development Build 켜기 + CMT_RELEASE 제거 → 처음 실행 배율 10, 디버그 메뉴 사용.
    /// - Release: Development Build 끄기 + CMT_RELEASE 추가 → 배율 1 고정, 디버그 메뉴 코드 제외.
    /// 심볼은 지금 선택된 빌드 대상(File > Build Settings 의 플랫폼)에 적용한다.
    /// 시간 배율 설정 에셋(Resources/CatMergeTown/TimeScaleConfig.asset)도 여기서 만든다.
    /// </summary>
    [InitializeOnLoad]
    public static class CatMergeTownBuildFlavorSettings
    {
        public const string ResourcesFolder = CatMergeTownSceneBuilder.Root + "/Resources";
        public const string ResourcesSubFolder = ResourcesFolder + "/CatMergeTown";
        public const string TimeScaleConfigPath = ResourcesSubFolder + "/TimeScaleConfig.asset";

        private const string MenuDev = "CatMergeTown/Build Settings/Dev-QA (time scale 10, debug menu)";
        private const string MenuRelease = "CatMergeTown/Build Settings/Release (time scale 1 fixed)";

        static CatMergeTownBuildFlavorSettings()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureTimeScaleConfig();
            };
        }

        [MenuItem("CatMergeTown/Setup/Create Time Scale Config")]
        public static void CreateTimeScaleConfigFromMenu()
        {
            var config = EnsureTimeScaleConfig();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        public static TimeScaleConfig EnsureTimeScaleConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<TimeScaleConfig>(TimeScaleConfigPath);
            if (config != null) return config;

            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
                AssetDatabase.CreateFolder(CatMergeTownSceneBuilder.Root, "Resources");
            if (!AssetDatabase.IsValidFolder(ResourcesSubFolder))
                AssetDatabase.CreateFolder(ResourcesFolder, "CatMergeTown");

            config = ScriptableObject.CreateInstance<TimeScaleConfig>();
            AssetDatabase.CreateAsset(config, TimeScaleConfigPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CatMergeTown] 시간 배율 설정 생성: {TimeScaleConfigPath}");
            return config;
        }

        // ---------- 빌드 설정 전환 ----------

        [MenuItem(MenuDev, priority = 100)]
        public static void ApplyDevQa()
        {
            EditorUserBuildSettings.development = true;
            SetReleaseDefine(false);
            Debug.Log("[CatMergeTown] 빌드 설정: 개발·QA (Development Build, 처음 실행 배율 10, 디버그 메뉴)");
        }

        [MenuItem(MenuRelease, priority = 101)]
        public static void ApplyRelease()
        {
            EditorUserBuildSettings.development = false;
            SetReleaseDefine(true);
            Debug.Log("[CatMergeTown] 빌드 설정: 출시 (배율 1 고정, 디버그 메뉴 없음)");
        }

        // ---------- 12-14 치트 드롭다운 빌드 포함 켜기/끄기 ----------

        private const string MenuCheats = "CatMergeTown/Build Settings/Cheats in Build (치트 드롭다운)";

        [MenuItem(MenuCheats, priority = 120)]
        public static void ToggleCheats() => SetCheatsInBuild(!CheatsInBuild());

        [MenuItem(MenuCheats, true)]
        private static bool ValidateCheats()
        {
            Menu.SetChecked(MenuCheats, CheatsInBuild());
            return true;
        }

        /// <summary>지금 설정으로 빌드하면 치트가 들어가는가 (출시 설정이면 항상 빠진다).</summary>
        public static bool CheatsInBuild() =>
            !IsReleaseSettings() && !HasDefine(GetDefines(), CatMergeTown.Debugging.Cheats.NoCheatsDefine);

        public static void SetCheatsInBuild(bool on)
        {
            string before = GetDefines();
            string sym = CatMergeTown.Debugging.Cheats.NoCheatsDefine;
            string after = on ? RemoveDefine(before, sym) : AddDefine(before, sym);
            if (after != before) PlayerSettings.SetScriptingDefineSymbols(CurrentTarget, after);
            Debug.Log($"[CatMergeTown] 빌드 치트: {(on ? "켬" : "끔")}");
        }

        [MenuItem(MenuDev, true)]
        private static bool ValidateDev()
        {
            Menu.SetChecked(MenuDev, !IsReleaseSettings());
            return true;
        }

        [MenuItem(MenuRelease, true)]
        private static bool ValidateRelease()
        {
            Menu.SetChecked(MenuRelease, IsReleaseSettings());
            return true;
        }

        /// <summary>지금 빌드 설정으로 빌드하면 출시 빌드가 되는가.</summary>
        public static bool IsReleaseSettings()
        {
            bool hasDefine = HasDefine(GetDefines(), BuildFlavor.ReleaseDefine);
            return !BuildFlavor.Resolve(hasDefine, EditorUserBuildSettings.development);
        }

        private static NamedBuildTarget CurrentTarget =>
            NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);

        private static string GetDefines()
        {
            return PlayerSettings.GetScriptingDefineSymbols(CurrentTarget);
        }

        private static void SetReleaseDefine(bool on)
        {
            string before = GetDefines();
            string after = on ? AddDefine(before, BuildFlavor.ReleaseDefine) : RemoveDefine(before, BuildFlavor.ReleaseDefine);
            if (after != before) PlayerSettings.SetScriptingDefineSymbols(CurrentTarget, after);
        }

        // ---------- 심볼 문자열 처리 (테스트용 공개) ----------

        private static string[] Split(string defines)
        {
            return (defines ?? string.Empty)
                .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToArray();
        }

        public static bool HasDefine(string defines, string symbol)
        {
            return Split(defines).Contains(symbol);
        }

        public static string AddDefine(string defines, string symbol)
        {
            var list = Split(defines).ToList();
            if (!list.Contains(symbol)) list.Add(symbol);
            return string.Join(";", list);
        }

        public static string RemoveDefine(string defines, string symbol)
        {
            return string.Join(";", Split(defines).Where(s => s != symbol));
        }
    }

    /// <summary>빌드 직전에 이번 빌드가 어느 종류인지 로그로 남긴다.</summary>
    public sealed class CatMergeTownBuildFlavorReporter : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            CatMergeTownBuildFlavorSettings.EnsureTimeScaleConfig();

            var group = BuildPipeline.GetBuildTargetGroup(report.summary.platform);
            string defines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group));
            bool hasDefine = CatMergeTownBuildFlavorSettings.HasDefine(defines, BuildFlavor.ReleaseDefine);
            bool development = (report.summary.options & BuildOptions.Development) != 0;

            if (BuildFlavor.Resolve(hasDefine, development))
                Debug.Log("[CatMergeTown] 개발·QA 빌드: 처음 실행 시간 배율 10, 디버그 메뉴 1~60배");
            else
                Debug.Log("[CatMergeTown] 출시 빌드: 시간 배율 1 고정, 디버그 메뉴 없음");

            if (hasDefine && development)
                Debug.LogWarning($"[CatMergeTown] Development Build 와 {BuildFlavor.ReleaseDefine} 가 함께 켜져 있습니다. 출시 동작(배율 1)으로 빌드됩니다.");
        }
    }
}
