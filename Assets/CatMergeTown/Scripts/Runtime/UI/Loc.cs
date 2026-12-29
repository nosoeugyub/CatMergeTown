using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using CatMergeTown.Data;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatMergeTown.UI
{
    /// <summary>
    /// 화면 글자 번역 (12-29). 한국어 원문이 곧 키다: 코드·표·씬은 그대로 두고, 글자를 그리기 직전에 번역문으로 바꾼다.
    /// - 표: Resources/CatMergeTown/Localization/{언어}.csv (ko,en,source). 번역이 비었거나 없으면 한국어 그대로.
    /// - 바뀌는 값: "{0}", 조사: "{j}" — 예) "{0}{j} 고치면 열려요" → "Repair {0} to unlock". 값(건물 이름 등)도 표에서 번역한다.
    /// - 기본은 한국어이고 이때는 아무것도 붙이지 않는다. 영어는 <see cref="SetLanguage"/> 로 켜고 앱을 다시 시작한다.
    /// </summary>
    public static class Loc
    {
        public const string PrefKey = "cmt.lang", Auto = "system", Korean = "ko", English = "en";
        public const string ResourceFolder = "CatMergeTown/Localization/";
        private static readonly string[] Codes = { "ko", "en", "fr", "de", "es", "tr", "zh-TW", "th", "ja", "fil" };
        private static readonly string[] Names = { "한국어", "English", "Français", "Deutsch", "Español", "Türkçe", "繁體中文", "ไทย", "日本語", "Filipino" };

        private static readonly string[] LanguageTitles = { "언어", "Language", "Langue", "Sprache", "Idioma", "Dil", "語言", "ภาษา", "言語", "Wika" };
        private static readonly string[] SystemNames = { "기기 설정", "System default", "Langue de l’appareil", "Gerätesprache", "Idioma del dispositivo", "Cihaz dili", "裝置語言", "ภาษาของอุปกรณ์", "端末の言語", "Wika ng device" };
        private static readonly string[] RestartNames = { "재시작하면 적용", "Restart to apply", "Redémarrer pour appliquer", "Neustart zum Anwenden", "Reinicia para aplicar", "Uygulamak için yeniden başlat", "重新啟動後套用", "เปิดเกมใหม่เพื่อใช้ภาษา", "再起動して適用", "I-restart para mailapat" };
        private static int CurrentLanguageIndex => Math.Max(0, Array.IndexOf(Codes, Language));
        public static string LanguageTitle => LanguageTitles[CurrentLanguageIndex];
        public static string SystemLabel => SystemNames[CurrentLanguageIndex];
        public static string RestartLabel => RestartNames[CurrentLanguageIndex];

        // Domestic Alpha stays Korean until all global locales have passed release QA.
        // Enable CMT_GLOBAL_LOCALES for the global release after font, translation and native-policy QA.
        public static bool GlobalEnabled
        {
            get
            {
#if CMT_GLOBAL_LOCALES
                return true;
#else
                return CatMergeTown.Timing.BuildFlavor.IsDevOrQa;
#endif
            }
        }

        private static string _language;
        private static LocTable _table, _englishFallback;
        private static readonly Processor Shared = new Processor();

        public static string Language => _language ?? (_language = Initial());
        public static string SavedLanguage => NormalizePreference(PlayerPrefs.GetString(PrefKey, Auto));
        public static string RequestedLanguage => SavedLanguage == Auto ? DeviceLanguage() : SavedLanguage;
        public static IReadOnlyList<string> SupportedLanguages => Array.AsReadOnly(Codes);

        public static string NativeName(string code)
        {
            if (code == Auto) return SystemLabel;
            int i = Array.IndexOf(Codes, code);
            return i < 0 ? "English" : Names[i];
        }

        public static string NormalizePreference(string preference)
        {
            if (string.IsNullOrWhiteSpace(preference) || preference == Auto) return Auto;
            foreach (var code in Codes)
                if (string.Equals(code, preference, StringComparison.OrdinalIgnoreCase)) return code;
            return Auto;
        }

        // Pure BCP 47 mapping: use language, not country. zh-Hant/TW/HK/MO use Taiwan Traditional.
        // Filipino Android locales may be "fil" or legacy "tl"; unsupported locales use English.
        public static string LocaleForTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return English;
            var p = tag.Replace('_', '-').ToLowerInvariant().Split('-');
            switch (p[0])
            {
                case "ko": case "en": case "fr": case "de": case "es": case "tr": case "th": case "ja": return p[0];
                case "fil": case "tl": return "fil";
                case "zh":
                    if (Array.IndexOf(p, "hans") >= 0) return English;
                    if (Array.IndexOf(p, "hant") >= 0 || Array.IndexOf(p, "tw") >= 0 ||
                        Array.IndexOf(p, "hk") >= 0 || Array.IndexOf(p, "mo") >= 0) return "zh-TW";
                    return English;
                default: return English;
            }
        }

        public static string DeviceLanguage()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                // Use the primary device locale instead of a process-specific override.
                using (var resourceClass = new AndroidJavaClass("android.content.res.Resources"))
                using (var systemResources = resourceClass.CallStatic<AndroidJavaObject>("getSystem"))
                using (var config = systemResources.Call<AndroidJavaObject>("getConfiguration"))
                using (var locales = config.Call<AndroidJavaObject>("getLocales"))
                {
                    if (locales.Call<int>("size") > 0)
                    {
                        using (var primary = locales.Call<AndroidJavaObject>("get", 0))
                        {
                            string tag = primary.Call<string>("toLanguageTag");
                            if (!string.IsNullOrWhiteSpace(tag) && tag != "und") return LocaleForTag(tag);
                        }
                    }
                }
            }
            catch (Exception) { /* API < 24 or unavailable: use the existing fallback. */ }
            try
            {
                using (var locale = new AndroidJavaClass("java.util.Locale"))
                using (var current = locale.CallStatic<AndroidJavaObject>("getDefault"))
                {
                    string tag = current.Call<string>("toLanguageTag");
                    if (!string.IsNullOrWhiteSpace(tag) && tag != "und") return LocaleForTag(tag);
                }
            }
            catch (Exception) { /* Unity system language is the fallback. */ }
#endif
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean: return Korean;
                case SystemLanguage.English: return English;
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.ChineseTraditional: return "zh-TW";
                case SystemLanguage.ChineseSimplified: return English;
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Japanese: return "ja";
                default: return LocaleForTag(System.Globalization.CultureInfo.CurrentUICulture.Name);
            }
        }

        public static bool HasTable(string language) =>
            language == Korean || (NormalizePreference(language) != Auto && Resources.Load<TextAsset>(ResourceFolder + language) != null);

        public static string EffectiveLanguage(string language) =>
            HasTable(language) ? language : HasTable(English) ? English : Korean;

        private static string Initial()
        {
#if UNITY_EDITOR
            string forced = System.Environment.GetEnvironmentVariable("CMT_LANG");
            if (!string.IsNullOrEmpty(forced)) return EffectiveLanguage(NormalizePreference(forced));
#endif
            if (!GlobalEnabled) return Korean;
            return EffectiveLanguage(RequestedLanguage);
        }

        public static bool IsActive => Language != Korean;
        public static bool ExpandedLocaleLayout => IsActive && Language != English;

        public static void SetLanguage(string language)
        {
            PlayerPrefs.SetString(PrefKey, NormalizePreference(language));
            PlayerPrefs.Save();
        }

        public static void Use(string language, LocTable table)
        {
            _language = string.IsNullOrEmpty(language) ? null : language;
            _table = table;
            _englishFallback = null;
        }

        public static string Translate(string korean)
        {
            if (!IsActive || string.IsNullOrEmpty(korean)) return korean;
            if (_table == null)
            {
                var asset = Resources.Load<TextAsset>(ResourceFolder + Language);
                _table = LocTable.FromCsv(asset != null ? asset.text : "", Language);
            }
            string result = _table.Translate(korean);
            // In QA, an incomplete locale can fall back to English. The release audit must reject missing player-facing rows.
            if (Language != English && LocTable.HasHangul(result))
            {
                if (_englishFallback == null)
                {
                    var english = Resources.Load<TextAsset>(ResourceFolder + English);
                    _englishFallback = LocTable.FromCsv(english != null ? english.text : "", English);
                }
                string fallback = _englishFallback.Translate(korean);
                if (result == korean || !LocTable.HasHangul(fallback)) return fallback;
            }
            return result;
        }

        /// <summary>글자 컴포넌트가 그리기 직전에 번역하게 한다. 한국어면 아무것도 하지 않는다.</summary>
        public static void Attach(TMP_Text text)
        {
            if (text == null || !IsActive) return;
            if (text.textPreprocessor == null) text.textPreprocessor = Shared;
            CmtText.ApplyLocaleFont(text, Language);
        }

        /// <summary>씬에 저장된 글자(로딩·메인 화면)는 CmtText 를 거치지 않으므로 씬을 열 때 붙인다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookScenes()
        {
            if (!IsActive) return;
            SceneManager.sceneLoaded += (scene, _) =>
            {
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) Attach(t);
            };
        }

        private sealed class Processor : ITextPreprocessor
        {
            public string PreprocessText(string text) => Translate(text);
        }
    }

    /// <summary>번역표 한 언어분.</summary>
    public sealed class LocTable
    {
        private const string Josa = "(?:을\\(를\\)|으로|을|를|이|가|은|는|과|와|로)";
        private const int MaxDepth = 3;
        private bool _englishArticles = true;

        private readonly Dictionary<string, string> _exact = new Dictionary<string, string>();
        private readonly List<(Regex Pattern, string Text, int Literal)> _patterns = new List<(Regex, string, int)>();
        private readonly Dictionary<string, string> _cache = new Dictionary<string, string>();

        public int Count => _exact.Count + _patterns.Count;

        public static LocTable FromCsv(string csv, string language = Loc.English)
        {
            var t = new LocTable { _englishArticles = language == Loc.English };
            if (string.IsNullOrWhiteSpace(csv)) return t;
            foreach (var r in CsvTable.Parse("localization", csv).Rows)
                t.Add(Unescape(r.Get("ko")), Unescape(string.IsNullOrEmpty(r.Get("text")) ? r.Get("en") : r.Get("text")));
            t._patterns.Sort((a, b) => b.Literal.CompareTo(a.Literal)); // 고정 글자가 많은(더 구체적인) 문장부터
            return t;
        }

        private static string Unescape(string s) => (s ?? "").Replace("\\n", "\n");

        private void Add(string ko, string text)
        {
            if (string.IsNullOrWhiteSpace(ko) || string.IsNullOrWhiteSpace(text)) return;
            // 주문 대사(npc_lines.csv)의 {item:이} 는 화면에 "밀가루가" 처럼 채워져 온다
            ko = Regex.Replace(ko, "\\{item(:[^}]*)?\\}", m => m.Groups[1].Success ? "{0}{j}" : "{0}");
            text = text.Replace("{item}", "{a0}").Replace("{item!}", "{0}"); // {a0} = 관사를 붙인 이름 (a Cake, some Flour)
            if (!Regex.IsMatch(ko, "\\{(\\d+|j)\\}")) { _exact[ko] = text; return; }
            var sb = new StringBuilder("^");
            int literal = Regex.Replace(ko, "\\{(?:\\d+|j)\\}|\\s", "").Length;
            string value = literal <= 1 ? "[\\d.,:+-]+" : "(?:(?! · | / |\\n).)+?"; // "{0}일" 같은 짧은 틀이 "과일" 을 잡지 않게 숫자만
            var seen = new HashSet<string>();
            foreach (var part in Regex.Split(ko, "(\\{(?:\\d+|j)\\})"))
            {
                if (part == "{j}") sb.Append(Josa);
                else if (Regex.IsMatch(part, "^\\{\\d+\\}$"))
                {
                    string name = "a" + part.Substring(1, part.Length - 2);
                    sb.Append(seen.Add(name) ? $"(?<{name}>{value})" : $"\\k<{name}>");
                }
                else sb.Append(Regex.Escape(part));
            }
            if (literal == 0) return; // 값만 있는 줄은 아무 글자나 잡으므로 쓰지 않는다
            _patterns.Add((new Regex(sb.Append('$').ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline), text, literal));
        }

        public string Translate(string korean) => Translate(korean, 0);

        private string Translate(string korean, int depth)
        {
            if (string.IsNullOrEmpty(korean) || !HasHangul(korean)) return korean;
            if (_exact.TryGetValue(korean, out var exact)) return exact;
            if (_cache.TryGetValue(korean, out var cached)) return cached;
            string result = Resolve(korean, depth);
            if (_cache.Count > 2000) _cache.Clear(); // 남은 시간처럼 계속 바뀌는 글자가 쌓이지 않게
            if (depth == 0) _cache[korean] = result;
            return result;
        }

        private string Resolve(string korean, int depth)
        {
            if (depth >= MaxDepth) return korean;
            foreach (var p in _patterns)
            {
                var m = p.Pattern.Match(korean);
                if (!m.Success || (korean.IndexOf('\n') >= 0 && !p.Pattern.ToString().Contains("\\n"))) continue;
                return Regex.Replace(p.Text, "\\{(a?)(\\d+)\\}", x =>
                {
                    var g = m.Groups["a" + x.Groups[2].Value];
                    if (!g.Success) return x.Value;
                    string v = Translate(g.Value, depth + 1);
                    return _englishArticles && x.Groups[1].Length > 0 ? WithArticle(v) : v;
                });
            }
            var parts = Regex.Split(korean, "(\\n| · | / |<[^>]+>)"); // 이어 붙인 글자(줄·구분점·색 태그)는 조각마다
            if (parts.Length == 1) return korean;
            for (int i = 0; i < parts.Length; i += 2)
            {
                string core = parts[i].Trim();
                if (core.Length > 0) parts[i] = parts[i].Replace(core, Translate(core, depth + 1));
            }
            return string.Concat(parts);
        }

        // 셀 수 없거나 늘 여럿인 아이템 이름 (items.csv 번역 기준)
        private static readonly HashSet<string> Uncountable = new HashSet<string>
        {
            "Wheat", "Flour", "Dough", "Fabric", "Thread", "Sand", "Curtains", "Apple Juice", "Apple Jam",
            "Cacao Beans", "Cocoa Powder", "Apple Hot Cocoa",
        };

        public static string WithArticle(string name) =>
            string.IsNullOrEmpty(name) || HasHangul(name) ? name :
            (Uncountable.Contains(name) ? "some " : "AEIOU".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;

        public static bool HasHangul(string s)
        {
            foreach (char c in s) if (c >= 0xAC00 && c <= 0xD7A3) return true;
            return false;
        }
    }
}
