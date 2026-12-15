using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 파이어베이스 설정(google-services.json)을 안드로이드 빌드에 넣는다. 그 파일은 Git 에 올리지 않는다.
    /// 찾는 순서: 환경 변수 CMT_FIREBASE_CONFIG → 프로젝트 폴더에서 위로 올라가며 CatMergeTown_Secrets/google-services.json
    /// (예: D:\CatMergeTown_Secrets\google-services.json 이면 이 PC 의 작업 폴더와 젠킨스 모두 찾는다).
    /// 없으면 분석·오류 수집이 꺼진 채로 빌드된다 (게임은 그대로).
    /// </summary>
    public sealed class CatMergeTownFirebaseConfig : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public const string EnvVariable = "CMT_FIREBASE_CONFIG";
        public const string SecretsFolder = "CatMergeTown_Secrets";
        public const string OutputPath = "Assets/CatMergeTown/Plugins/Android/CmtFirebase.androidlib/res/values/cmt_firebase.xml";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;
            Remove();
            string path = FindConfig();
            if (path == null)
            {
                Debug.Log("[CMT-BUILD] 파이어베이스: google-services.json 없음 → 분석·오류 수집 꺼짐");
                return;
            }
            string xml = BuildXml(File.ReadAllText(path), PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                Guid.NewGuid().ToString("N"), out string error);
            if (xml == null)
            {
                Debug.LogError("[CMT-BUILD] 파이어베이스 설정을 읽지 못했다 (" + path + "): " + error);
                return;
            }
            File.WriteAllText(OutputPath, xml, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(OutputPath);
            Debug.Log("[CMT-BUILD] 파이어베이스: 분석·오류 수집 켬");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android) Remove();
        }

        private static void Remove()
        {
            if (File.Exists(OutputPath)) AssetDatabase.DeleteAsset(OutputPath);
        }

        public static string FindConfig()
        {
            string env = Environment.GetEnvironmentVariable(EnvVariable);
            if (!string.IsNullOrWhiteSpace(env)) return File.Exists(env) ? env : null;
            var dir = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)));
            for (; dir != null; dir = dir.Parent)
            {
                string p = Path.Combine(dir.FullName, SecretsFolder, "google-services.json");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        // ── google-services.json 모양 (필요한 칸만) ──
        [Serializable] private class Root { public ProjectInfo project_info; public Client[] client; }
        [Serializable] private class ProjectInfo { public string project_number; public string project_id; public string storage_bucket; public string firebase_url; }
        [Serializable] private class Client { public ClientInfo client_info; public ApiKey[] api_key; }
        [Serializable] private class ClientInfo { public string mobilesdk_app_id; public AndroidInfo android_client_info; }
        [Serializable] private class AndroidInfo { public string package_name; }
        [Serializable] private class ApiKey { public string current_key; }

        /// <summary>구글 Gradle 플러그인이 만드는 것과 같은 리소스 값. 크래시리틱스는 빌드마다 다른 ID 가 있어야 켜진다.</summary>
        public static string BuildXml(string json, string packageName, string buildId, out string error)
        {
            error = null;
            Root root;
            try { root = JsonUtility.FromJson<Root>(json); }
            catch (ArgumentException e) { error = e.Message; return null; }
            var client = root?.client?.FirstOrDefault(c => c?.client_info?.android_client_info?.package_name == packageName);
            if (client == null) { error = "패키지 이름 " + packageName + " 의 앱이 없다"; return null; }
            string appId = client.client_info.mobilesdk_app_id;
            string key = client.api_key?.FirstOrDefault()?.current_key;
            if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(key) || string.IsNullOrEmpty(root.project_info?.project_id))
            {
                error = "앱 ID·키·프로젝트 ID 중 빈 값이 있다";
                return null;
            }
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<!-- 빌드할 때 만들어지는 파일. Git 에 올리지 않는다. -->\n<resources>\n");
            void Add(string name, string value)
            {
                if (!string.IsNullOrEmpty(value))
                    sb.Append("    <string name=\"").Append(name).Append("\" translatable=\"false\">").Append(SecurityElement.Escape(value)).Append("</string>\n");
            }
            Add("google_app_id", appId);
            Add("gcm_defaultSenderId", root.project_info.project_number);
            Add("project_id", root.project_info.project_id);
            Add("google_storage_bucket", root.project_info.storage_bucket);
            Add("firebase_database_url", root.project_info.firebase_url);
            Add("google_api_key", key);
            Add("google_crash_reporting_api_key", key);
            Add("com.google.firebase.crashlytics.mapping_file_id", buildId);
            Add("com.crashlytics.android.build_id", buildId);
            sb.Append("</resources>\n");
            return sb.ToString();
        }
    }
}
