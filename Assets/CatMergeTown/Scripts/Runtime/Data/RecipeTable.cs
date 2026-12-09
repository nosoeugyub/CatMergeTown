using System;
using System.Collections.Generic;
using System.Linq;

namespace CatMergeTown.Data
{
    /// <summary>recipes.csv 한 줄 — 이종머지 레시피 (12-09, 마을 8부터).</summary>
    public sealed class RecipeRow
    {
        public int Line;
        public string RecipeId;

        /// <summary>도감·발견 기록에서 묶이는 마을.</summary>
        public string VillageId;

        public ItemRef InA;
        public ItemRef InB;

        /// <summary>결과물 = 특제품 (체인 R). items.csv 에 이름·그림이 있다.</summary>
        public ItemRef Out;

        public string Name;

        /// <summary>두 재료가 (순서 상관없이) 이 레시피와 맞는다.</summary>
        public bool Matches(ItemRef a, ItemRef b) => (InA.Equals(a) && InB.Equals(b)) || (InA.Equals(b) && InB.Equals(a));

        /// <summary>item 이 재료 중 하나이면 짝 재료.</summary>
        public bool TryGetPartner(ItemRef item, out ItemRef partner)
        {
            if (InA.Equals(item)) { partner = InB; return true; }
            if (InB.Equals(item)) { partner = InA; return true; }
            partner = default;
            return false;
        }
    }

    /// <summary>
    /// 이종머지 레시피 표 (recipes.csv, 12-09 확정 — 이종머지 기획 초안 그대로).
    /// - 서로 다른 체인 아이템 2개를 레시피대로 겹치면 두 재료가 사라지고 놓은 칸에 특제품 1개가 생긴다. 순서는 상관없다.
    /// - 재료 단계는 정확히 맞아야 한다 (더 높은 단계로 대신할 수 없다).
    /// - 특제품(체인 R)은 일반 머지가 안 된다. 하우징에서는 이종머지를 하지 않는다.
    /// </summary>
    public sealed class RecipeTable
    {
        public const string Table = "recipes.csv";

        /// <summary>특제품 체인. items.csv 에서 단계 = 레시피 순번 (R:1, R:2 …).</summary>
        public const string SpecialChain = "R";

        public static readonly string[] Columns = { "recipe_id", "village_id", "in_a", "in_b", "out" };

        public readonly List<RecipeRow> Rows = new List<RecipeRow>();
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        public static bool IsSpecial(string chainId) => string.Equals(chainId, SpecialChain, StringComparison.Ordinal);

        public static bool IsSpecial(ItemRef item) => IsSpecial(item.ChainId);

        /// <summary>두 재료로 만드는 레시피. 없으면 null.</summary>
        public RecipeRow Find(ItemRef a, ItemRef b) => Rows.FirstOrDefault(r => r.Matches(a, b));

        /// <summary>이 특제품을 만드는 레시피. 없으면 null.</summary>
        public RecipeRow FindByOutput(ItemRef output) => Rows.FirstOrDefault(r => r.Out.Equals(output));

        /// <summary>item 과 짝이 되는 재료들 (끄는 중 짝 표시용).</summary>
        public IEnumerable<ItemRef> PartnersOf(ItemRef item)
        {
            foreach (var r in Rows)
                if (r.TryGetPartner(item, out var p)) yield return p;
        }

        public List<RecipeRow> GetVillageRecipes(string villageId) => Rows.Where(r => r.VillageId == villageId).ToList();

        public static RecipeTable FromCsv(GameDatabase db, string csv)
        {
            var t = new RecipeTable();
            if (string.IsNullOrWhiteSpace(csv)) return t;
            var table = CsvTable.Parse(Table, csv);
            foreach (var col in Columns)
                if (!table.HasColumn(col)) t.Err(table.HeaderLine, col, "열이 없다");
            var pairs = new HashSet<string>(StringComparer.Ordinal);
            var outs = new HashSet<ItemRef>();
            foreach (var r in table.Rows)
            {
                var row = new RecipeRow
                {
                    Line = r.Line,
                    RecipeId = (r.Get("recipe_id") ?? "").Trim(),
                    VillageId = (r.Get("village_id") ?? "").Trim(),
                    Name = (r.Get("name") ?? "").Trim(),
                };
                bool ok = true;
                ok &= t.ParseItem(r, "in_a", out row.InA);
                ok &= t.ParseItem(r, "in_b", out row.InB);
                ok &= t.ParseItem(r, "out", out row.Out);
                if (string.IsNullOrEmpty(row.RecipeId)) t.Err(r.Line, "recipe_id", "비었다");
                if (!ok) continue;
                if (string.Equals(row.InA.ChainId, row.InB.ChainId, StringComparison.Ordinal))
                    t.Err(r.Line, "in_b", $"두 재료가 같은 체인이다 ({row.InA} + {row.InB}) — 이종머지는 서로 다른 체인만");
                if (IsSpecial(row.InA) || IsSpecial(row.InB))
                    t.Err(r.Line, "in_a", "특제품은 재료가 될 수 없다");
                if (!IsSpecial(row.Out))
                    t.Err(r.Line, "out", $"결과물은 특제품 체인 {SpecialChain} 이어야 한다 ('{row.Out}')");
                if (db != null)
                {
                    foreach (var (col, item) in new[] { ("in_a", row.InA), ("in_b", row.InB), ("out", row.Out) })
                        if (!db.HasItem(item)) t.Err(r.Line, col, $"아이템 '{item}' 이 items.csv 에 없다");
                    if (db.GetVillage(row.VillageId) == null) t.Err(r.Line, "village_id", $"마을 '{row.VillageId}' 가 villages.csv 에 없다");
                }
                string key = string.CompareOrdinal(row.InA.ToString(), row.InB.ToString()) < 0 ? $"{row.InA}+{row.InB}" : $"{row.InB}+{row.InA}";
                if (!pairs.Add(key)) t.Err(r.Line, "in_a", $"같은 재료 조합이 두 번 있다 ({key})");
                if (!outs.Add(row.Out)) t.Err(r.Line, "out", $"결과물 '{row.Out}' 을 만드는 레시피가 두 개다");
                t.Rows.Add(row);
            }
            return t;
        }

        private bool ParseItem(CsvRow r, string col, out ItemRef item)
        {
            string s = r.Get(col);
            if (ItemRef.TryParse(s, out item)) return true;
            Err(r.Line, col, $"아이템 표기가 아니다 '{s}'");
            return false;
        }

        private void Err(int line, string col, string msg) => Issues.Add(new DataIssue(IssueSeverity.Error, Table, line, col, msg));
    }
}
