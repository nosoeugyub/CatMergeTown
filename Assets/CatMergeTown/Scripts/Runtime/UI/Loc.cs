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
        public const string PrefKey = "cmt.lang", Korean = "ko", English = "en";
        public const string ResourceFolder = "CatMergeTown/Localization/";

        private static string _language;
        private static LocTable _table;
        private static readonly Processor Shared = new Processor();

        public static string Language => _language ?? (_language = Initial());

        /// <summary>저장된 언어. 바꾼 값은 앱을 다시 켤 때부터 쓴다 (켜 둔 화면에 두 언어가 섞이지 않게).</summary>
        public static string SavedLanguage => PlayerPrefs.GetString(PrefKey, Korean);

        private static string Initial()
        {
#if UNITY_EDITOR
            string forced = System.Environment.GetEnvironmentVariable("CMT_LANG"); // 배치 화면 점검용
            if (!string.IsNullOrEmpty(forced)) return forced;
#endif
            return SavedLanguage;
        }
        public static bool IsActive => Language != Korean;

        public static void SetLanguage(string language)
        {
            PlayerPrefs.SetString(PrefKey, language);
            PlayerPrefs.Save();
        }

        /// <summary>언어와 표를 바로 정한다 (테스트용. table 이 null 이면 Resources 에서 읽는다).</summary>
        public static void Use(string language, LocTable table)
        {
            _language = string.IsNullOrEmpty(language) ? null : language;
            _table = table;
        }

        public static string Translate(string korean)
        {
            if (!IsActive || string.IsNullOrEmpty(korean)) return korean;
            if (_table == null)
            {
                var asset = Resources.Load<TextAsset>(ResourceFolder + Language);
                _table = LocTable.FromCsv(asset != null ? asset.text : "");
            }
            return _table.Translate(korean);
        }

        /// <summary>글자 컴포넌트가 그리기 직전에 번역하게 한다. 한국어면 아무것도 하지 않는다.</summary>
        public static void Attach(TMP_Text text)
        {
            if (text != null && IsActive && text.textPreprocessor == null) text.textPreprocessor = Shared;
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

        private readonly Dictionary<string, string> _exact = new Dictionary<string, string>();
        private readonly List<(Regex Pattern, string Text, int Literal)> _patterns = new List<(Regex, string, int)>();
        private readonly Dictionary<string, string> _cache = new Dictionary<string, string>();

        public int Count => _exact.Count + _patterns.Count;

        public static LocTable FromCsv(string csv)
        {
            var t = new LocTable();
            if (string.IsNullOrWhiteSpace(csv)) return t;
            foreach (var r in CsvTable.Parse("localization", csv).Rows)
                t.Add(Unescape(r.Get("ko")), Unescape(r.Get("en")));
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
                    return x.Groups[1].Length > 0 ? WithArticle(v) : v;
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
