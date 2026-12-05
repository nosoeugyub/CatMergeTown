using System;
using System.Collections.Generic;
using System.Linq;

namespace CatMergeTown.Data
{
    /// <summary>랜덤 주문을 내는 주민 1명 (npc_pool.csv, 12-06).</summary>
    public sealed class NpcPoolRow
    {
        public int Line;
        public string NpcId;

        /// <summary>사는 마을. 이 마을에서 랜덤 주문을 낸다 (집이 있으면 집을 고친 뒤부터).</summary>
        public string VillageId;

        /// <summary>좋아하는 체인 (A;B …). 지금 만들 수 있는 체인 중 이것부터 고른다.</summary>
        public readonly List<string> Likes = new List<string>();

        /// <summary>가끔 손님으로 찾아가는 마을 (앞 마을 주민이 다음 마을에 들른다).</summary>
        public readonly List<string> GuestIn = new List<string>();
    }

    /// <summary>랜덤 주문 대사 1쌍 (npc_lines.csv). {item:이} {item:을} {item} 은 첫 요구 아이템 이름으로 바뀐다.</summary>
    public sealed class NpcLineRow
    {
        public int Line;
        public string NpcId;
        public string Request;
        public string Thanks;
    }

    /// <summary>
    /// 랜덤 주문 주민 풀 + 대사 (12-06 4단계). 이야기 주문(orders.csv)을 다 열면 빈자리는 이 표로 만든 랜덤 주문이 채운다.
    /// 데이터 소스에 없으면 null — 예전처럼 납품한 이야기 주문을 다시 연다.
    /// </summary>
    public sealed class NpcOrderTable
    {
        public const string PoolTable = "npc_pool.csv";
        public const string LinesTable = "npc_lines.csv";

        public readonly List<NpcPoolRow> Pool = new List<NpcPoolRow>();
        public readonly List<NpcLineRow> Lines = new List<NpcLineRow>();
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        public NpcPoolRow Get(string npcId) => Pool.FirstOrDefault(p => p.NpcId == npcId);

        /// <summary>그 마을에 사는 주민.</summary>
        public List<NpcPoolRow> Residents(string villageId) => Pool.Where(p => p.VillageId == villageId).ToList();

        /// <summary>그 마을에 가끔 손님으로 오는 다른 마을 주민.</summary>
        public List<NpcPoolRow> Guests(string villageId) =>
            Pool.Where(p => p.VillageId != villageId && p.GuestIn.Contains(villageId)).ToList();

        public List<NpcLineRow> LinesOf(string npcId) => Lines.Where(l => l.NpcId == npcId).ToList();

        public bool InPool(string villageId, string npcId) => Pool.Any(p => p.NpcId == npcId && p.VillageId == villageId);

        public static NpcOrderTable FromCsv(GameDatabase db, string poolCsv, string linesCsv)
        {
            var t = new NpcOrderTable();
            if (!string.IsNullOrEmpty(poolCsv))
                foreach (var r in CsvTable.Parse(PoolTable, poolCsv).Rows)
                {
                    var p = new NpcPoolRow { Line = r.Line, NpcId = r.Get("npc_id").Trim(), VillageId = r.Get("village_id").Trim() };
                    foreach (var s in r.Get("likes").Split(';')) if (!string.IsNullOrWhiteSpace(s)) p.Likes.Add(s.Trim());
                    foreach (var s in r.Get("guest_in").Split(';')) if (!string.IsNullOrWhiteSpace(s)) p.GuestIn.Add(s.Trim());
                    t.Pool.Add(p);
                }
            if (!string.IsNullOrEmpty(linesCsv))
                foreach (var r in CsvTable.Parse(LinesTable, linesCsv).Rows)
                    t.Lines.Add(new NpcLineRow
                    {
                        Line = r.Line,
                        NpcId = r.Get("npc_id").Trim(),
                        Request = r.Get("request").Trim(),
                        Thanks = r.Get("thanks").Trim(),
                    });
            if (db != null) t.Validate(db);
            return t;
        }

        private void Validate(GameDatabase db)
        {
            var ids = new HashSet<string>();
            foreach (var p in Pool)
            {
                if (string.IsNullOrEmpty(p.NpcId) || !ids.Add(p.NpcId)) Err(PoolTable, p.Line, "npc_id", $"비었거나 중복 '{p.NpcId}'");
                if (db.GetVillage(p.VillageId) == null) Err(PoolTable, p.Line, "village_id", $"없는 마을 '{p.VillageId}'");
                if (p.Likes.Count == 0) Err(PoolTable, p.Line, "likes", "좋아하는 체인이 없다");
                foreach (var c in p.Likes)
                    if (!db.Generators.Any(g => g.ChainId == c)) Err(PoolTable, p.Line, "likes", $"생산기가 없는 체인 '{c}'");
                foreach (var v in p.GuestIn)
                    if (db.GetVillage(v) == null || v == p.VillageId) Err(PoolTable, p.Line, "guest_in", $"잘못된 마을 '{v}'");
                if (!Lines.Any(l => l.NpcId == p.NpcId)) Err(PoolTable, p.Line, "npc_id", $"{p.NpcId} 대사가 npc_lines.csv 에 없다");
            }
            foreach (var l in Lines)
            {
                if (!ids.Contains(l.NpcId)) Err(LinesTable, l.Line, "npc_id", $"npc_pool.csv 에 없는 주민 '{l.NpcId}'");
                if (string.IsNullOrEmpty(l.Request) || string.IsNullOrEmpty(l.Thanks)) Err(LinesTable, l.Line, "request", "요청·감사 대사가 비어 있다");
                foreach (var text in new[] { l.Request, l.Thanks })
                    if (text != null && !KoreanJosa.IsValidTemplate(text)) Err(LinesTable, l.Line, "request", $"모르는 자리표시 '{text}'");
            }
            foreach (var v in db.Villages)
                if (Pool.Count > 0 && Residents(v.VillageId).Count == 0) Err(PoolTable, 0, "village_id", $"{v.VillageId} 주민이 없다");
        }

        private void Err(string table, int line, string column, string message) =>
            Issues.Add(new DataIssue(IssueSeverity.Error, table, line, column, message));
    }

    /// <summary>한국어 조사: 앞 글자 받침에 따라 이/가, 을/를, 은/는, 과/와, 으로/로.</summary>
    public static class KoreanJosa
    {
        private static readonly string[] Keys = { "이", "을", "은", "과", "으로" };

        /// <summary>받침 있으면 "을", 없으면 "를". 한글이 아니면 "을(를)" (섬 홈 안내 문구).</summary>
        public static string EulReul(string word)
        {
            if (string.IsNullOrEmpty(word)) return "를";
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return "을(를)";
            return (c - 0xAC00) % 28 == 0 ? "를" : "을";
        }

        public static bool HasBatchim(string word, out bool rieul)
        {
            rieul = false;
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return false;
            int jong = (c - 0xAC00) % 28;
            rieul = jong == 8;
            return jong != 0;
        }

        public static string Pick(string word, string key)
        {
            bool batchim = HasBatchim(word, out bool rieul);
            switch (key)
            {
                case "이": return batchim ? "이" : "가";
                case "을": return batchim ? "을" : "를";
                case "은": return batchim ? "은" : "는";
                case "과": return batchim ? "과" : "와";
                case "으로": return batchim && !rieul ? "으로" : "로";
                default: return "";
            }
        }

        /// <summary>{item} / {item:이} 등을 아이템 이름 + 조사로 바꾼다.</summary>
        public static string Fill(string template, string item)
        {
            if (string.IsNullOrEmpty(template)) return template;
            item = item ?? "";
            var sb = new System.Text.StringBuilder();
            int i = 0;
            while (i < template.Length)
            {
                int open = template.IndexOf("{item", i, StringComparison.Ordinal);
                if (open < 0) { sb.Append(template, i, template.Length - i); break; }
                int close = template.IndexOf('}', open);
                if (close < 0) { sb.Append(template, i, template.Length - i); break; }
                sb.Append(template, i, open - i);
                string inner = template.Substring(open + 1, close - open - 1); // item 또는 item:이
                int colon = inner.IndexOf(':');
                sb.Append(item);
                if (colon >= 0) sb.Append(Pick(item, inner.Substring(colon + 1)));
                i = close + 1;
            }
            return sb.ToString();
        }

        public static bool IsValidTemplate(string template)
        {
            int i = 0;
            while ((i = template.IndexOf('{', i)) >= 0)
            {
                int close = template.IndexOf('}', i);
                if (close < 0) return false;
                string inner = template.Substring(i + 1, close - i - 1);
                if (inner != "item" && !(inner.StartsWith("item:", StringComparison.Ordinal) && Array.IndexOf(Keys, inner.Substring(5)) >= 0))
                    return false;
                i = close + 1;
            }
            return true;
        }
    }
}
