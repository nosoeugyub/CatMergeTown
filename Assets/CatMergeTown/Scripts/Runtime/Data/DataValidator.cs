using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 데이터 테이블 검증: 형식 오류(LoadIssues) + ID 중복 + 없는 ID 참조 + GameConfig 범위(§3).
    /// 모든 문제는 CSV 줄 번호(머리글 = 1행)와 함께 보고한다.
    /// </summary>
    public static class DataValidator
    {
        public static List<DataIssue> Validate(GameDatabase db)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            var issues = new List<DataIssue>(db.LoadIssues);

            ValidateItems(db, issues);
            ValidateGenerators(db, issues);
            ValidateVillages(db, issues);
            ValidateOrders(db, issues);
            ValidateAugments(db, issues);
            ValidateLevels(db, issues);
            ValidateConfig(db.Config, issues);
            return issues;
        }

        /// <summary>검증하고 문제마다 콘솔에 출력한다 (오류 = LogError, 경고 = LogWarning). 오류 수를 반환.</summary>
        public static int ValidateAndLog(GameDatabase db)
        {
            var issues = Validate(db);
            int errors = 0;
            foreach (var issue in issues)
            {
                if (issue.Severity == IssueSeverity.Error)
                {
                    errors++;
                    Debug.LogError(issue.ToString());
                }
                else Debug.LogWarning(issue.ToString());
            }
            return errors;
        }

        // ───────── items ─────────

        private static void ValidateItems(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.ItemsTable;
            var seen = new Dictionary<ItemRef, int>();
            foreach (var i in db.Items)
            {
                if (string.IsNullOrEmpty(i.ChainId)) Err(issues, T, i.Line, "chain_id", "값이 비어 있다");
                if (i.Tier < 1) Err(issues, T, i.Line, "tier", $"단계는 1 이상이어야 한다 ({i.Tier})");

                if (seen.TryGetValue(i.Ref, out int first))
                    Err(issues, T, i.Line, "chain_id,tier", $"중복 아이템 {i.Ref} ({first}행과 같음)");
                else seen.Add(i.Ref, i.Line);
            }

            // 머지는 단계를 하나씩 올리므로 체인 안에 빠진 단계가 있으면 안 된다 (M2).
            foreach (var chain in db.Items.Where(i => !string.IsNullOrEmpty(i.ChainId)).GroupBy(i => i.ChainId))
            {
                int max = chain.Max(i => i.Tier);
                for (int tier = 1; tier < max; tier++)
                {
                    if (!db.HasItem(new ItemRef(chain.Key, tier)))
                        Err(issues, T, chain.First().Line, "tier", $"체인 {chain.Key} 에 {tier}단계가 없다 (최고 {max}단계)");
                }
            }
        }

        // ───────── generators ─────────

        private static void ValidateGenerators(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.GeneratorsTable;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var g in db.Generators)
            {
                if (string.IsNullOrEmpty(g.GenId)) Err(issues, T, g.Line, "gen_id", "값이 비어 있다");
                else if (seen.TryGetValue(g.GenId, out int first))
                    Err(issues, T, g.Line, "gen_id", $"중복 ID '{g.GenId}' ({first}행과 같음)");
                else seen.Add(g.GenId, g.Line);

                if (!db.HasItem(new ItemRef(g.ChainId, 1)))
                    Err(issues, T, g.Line, "chain_id", $"없는 체인 ID '{g.ChainId}' (items.csv 에 1단계가 없음)");

                if (g.Capacity.HasValue && g.Capacity.Value < 1)
                    Err(issues, T, g.Line, "capacity", $"생산량은 1 이상이어야 한다 ({g.Capacity})");
                if (g.CooldownSec.HasValue && g.CooldownSec.Value < 0)
                    Err(issues, T, g.Line, "cooldown_sec", $"쿨타임은 0 이상이어야 한다 ({g.CooldownSec})");
            }
        }

        // ───────── villages ─────────

        private static void ValidateVillages(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.VillagesTable;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var v in db.Villages)
            {
                if (string.IsNullOrEmpty(v.VillageId)) Err(issues, T, v.Line, "village_id", "값이 비어 있다");
                else if (seen.TryGetValue(v.VillageId, out int first))
                    Err(issues, T, v.Line, "village_id", $"중복 ID '{v.VillageId}' ({first}행과 같음)");
                else seen.Add(v.VillageId, v.Line);

                var size = db.BoardSize;
                foreach (var p in v.BoardLayout)
                {
                    if (db.GetGenerator(p.GenId) == null)
                        Err(issues, T, v.Line, "board_layout", $"없는 생산기 ID '{p.GenId}'");
                    if (p.HasPosition && (p.X < 0 || p.Y < 0 || p.X >= size.x || p.Y >= size.y))
                        Err(issues, T, v.Line, "board_layout", $"'{p.GenId}@{p.X},{p.Y}' 가 보드({size.x}×{size.y}) 밖이다");
                }

                CheckItemCounts(db, issues, T, v.Line, "start_items", v.StartItems);

                foreach (var th in v.AugmentThresholds)
                {
                    if (th.Kind == AugmentTriggerKind.AfterOrder && db.GetOrder(v.VillageId, th.Value) == null)
                        Err(issues, T, v.Line, "augment_thresholds", $"없는 주문 번호 after_order:{th.Value}");
                    if (th.Kind == AugmentTriggerKind.RestorePct && (th.Value <= 0 || th.Value > 100))
                        Err(issues, T, v.Line, "augment_thresholds", $"복구율 기준은 1~100 이어야 한다 ({th.Value})");
                    if (th.Kind == AugmentTriggerKind.SpecialRepair && th.Value < 1)
                        Err(issues, T, v.Line, "augment_thresholds", $"스페셜 수리 기준은 1 이상이어야 한다 (special:{th.Value})");
                }

                ValidateRestoreStages(v, issues);

                foreach (int no in v.PreviewOrders.Distinct())
                {
                    if (db.GetOrder(v.VillageId, no) == null)
                        Err(issues, T, v.Line, "preview_orders", $"없는 주문 번호 {v.VillageId}-{no}");
                }
            }
        }

        /// <summary>
        /// 복구 연출 단계 (M6, 레벨 §4): 0 으로 시작, 100 으로 끝, 오름차순, 2단계 이상.
        /// </summary>
        private static void ValidateRestoreStages(VillageRow v, List<DataIssue> issues)
        {
            const string T = GameDatabase.VillagesTable;
            const string C = "restore_stages";
            var s = v.RestoreStages;
            if (s.Count < 2)
            {
                Err(issues, T, v.Line, C, $"복구 단계 기준이 2개 이상 있어야 한다 (예: 0;40;100), 지금 {s.Count}개");
                return;
            }
            if (s[0] != 0) Err(issues, T, v.Line, C, $"첫 단계(복구 전)는 0 이어야 한다 ({s[0]})");
            if (s[s.Count - 1] != 100) Err(issues, T, v.Line, C, $"마지막 단계(복구 후)는 100 이어야 한다 ({s[s.Count - 1]})");
            for (int i = 1; i < s.Count; i++)
                if (s[i] <= s[i - 1])
                    Err(issues, T, v.Line, C, $"단계 기준은 오름차순이어야 한다 ({string.Join(";", s)})");
        }

        // ───────── orders ─────────

        private static void ValidateOrders(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.OrdersTable;
            var seen = new Dictionary<(string, int), int>();
            foreach (var o in db.Orders)
            {
                if (db.GetVillage(o.VillageId) == null)
                    Err(issues, T, o.Line, "village_id", $"없는 마을 ID '{o.VillageId}'");

                var key = (o.VillageId, o.OrderNo);
                if (seen.TryGetValue(key, out int first))
                    Err(issues, T, o.Line, "village_id,order_no", $"중복 주문 {o.VillageId}-{o.OrderNo} ({first}행과 같음)");
                else seen.Add(key, o.Line);

                // M5: 요구 아이템 1~2종
                if (o.Req.Count < 1 || o.Req.Count > 2)
                    Err(issues, T, o.Line, "req", $"요구 아이템은 1~2종이어야 한다 ({o.Req.Count}종)");
                CheckItemCounts(db, issues, T, o.Line, "req", o.Req);

                if (!string.IsNullOrEmpty(o.UnlockGen) && db.GetGenerator(o.UnlockGen) == null)
                    Err(issues, T, o.Line, "unlock_gen", $"없는 생산기 ID '{o.UnlockGen}'");

                if (o.RestorePct < 0 || o.RestorePct > 100)
                    Err(issues, T, o.Line, "restore_pct", $"복구 기여는 0~100 이어야 한다 ({o.RestorePct})");
            }
        }

        // ───────── augments ─────────

        private static void ValidateAugments(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.AugmentsTable;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var a in db.Augments)
            {
                if (string.IsNullOrEmpty(a.AugId)) Err(issues, T, a.Line, "aug_id", "값이 비어 있다");
                else if (seen.TryGetValue(a.AugId, out int first))
                    Err(issues, T, a.Line, "aug_id", $"중복 ID '{a.AugId}' ({first}행과 같음)");
                else seen.Add(a.AugId, a.Line);

                bool poolOk = a.IsFallback || db.GetVillage(a.Pool) != null;
                if (!poolOk) Err(issues, T, a.Line, "pool", $"없는 마을 ID '{a.Pool}' (village_id 또는 fallback)");

                if (!EffectTypes.IsKnown(a.EffectType))
                    Err(issues, T, a.Line, "effect_type", $"알 수 없는 effect_type '{a.EffectType}'");
                else
                    CheckAugmentTarget(db, issues, a);

                if (!string.IsNullOrEmpty(a.RequiresGen) && db.GetGenerator(a.RequiresGen) == null)
                    Err(issues, T, a.Line, "requires_gen", $"없는 생산기 ID '{a.RequiresGen}'");

                if (!string.IsNullOrEmpty(a.CapGroup) && (db.Config == null || !db.Config.TryGetCap(a.CapGroup, out _)))
                    Err(issues, T, a.Line, "cap_group", $"알 수 없는 cap_group '{a.CapGroup}'");

                // valid_orders: 마을 전용은 그 마을의 주문 번호를 가리켜야 한다. 대체 증강은 검사하지 않는다 (M7) → '*' 만 허용.
                if (a.IsFallback)
                {
                    if (!a.AllOrdersValid)
                        Err(issues, T, a.Line, "valid_orders", "대체 증강은 '*' (전부) 여야 한다");
                }
                else if (poolOk)
                {
                    if (!a.AllOrdersValid && a.ValidOrders.Count == 0)
                        Err(issues, T, a.Line, "valid_orders", "값이 비어 있다 (효과 있는 주문 번호 또는 '*')");
                    foreach (int no in a.ValidOrders.Distinct())
                    {
                        if (db.GetOrder(a.Pool, no) == null)
                            Err(issues, T, a.Line, "valid_orders", $"없는 주문 번호 {a.Pool}-{no}");
                    }
                }
            }
        }

        private static void CheckAugmentTarget(GameDatabase db, List<DataIssue> issues, AugmentRow a)
        {
            const string T = GameDatabase.AugmentsTable;
            string target = a.Target ?? "";
            bool wildcard = target == AugmentRow.Wildcard;

            switch (a.EffectType)
            {
                case EffectTypes.BonusOutput:
                case EffectTypes.CooldownDown:
                case EffectTypes.CapacityUp:
                    if (!wildcard && db.GetGenerator(target) == null)
                        Err(issues, T, a.Line, "target", $"없는 생산기 ID '{target}'");
                    break;

                case EffectTypes.ExtraRecipe:
                {
                    int gt = target.IndexOf('>');
                    if (gt <= 0 || gt == target.Length - 1)
                    {
                        Err(issues, T, a.Line, "target", $"'{target}' 는 gen_id>chain_id 형식이 아니다");
                        break;
                    }
                    string gen = target.Substring(0, gt).Trim();
                    string chain = target.Substring(gt + 1).Trim();
                    if (db.GetGenerator(gen) == null)
                        Err(issues, T, a.Line, "target", $"없는 생산기 ID '{gen}'");
                    if (!db.HasItem(new ItemRef(chain, 1)))
                        Err(issues, T, a.Line, "target", $"없는 체인 ID '{chain}'");
                    break;
                }

                case EffectTypes.MergeLuck:
                    if (!wildcard && !db.HasChain(target))
                        Err(issues, T, a.Line, "target", $"없는 체인 ID '{target}'");
                    break;

                case EffectTypes.ReturnOnDeliver:
                    if (!wildcard && target != "most_used" && !db.HasItem(new ItemRef(target, 1)))
                        Err(issues, T, a.Line, "target", $"없는 체인 ID '{target}'");
                    break;

                case EffectTypes.OrderDiscount:
                {
                    if (!ItemRef.TryParse(target, out var item))
                    {
                        Err(issues, T, a.Line, "target", $"'{target}' 는 체인:단계 형식이 아니다");
                        break;
                    }
                    if (!db.HasItem(item))
                    {
                        Err(issues, T, a.Line, "target", $"없는 아이템 ID '{item}'");
                        break;
                    }
                    // 대상 아이템이 효과 주문의 요구 아이템에 있어야 한다.
                    var orders = a.AllOrdersValid
                        ? db.Orders.Where(o => a.IsFallback || o.VillageId == a.Pool)
                        : a.ValidOrders.Select(no => db.GetOrder(a.Pool, no)).Where(o => o != null);
                    if (!orders.Any(o => o.Req.Any(r => r.Item.Equals(item))))
                        Err(issues, T, a.Line, "target", $"아이템 '{item}' 를 요구하는 주문이 valid_orders 에 없다");
                    break;
                }

                case EffectTypes.GoldUp:
                case EffectTypes.StageGoldUp:
                    if (target.Length > 0 && !wildcard)
                        Err(issues, T, a.Line, "target", $"골드 증강의 target 은 '*' 또는 빈칸이어야 한다 ('{target}')");
                    break;
            }
        }

        // ───────── 레벨 규칙 (마을 단위) ─────────

        /// <summary>
        /// 마을별 레벨 규칙:
        /// - 필수 주문 복구 기여 합 = 100 (M6), 주문 번호 1부터 연속
        /// - 요구 아이템 체인의 생산기가 그 주문 전에 있다 (시작 배치 또는 앞 주문의 unlock_gen) → 증강 없이 완료 가능 (레벨 §6)
        /// - unlock_gen 이 시작 배치와 겹치거나 두 번 해금되지 않는다
        /// - 마지막 복구율 증강 기준을 넘는 순간, 어떤 순서로 주문을 끝내도 필수 주문이 N개 이상 남는다 (컨셉 §2, 레벨 §6)
        /// </summary>
        private static void ValidateLevels(GameDatabase db, List<DataIssue> issues)
        {
            const string VT = GameDatabase.VillagesTable;
            const string OT = GameDatabase.OrdersTable;

            foreach (var v in db.Villages)
            {
                if (string.IsNullOrEmpty(v.VillageId)) continue;
                var orders = db.GetOrders(v.VillageId);
                if (orders.Count == 0)
                {
                    Err(issues, VT, v.Line, "village_id", $"{v.VillageId} 에 필수 주문이 없다");
                    continue;
                }

                int restoreSum = orders.Sum(o => o.RestorePct);
                if (restoreSum != 100)
                    Err(issues, OT, orders[0].Line, "restore_pct", $"{v.VillageId} 필수 주문 복구 기여 합이 100 이 아니다 ({restoreSum})");

                var nos = orders.Select(o => o.OrderNo).Distinct().OrderBy(n => n).ToList();
                for (int i = 0; i < nos.Count; i++)
                {
                    if (nos[i] == i + 1) continue;
                    Err(issues, OT, orders[0].Line, "order_no", $"{v.VillageId} 주문 번호가 1부터 이어지지 않는다 ({string.Join(",", nos)})");
                    break;
                }

                // 생산기 해금
                var startGens = new HashSet<string>(v.BoardLayout.Select(p => p.GenId), StringComparer.Ordinal);
                var unlockedAt = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var o in orders)
                {
                    if (string.IsNullOrEmpty(o.UnlockGen)) continue;
                    if (startGens.Contains(o.UnlockGen))
                        Err(issues, OT, o.Line, "unlock_gen", $"'{o.UnlockGen}' 는 이미 {v.VillageId} 시작 배치(board_layout)에 있다");
                    else if (unlockedAt.TryGetValue(o.UnlockGen, out int firstNo))
                        Err(issues, OT, o.Line, "unlock_gen", $"'{o.UnlockGen}' 는 이미 주문 {firstNo} 에서 해금된다");
                    else unlockedAt.Add(o.UnlockGen, o.OrderNo);
                }

                foreach (var o in orders)
                {
                    foreach (string chain in o.Req.Select(r => r.Item.ChainId).Distinct())
                    {
                        bool producible = db.Generators.Any(g => g.ChainId == chain && g.GenId != null &&
                            (startGens.Contains(g.GenId) || (unlockedAt.TryGetValue(g.GenId, out int no) && no < o.OrderNo)));
                        if (!producible)
                            Err(issues, OT, o.Line, "req",
                                $"체인 {chain} 을 만드는 생산기가 {v.VillageId} 주문 {o.OrderNo} 전에 없다 (board_layout 또는 앞 주문의 unlock_gen)");
                    }
                }

                // 마지막 복구율 증강 뒤 남는 주문 수
                var pctThresholds = v.AugmentThresholds.Where(t => t.Kind == AugmentTriggerKind.RestorePct).ToList();
                if (pctThresholds.Count > 0 && db.Config != null && orders.Count <= 24)
                {
                    int last = pctThresholds.Max(t => t.Value);
                    int openMax = Math.Max(1, db.Config.openOrdersMax);
                    int need = db.Config.minOrdersAfterLastAugment;
                    int worst = MinOrdersLeftWhenCrossing(orders, last, openMax);
                    if (worst >= 0 && worst < need)
                        Err(issues, VT, v.Line, "augment_thresholds",
                            $"복구율 {last}% 증강 뒤 남는 필수 주문이 {worst}개일 수 있다 (최소 {need}개, 동시 주문 {openMax}개 기준)");
                }
            }
        }

        /// <summary>
        /// 주문을 열리는 순서(번호 순, 동시에 openMax 개)대로 끝낼 수 있는 모든 경우를 따라가며,
        /// 복구율이 threshold 를 넘는 순간 남은 필수 주문 수의 최솟값. 넘는 경우가 없으면 -1.
        /// </summary>
        public static int MinOrdersLeftWhenCrossing(IList<OrderRow> orders, int threshold, int openMax)
        {
            int n = orders.Count;
            if (n == 0 || n > 30) return -1;
            var seen = new HashSet<int> { 0 };
            var queue = new Queue<int>();
            queue.Enqueue(0);
            int worst = int.MaxValue;

            while (queue.Count > 0)
            {
                int state = queue.Dequeue();
                int pct = 0, done = 0;
                for (int i = 0; i < n; i++)
                {
                    if ((state & (1 << i)) == 0) continue;
                    pct += orders[i].RestorePct;
                    done++;
                }

                int opened = 0;
                for (int i = 0; i < n && opened < openMax; i++)
                {
                    if ((state & (1 << i)) != 0) continue;
                    opened++;
                    int after = pct + orders[i].RestorePct;
                    if (pct < threshold && after >= threshold)
                        worst = Math.Min(worst, n - done - 1);
                    int next = state | (1 << i);
                    if (seen.Add(next)) queue.Enqueue(next);
                }
            }
            return worst == int.MaxValue ? -1 : worst;
        }

        // ───────── config ─────────

        /// <summary>GameConfig 필드의 [Range] (= §3 범위 열)를 벗어난 값을 찾는다.</summary>
        private static void ValidateConfig(GameConfig config, List<DataIssue> issues)
        {
            if (config == null)
            {
                Err(issues, "GameConfig", 0, null, "설정 에셋이 없다");
                return;
            }
            foreach (var f in typeof(GameConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                double value;
                if (f.FieldType == typeof(int)) value = (int)f.GetValue(config);
                else if (f.FieldType == typeof(float)) value = (float)f.GetValue(config);
                else continue;

                var range = f.GetCustomAttribute<RangeAttribute>();
                if (range != null && (value < range.min || value > range.max))
                    Err(issues, "GameConfig", 0, f.Name, $"{value} 가 범위 {range.min}~{range.max} 밖이다");

                var min = f.GetCustomAttribute<MinAttribute>();
                if (min != null && value < min.min)
                    Err(issues, "GameConfig", 0, f.Name, $"{value} 가 최솟값 {min.min} 보다 작다");
            }
        }

        // ───────── 공통 ─────────

        private static void CheckItemCounts(GameDatabase db, List<DataIssue> issues, string table, int line,
            string column, List<ItemCount> list)
        {
            foreach (var ic in list)
            {
                if (!db.HasItem(ic.Item))
                    Err(issues, table, line, column, $"없는 아이템 ID '{ic.Item}'");
                if (ic.Count < 1)
                    Err(issues, table, line, column, $"수량은 1 이상이어야 한다 ('{ic}')");
            }
        }

        private static void Err(List<DataIssue> issues, string table, int line, string column, string message) =>
            issues.Add(new DataIssue(IssueSeverity.Error, table, line, column, message));
    }
}
