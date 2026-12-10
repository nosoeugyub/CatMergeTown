using System;
using System.Collections.Generic;
using System.Linq;

namespace CatMergeTown.Data
{
    /// <summary>features.csv 한 줄 — 기능 하나가 처음 열리는 마을과 처음 열릴 때 안내 (12-10 남은작업 3-2).</summary>
    public sealed class FeatureRow
    {
        public int Line;
        public string FeatureId;

        /// <summary>이 마을부터 열린다 (마을 번호가 같거나 크면 열림).</summary>
        public string VillageId;

        public string Name;

        /// <summary>그 마을에 처음 들어갈 때 한 번 띄우는 안내. 비면 안내 없음.</summary>
        public string Notice;
    }

    /// <summary>
    /// 기능 해금 표 (features.csv, 12-10 남은작업 3-2). 가십하버 FunctionEnableConfig(인벤토리 Lv2·상점 Lv3·버블 Lv4)처럼
    /// 기능을 마을 순서대로 하나씩 연다 — 수치 구조만 참고.
    /// - 미션·버블·소멸형 생산기: 열리기 전 마을의 missions/bubbles/temp_generators 줄은 꺼진다 (LevelExtras).
    ///   줄을 지우지 않았으므로 이 표의 마을만 바꾸면 다시 켜진다.
    /// - 상점: 열리기 전에는 다이아 칸을 눌러도 "마을 n부터 열려요" 안내만.
    /// - 이종머지·짙은 안개: 데이터가 이미 그 마을부터라 표와 맞는지만 검사한다 (CheckData).
    /// 표가 없으면(테스트·옛 데이터) 모든 기능이 처음부터 열린 것으로 본다.
    /// </summary>
    public sealed class FeatureTable
    {
        public const string Table = "features.csv";

        public const string Merge = "merge";
        public const string Inventory = "inventory";
        public const string Mission = "mission";
        public const string Shop = "shop";
        public const string Bubble = "bubble";
        public const string TempGenerator = "temp_generator";
        public const string CrossMerge = "cross_merge";
        public const string ThickFog = "thick_fog";
        /// <summary>12-11 5-8 스타터 번들 (48시간 한정 상품).</summary>
        public const string StarterBundle = "starter_bundle";

        public static readonly string[] Known = { Merge, Inventory, Mission, Shop, Bubble, TempGenerator, CrossMerge, ThickFog, StarterBundle };
        public static readonly string[] Columns = { "feature_id", "village_id", "name", "notice" };

        public readonly List<FeatureRow> Rows = new List<FeatureRow>();
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        /// <summary>"V03" → 3. 숫자가 없으면 0.</summary>
        public static int VillageNumber(string villageId)
        {
            if (string.IsNullOrEmpty(villageId)) return 0;
            string digits = new string(villageId.Where(char.IsDigit).ToArray());
            return int.TryParse(digits, out int n) ? n : 0;
        }

        public FeatureRow Get(string featureId) =>
            Rows.FirstOrDefault(r => string.Equals(r.FeatureId, featureId, StringComparison.Ordinal));

        /// <summary>그 마을에서 기능이 열려 있나. 표에 없는 기능은 열림.</summary>
        public bool IsUnlocked(string featureId, string villageId)
        {
            var row = Get(featureId);
            return row == null || VillageNumber(villageId) >= VillageNumber(row.VillageId);
        }

        /// <summary>표가 없으면 열림 (db.Features == null).</summary>
        public static bool IsUnlocked(FeatureTable table, string featureId, string villageId) =>
            table == null || table.IsUnlocked(featureId, villageId);

        /// <summary>이 마을에서 처음 열리는 기능 (안내가 있는 것만, 표 순서).</summary>
        public List<FeatureRow> NoticesFor(string villageId) =>
            Rows.Where(r => string.Equals(r.VillageId, villageId, StringComparison.Ordinal) && !string.IsNullOrEmpty(r.Notice)).ToList();

        /// <summary>잠긴 기능 안내 ("상점은 마을 3부터 열려요").</summary>
        public string LockedMessage(string featureId)
        {
            var row = Get(featureId);
            if (row == null) return null;
            string name = string.IsNullOrEmpty(row.Name) ? row.FeatureId : row.Name;
            return $"{name}{Josa(name)} 마을 {VillageNumber(row.VillageId)}부터 열려요";
        }

        /// <summary>은/는 (받침 있으면 은).</summary>
        private static string Josa(string word)
        {
            if (string.IsNullOrEmpty(word)) return "는";
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return "는";
            return (c - 0xAC00) % 28 != 0 ? "은" : "는";
        }

        public static FeatureTable FromCsv(string csv)
        {
            var t = new FeatureTable();
            if (string.IsNullOrWhiteSpace(csv)) return t;
            var table = CsvTable.Parse(Table, csv);
            foreach (var col in Columns)
                if (!table.HasColumn(col)) t.Err(table.HeaderLine, col, "열이 없다");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in table.Rows)
            {
                var row = new FeatureRow
                {
                    Line = r.Line,
                    FeatureId = (r.Get("feature_id") ?? "").Trim(),
                    VillageId = (r.Get("village_id") ?? "").Trim(),
                    Name = (r.Get("name") ?? "").Trim(),
                    Notice = (r.Get("notice") ?? "").Trim(),
                };
                if (!Known.Contains(row.FeatureId)) { t.Err(r.Line, "feature_id", $"모르는 기능 '{row.FeatureId}' ({string.Join("/", Known)})"); continue; }
                if (!seen.Add(row.FeatureId)) { t.Err(r.Line, "feature_id", $"'{row.FeatureId}' 가 두 번 나온다"); continue; }
                if (VillageNumber(row.VillageId) < 1) { t.Err(r.Line, "village_id", $"마을 ID 가 아니다 '{row.VillageId}'"); continue; }
                t.Rows.Add(row);
            }
            return t;
        }

        /// <summary>
        /// 데이터가 표와 맞는지 (경고). 열리기 전 마을의 미션·버블·소멸형 생산기 줄은 꺼진다고 알리고,
        /// 이종머지 레시피·짙은 안개가 열리기 전 마을에 있으면 경고한다.
        /// </summary>
        public List<DataIssue> CheckData(GameDatabase db)
        {
            var list = new List<DataIssue>();
            if (db == null) return list;
            void Warn(string table, int line, string col, string msg) => list.Add(new DataIssue(IssueSeverity.Warning, table, line, col, msg));
            if (db.Extras != null)
            {
                foreach (var m in db.Extras.Missions.Where(m => !IsUnlocked(Mission, m.VillageId)))
                    Warn(LevelExtras.MissionsTable, m.Line, "village_id", $"{m.VillageId} 는 미션이 열리기 전 — 이 줄은 꺼진다");
                foreach (var b in db.Extras.Bubbles.Where(b => !IsUnlocked(Bubble, b.VillageId)))
                    Warn(LevelExtras.BubblesTable, b.Line, "village_id", $"{b.VillageId} 는 버블이 열리기 전 — 이 줄은 꺼진다");
                foreach (var g in db.Extras.TempGenerators.Where(g => !IsUnlocked(TempGenerator, g.VillageId)))
                    Warn(LevelExtras.TempGeneratorsTable, g.Line, "village_id", $"{g.VillageId} 는 소멸형 생산기가 열리기 전 — 이 줄은 꺼진다");
            }
            if (db.Recipes != null)
                foreach (var r in db.Recipes.Rows.Where(r => !IsUnlocked(CrossMerge, r.VillageId)))
                    Warn(RecipeTable.Table, r.Line, "village_id", $"{r.VillageId} 는 이종머지가 열리기 전이다");
            foreach (var v in db.Villages.Where(v => v.ThickFog.Count > 0 && !IsUnlocked(ThickFog, v.VillageId)))
                Warn(GameDatabase.VillagesTable, v.Line, "thick_fog", $"{v.VillageId} 는 짙은 안개가 열리기 전이다");
            return list;
        }

        private void Err(int line, string col, string msg) => Issues.Add(new DataIssue(IssueSeverity.Error, Table, line, col, msg));
    }
}
