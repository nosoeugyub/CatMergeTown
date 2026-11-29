using System;

namespace CatMergeTown.Startup
{
    /// <summary>
    /// 점으로 나눈 숫자 버전 비교 ("1.0" == "1.0.0" &lt; "1.1.0" &lt; "1.10").
    /// 각 칸 앞쪽 숫자만 읽는다 ("1.2.0-beta" → 1.2.0). 숫자가 없는 칸은 0.
    /// </summary>
    public static class VersionComparer
    {
        public static bool TryParse(string version, out int[] parts)
        {
            parts = null;
            if (string.IsNullOrWhiteSpace(version)) return false;
            var tokens = version.Trim().Split('.');
            parts = new int[tokens.Length];
            bool anyDigit = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                var t = tokens[i];
                int n = 0, j = 0;
                while (j < t.Length && char.IsDigit(t[j]) && n < 100_000_000) { n = n * 10 + (t[j] - '0'); j++; }
                if (j > 0) anyDigit = true;
                parts[i] = n;
            }
            return anyDigit;
        }

        /// <summary>a &lt; b → 음수, 같으면 0, a &gt; b → 양수. 읽을 수 없는 버전은 예외.</summary>
        public static int Compare(string a, string b)
        {
            if (!TryParse(a, out var pa)) throw new FormatException($"버전을 읽을 수 없다: '{a}'");
            if (!TryParse(b, out var pb)) throw new FormatException($"버전을 읽을 수 없다: '{b}'");
            int len = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < len; i++)
            {
                int x = i < pa.Length ? pa[i] : 0;
                int y = i < pb.Length ? pb[i] : 0;
                if (x != y) return x < y ? -1 : 1;
            }
            return 0;
        }
    }
}
