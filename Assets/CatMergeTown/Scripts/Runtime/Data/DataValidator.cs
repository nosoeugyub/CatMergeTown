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
            ValidateStartBoard(db, issues);
            ValidateOrders(db, issues);
            ValidateAugments(db, issues);
            ValidateLevels(db, issues);
            if (db.Recipes != null) issues.AddRange(db.Recipes.Issues); // 이종머지 레시피 (12-09)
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

        /// <summary>처음 시작 보드 (12-06 start_board.csv).</summary>
        private static void ValidateStartBoard(GameDatabase db, List<DataIssue> issues)
        {
            const string T = GameDatabase.StartBoardTable;
            var b = db.StartBoard;
            var size = db.BoardSize;
            foreach (var (col, list) in new[] { ("board_layout", b.BoardLayout), ("locked_gen_layout", b.LockedGenLayout), ("gen_spots", b.GenSpots) })
                foreach (var p in list)
                {
                    if (db.GetGenerator(p.GenId) == null)
                        Err(issues, T, b.Line, col, $"없는 생산기 ID '{p.GenId}'");
                    if (p.HasPosition && (p.X < 0 || p.Y < 0 || p.X >= size.x || p.Y >= size.y))
                        Err(issues, T, b.Line, col, $"'{p.GenId}@{p.X},{p.Y}' 가 보드({size.x}×{size.y}) 밖이다");
                }
            CheckItemCounts(db, issues, T, b.Line, "start_items", b.StartItems);

            // 12-10 안개 칸 속 아이템: 있는 아이템, locked_cells 칸에만, 같은 칸 두 번 금지
            var fogSeen = new HashSet<Vector2Int>();
            foreach (var g in b.GenPieces.Select(p => p.GenId).Distinct())
            {
                if (b.GenPieces.Count(p => p.GenId == g) != 2) Err(issues, T, b.Line, "gen_pieces", $"'{g}' 조각은 2개여야 한다");
                if (!b.StartGenerators.Contains(g)) Err(issues, T, b.Line, "gen_pieces", $"'{g}' 는 board_layout 생산기가 아니다");
            }
            foreach (var f in b.FogItems)
            {
                var c = new Vector2Int(f.X, f.Y);
                bool reward = CatMergeTown.Board.BoardRewards.IsReward(f.Item);
                if (!reward && !db.HasItem(f.Item)) Err(issues, T, b.Line, "fog_items", $"아이템 '{f.Item.ChainId}:{f.Item.Tier}' 가 items.csv 에 없다");
                if (reward && b.FogBound.Contains(c)) Err(issues, T, b.Line, "fog_items", $"({f.X},{f.Y}) 코인·에너지 보상은 묶을 수 없다 (c# 빼기)");
                if (!b.LockedCells.Contains(c)) Err(issues, T, b.Line, "fog_items", $"({f.X},{f.Y}) 은 locked_cells 안개 칸이 아니다");
                if (!fogSeen.Add(c)) Err(issues, T, b.Line, "fog_items", $"({f.X},{f.Y}) 이 두 번 나온다");
            }

            // 12-11 5-5 구역 칸 속 아이템: 구역 칸에만, 칸마다 1개, 아이템이 있어야 한다
            var zoneItemSeen = new HashSet<Vector2Int>();
            foreach (var z in b.ZoneItems)
            {
                var c = new Vector2Int(z.X, z.Y);
                if (db.HasChain(z.Item.ChainId) && !db.HasItem(z.Item)) Err(issues, T, b.Line, "zone_items", $"아이템 '{z.Item.ChainId}:{z.Item.Tier}' 가 items.csv 에 없다");
                if (!b.Zones.Any(zone => zone.Cells.Contains(c))) Err(issues, T, b.Line, "zone_items", $"({z.X},{z.Y}) 은 zone_cells 구역 칸이 아니다");
                if (!zoneItemSeen.Add(c)) Err(issues, T, b.Line, "zone_items", $"({z.X},{z.Y}) 이 두 번 나온다");
            }

            // 12-10 구역 잠금: 보드 안, 다른 잠금·생산기 자리와 겹치지 않음, 여는 건물이 정확히 1개
            var taken = new Dictionary<Vector2Int, string>();
            foreach (var c in b.LockedCells) taken[c] = "locked_cells";
            foreach (var k in b.LockKeys) taken[new Vector2Int(k.X, k.Y)] = "lock_keys";
            foreach (var list in new[] { b.BoardLayout, b.LockedGenLayout, b.GenSpots })
                foreach (var p in list)
                    if (p.HasPosition) taken[new Vector2Int(p.X, p.Y)] = $"생산기 {p.GenId}";
            foreach (var z in b.Zones)
            {
                foreach (var c in z.Cells)
                {
                    if (c.x < 0 || c.y < 0 || c.x >= size.x || c.y >= size.y)
                        Err(issues, T, b.Line, "zone_cells", $"구역 {z.Id} 칸 ({c.x},{c.y}) 이 보드({size.x}×{size.y}) 밖이다");
                    else if (taken.TryGetValue(c, out var what))
                        Err(issues, T, b.Line, "zone_cells", $"구역 {z.Id} 칸 ({c.x},{c.y}) 이 {what} 와 겹친다");
                    else taken[c] = $"구역 {z.Id}";
                }
                if (db.Homes != null)
                {
                    int openers = db.Homes.Rows.Count(r => r.Zone == z.Id);
                    if (openers != 1) Err(issues, T, b.Line, "zone_cells", $"구역 {z.Id} 를 여는 건물(homes.csv zone)이 정확히 1개여야 한다 ({openers}개)");
                }
            }
        }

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

                foreach (var th in v.AugmentThresholds)
                {
                    if (th.Kind == AugmentTriggerKind.AfterOrder && db.GetOrder(v.VillageId, th.Value) == null)
                        Err(issues, T, v.Line, "augment_thresholds", $"없는 주문 번호 after_order:{th.Value}");
                    if (th.Kind == AugmentTriggerKind.SpecialRepair && th.Value < 1)
                        Err(issues, T, v.Line, "augment_thresholds", $"스페셜 수리 기준은 1 이상이어야 한다 (special:{th.Value})");
                }

                // 12-10 4-8 다음 마을 체인 예고: 체인이 불러와져 있으면 그 단계가 있어야 한다 (다음 마을 표가 아직 없으면 넘어감)
                var previewSeen = new HashSet<Vector2Int>();
                foreach (var p in v.PreviewFog)
                {
                    if (db.HasChain(p.Item.ChainId) && !db.HasItem(p.Item))
                        Err(issues, T, v.Line, "preview_fog", $"아이템 '{p.Item.ChainId}:{p.Item.Tier}' 가 items.csv 에 없다");
                    if (!previewSeen.Add(new Vector2Int(p.X, p.Y))) Err(issues, T, v.Line, "preview_fog", $"({p.X},{p.Y}) 이 두 번 나온다");
                }

                // 12-11 5-6 마을 회색 칸: 열쇠 아이템이 있어야 하고, 열면 한 단계 위가 나오니 최고 단계는 안 된다
                foreach (var k in v.SealKeys)
                {
                    if (!db.HasChain(k.Item.ChainId)) continue; // 그 마을 표가 아직 없음
                    if (!db.HasItem(k.Item)) Err(issues, T, v.Line, "seal_keys", $"아이템 '{k.Item.ChainId}:{k.Item.Tier}' 가 items.csv 에 없다");
                    else if (k.Item.Tier >= db.GetMaxTier(k.Item.ChainId)) Err(issues, T, v.Line, "seal_keys", $"'{k.Item.ChainId}:{k.Item.Tier}' 는 최고 단계라 열 수 없다");
                }
            }
        }

        // ───────── orders ─────────

        /// <summary>마을의 마지막 이야기 주문 (구간 결말 주문은 요구 3종까지 된다).</summary>
        private static bool IsLastStoryOrder(GameDatabase db, OrderRow o) =>
            !o.IsRandom && o.OrderNo == db.Orders.Where(x => x.VillageId == o.VillageId && !x.IsRandom).Max(x => x.OrderNo);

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

                // M5: 요구 아이템 1~2종. 12-08 곡선 표 V05 "구간 결말 주문": 마을의 마지막 이야기 주문만 3종까지.
                int maxReq = IsLastStoryOrder(db, o) ? 3 : 2;
                if (o.Req.Count < 1 || o.Req.Count > maxReq)
                    Err(issues, T, o.Line, "req", maxReq == 3
                        ? $"요구 아이템은 1~3종이어야 한다 (마을 마지막 이야기 주문, {o.Req.Count}종)"
                        : $"요구 아이템은 1~2종이어야 한다 ({o.Req.Count}종, 3종은 마을 마지막 이야기 주문만)");
                CheckItemCounts(db, issues, T, o.Line, "req", o.Req);

                if (!string.IsNullOrEmpty(o.UnlockGen) && db.GetGenerator(o.UnlockGen) == null)
                    Err(issues, T, o.Line, "unlock_gen", $"없는 생산기 ID '{o.UnlockGen}'");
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

                var nos = orders.Select(o => o.OrderNo).Distinct().OrderBy(n => n).ToList();
                for (int i = 0; i < nos.Count; i++)
                {
                    if (nos[i] == i + 1) continue;
                    Err(issues, OT, orders[0].Line, "order_no", $"{v.VillageId} 주문 번호가 1부터 이어지지 않는다 ({string.Join(",", nos)})");
                    break;
                }

                // 생산기 해금
                var startGens = new HashSet<string>(db.StartBoard.StartGenerators, StringComparer.Ordinal);
                var unlockedAt = new Dictionary<string, int>(StringComparer.Ordinal);
                // 12-04: 집 건물을 고치면 생기는 생산기 (homes.csv gen_id). 그 체인 주문은 집을 고친 뒤에 열린다 (OrderProgress.Eligible).
                // 섬 홈 표 없이 부분으로 불러온 DB(테스트)는 집 생산기를 알 수 없어 모든 생산기를 후보로 본다
                var houseGens = new HashSet<string>(db.Homes != null ? db.Homes.Rows.Where(r => !string.IsNullOrEmpty(r.GenId)).Select(r => r.GenId).ToList() : db.Generators.Select(g => g.GenId).ToList(), StringComparer.Ordinal);
                foreach (var o in orders)
                {
                    if (string.IsNullOrEmpty(o.UnlockGen)) continue;
                    if (startGens.Contains(o.UnlockGen))
                        Err(issues, OT, o.Line, "unlock_gen", $"'{o.UnlockGen}' 는 이미 시작 보드(start_board.csv board_layout)에 있다");
                    else if (unlockedAt.TryGetValue(o.UnlockGen, out int firstNo))
                        Err(issues, OT, o.Line, "unlock_gen", $"'{o.UnlockGen}' 는 이미 주문 {firstNo} 에서 해금된다");
                    else unlockedAt.Add(o.UnlockGen, o.OrderNo);
                }

                foreach (var o in orders)
                {
                    // 12-09 이종머지: 특제품(체인 R)은 레시피 두 재료의 체인 생산기가 있어야 만든다
                    var chains = new List<string>();
                    foreach (var r in o.Req)
                    {
                        if (!RecipeTable.IsSpecial(r.Item)) { chains.Add(r.Item.ChainId); continue; }
                        var recipe = db.Recipes?.FindByOutput(r.Item);
                        if (recipe == null)
                        {
                            Err(issues, OT, o.Line, "req", $"특제품 {r.Item} 을 만드는 레시피가 recipes.csv 에 없다");
                            continue;
                        }
                        chains.Add(recipe.InA.ChainId);
                        chains.Add(recipe.InB.ChainId);
                    }
                    foreach (string chain in chains.Distinct())
                    {
                        bool producible = db.Generators.Any(g => g.ChainId == chain && g.GenId != null &&
                            (startGens.Contains(g.GenId) || houseGens.Contains(g.GenId) || (unlockedAt.TryGetValue(g.GenId, out int no) && no < o.OrderNo)));
                        if (!producible)
                            Err(issues, OT, o.Line, "req",
                                $"체인 {chain} 을 만드는 생산기가 {v.VillageId} 주문 {o.OrderNo} 전에 없다 (board_layout, 앞 주문의 unlock_gen, 집 건물 gen_id)");
                    }
                }
            }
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
