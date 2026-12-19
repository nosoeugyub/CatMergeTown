using System;
using System.Collections.Generic;
using System.Globalization;
using CatMergeTown.Telemetry;
using UnityEngine;

namespace CatMergeTown.Services
{
    /// <summary>파이어베이스 분석 + 크래시리틱스 (Plugins/Android/CmtFirebase.androidlib 의 다리를 부른다).</summary>
    public sealed class FirebaseSink : IAnalyticsSink
    {
        private const string JavaClass = "com.nosoeugyub.catmergetown.firebase.CmtFirebase";
        private readonly AndroidJavaClass _bridge;

        private FirebaseSink(AndroidJavaClass bridge) => _bridge = bridge;

        /// <summary>설정 값이 들어 있는 빌드면 켠다. 아니면 null (게임은 그대로).</summary>
        public static FirebaseSink TryStart()
        {
            try
            {
                var bridge = new AndroidJavaClass(JavaClass);
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    if (bridge.CallStatic<bool>("init", activity)) return new FirebaseSink(bridge);
                bridge.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CMT-EVENT] 파이어베이스 다리 오류: " + e.Message);
            }
            return null;
        }

        public void Log(string name, IReadOnlyList<KeyValuePair<string, object>> values)
        {
            int n = values.Count;
            var keys = new string[n];
            var texts = new string[n];
            var kinds = new int[n];
            for (int i = 0; i < n; i++)
            {
                keys[i] = values[i].Key;
                switch (values[i].Value)
                {
                    case long l: texts[i] = l.ToString(CultureInfo.InvariantCulture); kinds[i] = 1; break;
                    case double d: texts[i] = d.ToString("R", CultureInfo.InvariantCulture); kinds[i] = 2; break;
                    default: texts[i] = values[i].Value as string ?? ""; kinds[i] = 0; break;
                }
            }
            _bridge.CallStatic("logEvent", name, keys, texts, kinds);
        }

        public void Stop()
        {
            try { _bridge.CallStatic("stop"); }
            finally { _bridge.Dispose(); }
        }

        public void SetUserProperty(string name, string value) => _bridge.CallStatic("setUserProperty", name, value);
        public void SetKey(string key, string value) => _bridge.CallStatic("setKey", key, value);
        public void RecordError(string message, string stack) => _bridge.CallStatic("recordError", message, stack);
    }
}
