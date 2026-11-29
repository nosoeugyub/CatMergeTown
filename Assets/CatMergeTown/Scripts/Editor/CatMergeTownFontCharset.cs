using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace CatMergeTown.Editor
{
    /// <summary>
    /// 한글 TMP 폰트 에셋(T-051)에 넣을 글자 목록.
    ///   1) KS X 1001 완성형 한글 2,350자 (Art/Fonts/Charset/ksx1001_hangul_2350.txt)
    ///   2) 영문·숫자·기호: ASCII 출력 문자 + KS X 1001 1·2행 특수 기호 (ksx1001_symbols_rows1-2.txt)
    ///   3) 게임 문구에 쓰인 글자: 데이터 테이블(CSV)·ScriptableObject·씬·프리팹에 저장된 문자열 + 스크립트 문자열 리터럴
    /// 폰트 빌드 메뉴(CatMergeTownFontSetup)와 EditMode 테스트가 같은 목록을 쓴다.
    /// 글자 목록 파일이 없으면 EUC-KR(코드 페이지 949) 디코딩으로 만든다 (에디터 Mono 에 들어 있음).
    /// </summary>
    public static class CatMergeTownFontCharset
    {
        public const string CharsetFolder = "Assets/CatMergeTown/Art/Fonts/Charset";
        public const string HangulFile = CharsetFolder + "/ksx1001_hangul_2350.txt";
        public const string SymbolFile = CharsetFolder + "/ksx1001_symbols_rows1-2.txt";
        public const int KsX1001HangulCount = 2350;

        /// <summary>저장된 게임 문구(데이터 테이블·SO·씬·프리팹)를 찾는 폴더.</summary>
        public static readonly string[] DataFolders =
        {
            "Assets/CatMergeTown/Data",
            "Assets/CatMergeTown/Resources",
            "Assets/CatMergeTown/Prefabs",
            "Assets/CatMergeTown/Scenes",
        };

        public static readonly string[] DataExtensions = { ".csv", ".txt", ".json", ".asset", ".prefab", ".unity" };

        /// <summary>
        /// 코드 안 UI 문구(문자열 리터럴)를 찾는 폴더. 화면 글자는 모두 런타임 코드(CmtText)가 만든다.
        /// 테스트·에디터 코드는 화면에 나오지 않으므로 뺀다 (에디터 코드의 로그·QA 보고서 문자열 ⚠✓✗ 등은 게임 문구가 아님.
        /// 에디터 메뉴가 씬·프리팹·SO 에 저장한 문구는 DataFolders 에서 따로 모은다).
        /// </summary>
        public static readonly string[] SourceFolders =
        {
            "Assets/CatMergeTown/Scripts/Runtime",
        };

        // ───────── 기본 글자 ─────────

        /// <summary>ASCII 출력 문자 0x20~0x7E (영문·숫자·기본 기호).</summary>
        public static IEnumerable<int> AsciiPrintable()
        {
            for (int c = 0x20; c <= 0x7E; c++) yield return c;
        }

        /// <summary>KS X 1001 완성형 한글 2,350자 (가나다 순).</summary>
        public static List<int> KsX1001Hangul()
        {
            var fromFile = ReadCodePointFile(HangulFile);
            return fromFile.Count > 0 ? fromFile : DecodeKsX1001(0xB0, 0xC8);
        }

        /// <summary>KS X 1001 1·2행 특수 기호 (·…「」※★○→ 등).</summary>
        public static List<int> KsX1001Symbols()
        {
            var fromFile = ReadCodePointFile(SymbolFile).Where(IsStandardSymbol).ToList();
            return fromFile.Count > 0 ? fromFile : DecodeKsX1001(0xA1, 0xA2);
        }

        /// <summary>
        /// 표준 기호로 볼 글자인가. 인코딩 표가 빈 칸을 대체 문자(U+FFFD)나 사용자 정의 영역(U+E000~F8FF)으로
        /// 풀어 주는 경우가 있어, 그런 글자는 KS X 1001 기호 목록에서 뺀다 (어떤 폰트에도 표준 글리프가 없음).
        /// </summary>
        public static bool IsStandardSymbol(int cp)
        {
            if (!IsDisplayable(cp)) return false;
            if (cp == 0xFFFD) return false;
            if (cp >= 0xE000 && cp <= 0xF8FF) return false;
            return true;
        }

        /// <summary>EUC-KR 두 바이트(첫 바이트 rowFirst~rowLast, 둘째 0xA1~0xFE)를 유니코드로 푼다. 없는 칸은 건너뛴다.</summary>
        public static List<int> DecodeKsX1001(int rowFirst, int rowLast)
        {
            var enc = KoreanEncoding();
            if (enc == null)
                throw new InvalidOperationException("EUC-KR(949) 인코딩을 쓸 수 없다 — 글자 목록 파일(" + CharsetFolder + ")이 필요하다");
            var list = new List<int>();
            var bytes = new byte[2];
            for (int a = rowFirst; a <= rowLast; a++)
            for (int b = 0xA1; b <= 0xFE; b++)
            {
                bytes[0] = (byte)a;
                bytes[1] = (byte)b;
                string s;
                try { s = enc.GetString(bytes); }
                catch (Exception) { continue; }
                if (s.Length != 1) continue; // 대체 문자·두 글자 = 비어 있는 칸
                int cp = s[0];
                if (cp == '?' || !IsStandardSymbol(cp)) continue;
                list.Add(cp);
            }
            return list;
        }

        private static Encoding KoreanEncoding()
        {
            foreach (var name in new object[] { 949, 51949, "euc-kr", "ks_c_5601-1987" })
            {
                try
                {
                    var enc = name is int cp ? Encoding.GetEncoding(cp) : Encoding.GetEncoding((string)name);
                    if (enc != null) return Encoding.GetEncoding(enc.CodePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
                }
                catch (Exception) { /* 다음 이름 */ }
            }
            return null;
        }

        /// <summary>글자 목록 파일 2개를 (다시) 만든다. 폰트 빌드 메뉴가 부른다.</summary>
        public static void WriteKsX1001Files()
        {
            Directory.CreateDirectory(ToFullPath(CharsetFolder));
            var hangul = DecodeKsX1001(0xB0, 0xC8);
            if (hangul.Count != KsX1001HangulCount)
                throw new InvalidOperationException($"KS X 1001 한글이 {hangul.Count}자로 풀렸다 (2350 이어야 함)");
            File.WriteAllText(ToFullPath(HangulFile), ToText(hangul), new UTF8Encoding(false));
            File.WriteAllText(ToFullPath(SymbolFile), ToText(DecodeKsX1001(0xA1, 0xA2)), new UTF8Encoding(false));
        }

        // ───────── 게임 문구 ─────────

        /// <summary>게임 문구에 쓰인 글자 → 처음 나온 파일 (빠진 글자 보고용).</summary>
        public static Dictionary<int, string> GameTextCodePoints()
        {
            var found = new Dictionary<int, string>();
            foreach (var folder in DataFolders)
            {
                string full = ToFullPath(folder);
                if (!Directory.Exists(full)) continue;
                foreach (var path in Directory.GetFiles(full, "*.*", SearchOption.AllDirectories))
                {
                    string ext = Path.GetExtension(path).ToLowerInvariant();
                    if (!DataExtensions.Contains(ext)) continue;
                    if (IsFontFile(path)) continue; // 폰트 에셋 자신 (아틀라스 데이터)
                    var set = new HashSet<int>();
                    string text = File.ReadAllText(path);
                    CollectDisplayable(ext == ".asset" || ext == ".prefab" || ext == ".unity" ? UnescapeYaml(text) : text, set);
                    Merge(found, set, ToAssetPath(path));
                }
            }

            foreach (var folder in SourceFolders)
            {
                string full = ToFullPath(folder);
                if (!Directory.Exists(full)) continue;
                foreach (var path in Directory.GetFiles(full, "*.cs", SearchOption.AllDirectories))
                {
                    var set = new HashSet<int>();
                    CollectCSharpLiterals(File.ReadAllText(path), set);
                    Merge(found, set, ToAssetPath(path));
                }
            }
            return found;
        }

        /// <summary>폰트 에셋에 넣을 전체 글자 (중복 없음, 코드 포인트 순).</summary>
        public static List<int> FullCharacterSet()
        {
            var all = new SortedSet<int>();
            all.UnionWith(AsciiPrintable());
            all.UnionWith(KsX1001Hangul());
            all.UnionWith(KsX1001Symbols());
            all.UnionWith(GameTextCodePoints().Keys);
            return all.ToList();
        }

        private static void Merge(Dictionary<int, string> found, HashSet<int> set, string source)
        {
            foreach (int cp in set)
                if (!found.ContainsKey(cp)) found[cp] = source;
        }

        private static bool IsFontFile(string path)
        {
            string p = path.Replace('\\', '/');
            return p.Contains("/Fonts/") && p.EndsWith(".asset", StringComparison.OrdinalIgnoreCase);
        }

        // ───────── 글자 뽑기 도우미 (테스트에서도 쓴다) ─────────

        /// <summary>화면에 그릴 글자인가 (제어 문자·BOM·서로게이트 반쪽 제외).</summary>
        public static bool IsDisplayable(int cp)
        {
            if (cp < 0x20) return false;
            if (cp >= 0x7F && cp <= 0x9F) return false;
            if (cp == 0xFEFF || cp == 0x200B || cp == 0x200C || cp == 0x200D) return false;
            if (cp >= 0xD800 && cp <= 0xDFFF) return false;
            return true;
        }

        /// <summary>문자열의 모든 표시 글자를 코드 포인트로 모은다 (서로게이트 쌍은 한 글자로).</summary>
        public static void CollectDisplayable(string s, ISet<int> into)
        {
            if (string.IsNullOrEmpty(s)) return;
            for (int i = 0; i < s.Length; i++)
            {
                int cp = s[i];
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                {
                    cp = char.ConvertToUtf32(s[i], s[i + 1]);
                    i++;
                }
                if (IsDisplayable(cp)) into.Add(cp);
            }
        }

        /// <summary>Unity YAML 큰따옴표 문자열의 \uXXXX / \UXXXXXXXX / \xXX 이스케이프를 글자로 바꾼다.</summary>
        public static string UnescapeYaml(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length)
                {
                    char k = text[i + 1];
                    int len = k == 'u' ? 4 : k == 'U' ? 8 : k == 'x' ? 2 : 0;
                    if (len > 0 && TryHex(text, i + 2, len, out int cp))
                    {
                        AppendCodePoint(sb, cp);
                        i += 1 + len;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>C# 소스의 문자열·문자 리터럴 안 글자만 모은다 (주석은 건너뛴다, 보간 문자열의 {식} 안 리터럴도 따라간다).</summary>
        public static void CollectCSharpLiterals(string src, ISet<int> into)
        {
            int i = 0;
            LexCode(src, ref i, into, false);
        }

        private static void LexCode(string s, ref int i, ISet<int> into, bool inHole)
        {
            int depth = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
                {
                    while (i < s.Length && s[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
                {
                    int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = end < 0 ? s.Length : end + 2;
                    continue;
                }
                if (c == '\'')
                {
                    LexChar(s, ref i, into);
                    continue;
                }
                if (c == '"' || c == '@' || c == '$')
                {
                    int j = i;
                    bool verbatim = false, interp = false;
                    while (j < s.Length && (s[j] == '@' || s[j] == '$'))
                    {
                        if (s[j] == '@') verbatim = true;
                        else interp = true;
                        j++;
                    }
                    if (j < s.Length && s[j] == '"')
                    {
                        i = j + 1;
                        LexString(s, ref i, into, verbatim, interp);
                        continue;
                    }
                    i = Math.Max(j, i + 1); // @식별자 등
                    continue;
                }
                if (inHole)
                {
                    if (c == '{') depth++;
                    else if (c == '}')
                    {
                        if (depth == 0)
                        {
                            i++;
                            return;
                        }
                        depth--;
                    }
                }
                i++;
            }
        }

        private static void LexString(string s, ref int i, ISet<int> into, bool verbatim, bool interp)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (verbatim)
                {
                    if (c == '"')
                    {
                        if (i + 1 < s.Length && s[i + 1] == '"')
                        {
                            into.Add('"');
                            i += 2;
                            continue;
                        }
                        i++;
                        return;
                    }
                }
                else
                {
                    if (c == '\\')
                    {
                        ReadEscape(s, ref i, into);
                        continue;
                    }
                    if (c == '"' || c == '\n')
                    {
                        i++;
                        return;
                    }
                }

                if (interp && c == '{')
                {
                    if (i + 1 < s.Length && s[i + 1] == '{')
                    {
                        into.Add('{');
                        i += 2;
                        continue;
                    }
                    i++;
                    LexCode(s, ref i, into, true);
                    continue;
                }
                if (interp && c == '}' && i + 1 < s.Length && s[i + 1] == '}')
                {
                    into.Add('}');
                    i += 2;
                    continue;
                }
                AddAt(s, ref i, into);
            }
        }

        private static void LexChar(string s, ref int i, ISet<int> into)
        {
            i++; // 여는 '
            if (i >= s.Length) return;
            if (s[i] == '\\') ReadEscape(s, ref i, into);
            else AddAt(s, ref i, into);
            // 닫는 ' 까지 (짧게만 본다)
            int limit = Math.Min(s.Length, i + 4);
            while (i < limit && s[i] != '\'') i++;
            if (i < s.Length && s[i] == '\'') i++;
        }

        /// <summary>i 는 '\' 위치. 이스케이프 1개를 읽고 표시 글자면 모은다.</summary>
        private static void ReadEscape(string s, ref int i, ISet<int> into)
        {
            if (i + 1 >= s.Length)
            {
                i++;
                return;
            }
            char k = s[i + 1];
            switch (k)
            {
                case 'u':
                case 'U':
                case 'x':
                {
                    int max = k == 'u' ? 4 : k == 'U' ? 8 : 4;
                    int start = i + 2, n = 0;
                    while (n < max && start + n < s.Length && Uri.IsHexDigit(s[start + n])) n++;
                    if (n > 0 && int.TryParse(s.Substring(start, n), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp)
                        && IsDisplayable(cp)) into.Add(cp);
                    i = start + n;
                    return;
                }
                case '"':
                case '\'':
                case '\\':
                    into.Add(k);
                    i += 2;
                    return;
                default: // \n \t \r \0 등 제어 문자
                    i += 2;
                    return;
            }
        }

        private static void AddAt(string s, ref int i, ISet<int> into)
        {
            int cp = s[i];
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
            {
                cp = char.ConvertToUtf32(s[i], s[i + 1]);
                i++;
            }
            i++;
            if (IsDisplayable(cp)) into.Add(cp);
        }

        // ───────── 파일 ─────────

        private static List<int> ReadCodePointFile(string assetPath)
        {
            var list = new List<int>();
            string full = ToFullPath(assetPath);
            if (!File.Exists(full)) return list;
            var set = new HashSet<int>();
            string text = File.ReadAllText(full);
            for (int i = 0; i < text.Length; i++)
            {
                int cp = text[i];
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    cp = char.ConvertToUtf32(text[i], text[i + 1]);
                    i++;
                }
                if (IsDisplayable(cp) && set.Add(cp)) list.Add(cp);
            }
            return list;
        }

        private static string ToText(IEnumerable<int> cps)
        {
            var sb = new StringBuilder();
            foreach (int cp in cps) AppendCodePoint(sb, cp);
            return sb.ToString();
        }

        private static void AppendCodePoint(StringBuilder sb, int cp)
        {
            if (cp >= 0 && cp <= 0x10FFFF && !(cp >= 0xD800 && cp <= 0xDFFF)) sb.Append(char.ConvertFromUtf32(cp));
        }

        private static bool TryHex(string s, int start, int len, out int value)
        {
            value = 0;
            if (start + len > s.Length) return false;
            for (int k = 0; k < len; k++)
                if (!Uri.IsHexDigit(s[start + k])) return false;
            return int.TryParse(s.Substring(start, len), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>"Assets/..." → 디스크 전체 경로.</summary>
        public static string ToFullPath(string assetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.GetFullPath(Path.Combine(projectRoot ?? "", assetPath));
        }

        private static string ToAssetPath(string fullPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? "";
            string p = Path.GetFullPath(fullPath);
            if (p.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) p = p.Substring(projectRoot.Length).TrimStart('\\', '/');
            return p.Replace('\\', '/');
        }

        /// <summary>코드 포인트 → "U+AC00 '가'" (보고용).</summary>
        public static string Describe(int cp) => $"U+{cp:X4} '{char.ConvertFromUtf32(cp)}'";
    }
}
