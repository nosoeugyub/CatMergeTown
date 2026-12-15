using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace CatMergeTown.Telemetry
{
    /// <summary>분석·오류 수집을 받는 곳. 안드로이드에서는 SDK 코드(CatMergeTown.Services)가 파이어베이스를 끼운다.</summary>
    public interface IAnalyticsSink
    {
        /// <param name="values">string, long, double 만 온다.</param>
        void Log(string name, IReadOnlyList<KeyValuePair<string, object>> values);
        void SetUserProperty(string name, string value);

        /// <summary>오류 보고에 같이 붙는 값 (지금 마을 등).</summary>
        void SetKey(string key, string value);

        /// <summary>앱이 꺼지지 않은 오류 (C# 예외·Debug.LogError).</summary>
        void RecordError(string message, string stack);
    }

    /// <summary>
    /// 게임 이벤트 기록. 게임 코드는 Log 만 부른다. 받는 곳(Sink)이 없으면(에디터·테스트·설정 없음) 아무 일도 하지 않는다.
    /// 이름 규칙은 파이어베이스를 따른다: 영문 소문자·숫자·밑줄 40자, 값 글자는 100자, 값은 25개까지.
    /// </summary>
    public static class GameEvents
    {
        public const int MaxNameLength = 40;
        public const int MaxValueLength = 100;
        public const int MaxValues = 25;

        /// <summary>한 번 켤 때 보내는 오류 보고 수 (같은 오류가 매 프레임 나도 몇 개만).</summary>
        public const int MaxErrorsPerRun = 20;

        private static IAnalyticsSink _sink;
        private static readonly Dictionary<string, double> LastSent = new Dictionary<string, double>();
        private static readonly HashSet<string> SentErrors = new HashSet<string>();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static bool _capturing, _inSink;

        /// <summary>초 단위 시계 (테스트가 바꾼다).</summary>
        public static Func<double> Now { get; set; } = () => Clock.Elapsed.TotalSeconds;

        /// <summary>지금 마을. 모든 이벤트와 오류 보고에 붙는다.</summary>
        public static string Village { get; private set; }

        public static IAnalyticsSink Sink
        {
            get => _sink;
            set
            {
                _sink = value;
                LastSent.Clear();
                SentErrors.Clear();
                if (value != null && !_capturing && Application.isPlaying)
                {
                    Application.logMessageReceived += OnLog;
                    _capturing = true;
                }
                else if (value == null && _capturing)
                {
                    Application.logMessageReceived -= OnLog;
                    _capturing = false;
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_capturing) Application.logMessageReceived -= OnLog;
            _capturing = false;
            _sink = null;
            Village = null;
            LastSent.Clear();
            SentErrors.Clear();
        }

        public static void SetVillage(string villageId)
        {
            Village = string.IsNullOrEmpty(villageId) ? null : villageId;
            Safe(s => s.SetKey("village", Village ?? ""));
        }

        public static void SetUserProperty(string name, string value)
        {
            if (!IsValidName(name, 24)) return;
            Safe(s => s.SetUserProperty(name, Clip(value)));
        }

        public static void Log(string name, params (string key, object value)[] values) => Send(name, values, 0);

        /// <summary>같은 이름은 minGapSec 초에 한 번만 보낸다 (에너지 부족처럼 연달아 나는 것).</summary>
        public static void LogThrottled(string name, double minGapSec, params (string key, object value)[] values) =>
            Send(name, values, minGapSec);

        private static void Send(string name, (string key, object value)[] values, double minGapSec)
        {
            if (_sink == null) return;
            if (!IsValidName(name, MaxNameLength))
            {
                UnityEngine.Debug.LogWarning("[CMT-EVENT] 이름 규칙에 맞지 않아 버림: " + name);
                return;
            }
            if (minGapSec > 0)
            {
                double now = Now();
                if (LastSent.TryGetValue(name, out double last) && now - last < minGapSec) return;
                LastSent[name] = now;
            }
            var list = new List<KeyValuePair<string, object>>();
            if (Village != null) list.Add(new KeyValuePair<string, object>("village", Village));
            if (values != null)
                foreach (var (key, value) in values)
                {
                    if (list.Count >= MaxValues) break;
                    if (!IsValidName(key, MaxNameLength) || value == null) continue;
                    list.RemoveAll(p => p.Key == key);
                    list.Add(new KeyValuePair<string, object>(key, Normalize(value)));
                }
            Safe(s => s.Log(name, list));
        }

        public static bool IsValidName(string name, int maxLength)
        {
            if (string.IsNullOrEmpty(name) || name.Length > maxLength) return false;
            if (!(name[0] >= 'a' && name[0] <= 'z')) return false;
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_')) return false;
            return !name.StartsWith("firebase_") && !name.StartsWith("google_") && !name.StartsWith("ga_");
        }

        private static object Normalize(object v)
        {
            switch (v)
            {
                case bool b: return b ? 1L : 0L;
                case int i: return (long)i;
                case long l: return l;
                case float f: return (double)f;
                case double d: return d;
                case Enum e: return Clip(e.ToString());
                default: return Clip(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        private static string Clip(string s) => s == null ? "" : s.Length > MaxValueLength ? s.Substring(0, MaxValueLength) : s;

        /// <summary>유니티 로그 중 예외·오류를 오류 수집으로 보낸다. 테스트가 직접 부른다.</summary>
        public static void OnLog(string condition, string stack, LogType type)
        {
            if (_sink == null || _inSink) return;
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            if (SentErrors.Count >= MaxErrorsPerRun) return;
            string key = condition == null ? "" : condition.Length > 120 ? condition.Substring(0, 120) : condition;
            if (!SentErrors.Add(key)) return;
            Safe(s => s.RecordError(condition ?? "", stack ?? ""));
        }

        /// <summary>받는 곳의 오류가 게임을 멈추거나 오류 보고를 다시 부르지 않게.</summary>
        private static void Safe(Action<IAnalyticsSink> call)
        {
            var sink = _sink;
            if (sink == null || _inSink) return;
            _inSink = true;
            try { call(sink); }
            catch (Exception e) { UnityEngine.Debug.LogWarning("[CMT-EVENT] 보내기 실패: " + e.Message); }
            finally { _inSink = false; }
        }
    }

    /// <summary>테스트·디버그용: 보낸 것을 모아 둔다.</summary>
    public sealed class MemoryAnalyticsSink : IAnalyticsSink
    {
        public readonly List<(string name, Dictionary<string, object> values)> Events = new List<(string, Dictionary<string, object>)>();
        public readonly Dictionary<string, string> UserProperties = new Dictionary<string, string>();
        public readonly Dictionary<string, string> Keys = new Dictionary<string, string>();
        public readonly List<string> Errors = new List<string>();

        public void Log(string name, IReadOnlyList<KeyValuePair<string, object>> values)
        {
            var d = new Dictionary<string, object>();
            foreach (var p in values) d[p.Key] = p.Value;
            Events.Add((name, d));
        }

        public void SetUserProperty(string name, string value) => UserProperties[name] = value;
        public void SetKey(string key, string value) => Keys[key] = value;
        public void RecordError(string message, string stack) => Errors.Add(message);
    }
}
