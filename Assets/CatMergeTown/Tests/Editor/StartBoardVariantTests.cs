using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Generators;
using CatMergeTown.Playtest;
using CatMergeTown.Timing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatMergeTown.Tests
{
    /// <summary>
    /// 12-10 실험 (`QA/레퍼런스_가십하버_시작보드비교.md` 개선 1·3·4·5): 가십하버식 시작 보드를 V01 실험판으로 만들어
    /// 지금 시작 보드와 실력별 봇으로 비교한다. 데이터 표는 바꾸지 않고, 봇이 첫 마을에 들어갈 때 보드만 바꿔 끼운다.
    /// 결과표는 Logs/BalanceSim/start_board_variants.md. 측정용이라 [Explicit].
    /// </summary>
    public class StartBoardVariantTests
    {
        private static readonly string[] Drafts = { "V03", "V04", "V05", "V06", "V07", "V08", "V09", "V10" };
        private const int Seeds = 3;
        private GameConfig _config;
        private TimeScaleConfig _time;
        private GameDatabase _db;

        private static string Table(string file) =>
            File.ReadAllText(Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Tables", file));

        private static string Merged(string file)
        {
            string text = Table(file).TrimEnd('\r', '\n');
            foreach (var v in Drafts)
            {
                var path = Path.Combine(Application.dataPath, "CatMergeTown", "Data", "Drafts", v, file);
                if (!File.Exists(path)) continue;
                text += "\n" + string.Join("\n", File.ReadAllLines(path).Skip(1).Where(l => l.Length > 0));
            }
            return text + "\n";
        }

        [SetUp]
        public void SetUp()
        {
            var shipped = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CatMergeTown/Data/GameConfig.asset");
            Assert.IsNotNull(shipped, "GameConfig.asset");
            _config = Object.Instantiate(shipped);
            _time = ScriptableObject.CreateInstance<TimeScaleConfig>();
            _db = GameDatabase.FromCsv(_config, Merged("items.csv"), Merged("generators.csv"), Merged("villages.csv"),
                Merged("orders.csv"), Merged("augments.csv"), Table("start_board.csv"));
            _db.Homes = HomeTable.FromCsv(_db, Merged("homes.csv"));
            _db.NpcOrders = NpcOrderTable.FromCsv(_db, Merged("npc_pool.csv"), Merged("npc_lines.csv"));
            _db.Recipes = RecipeTable.FromCsv(_db, Merged("recipes.csv"));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_time);
        }

        private static ItemRef I(string chain, int tier) => new ItemRef(chain, tier);

        /// <summary>안개 칸 안에 넣을 아이템 — 밀 바구니에서 가까운 칸부터. 앞쪽은 주문 1·2 재료 (밀가루 A2·반죽 A3).</summary>
        private static readonly ItemRef[] FogPool =
        {
            I("A", 2), I("A", 3), I("A", 1), I("A", 2), I("B", 1), I("A", 1),
            I("B", 2), I("A", 3), I("B", 1), I("A", 2), I("A", 1), I("B", 2),
        };

        private static readonly ItemRef[] ExtraPool = { I("A", 1), I("A", 2), I("B", 1), I("A", 1), I("A", 3), I("B", 2) };

        /// <summary>12-10 2차: V01 주문에 안 쓰는 아이템 — V02 주문 체인 사과(C)·실(D) 낮은 단계 (다음 마을 예고).</summary>
        private static readonly ItemRef[] TeaserPool = { I("C", 1), I("D", 1), I("C", 2), I("D", 1), I("C", 1), I("D", 2) };

        private static Vector2Int Anchor(GameDatabase db) => BoardSetup.LayoutCell(db, "wheat_basket") ?? new Vector2Int(0, 3);

        private static int Dist(Vector2Int a, Vector2Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);

        /// <summary>지금 시작 보드의 안개 칸에 아이템을 숨긴다 (빈 안개 → 열면 무언가 나옴).</summary>
        private static BoardModel FogWithItems(GameDatabase db, bool sealedOnReveal, bool fillEmpty, ItemRef[] fogPool = null, ItemRef[] extraPool = null)
        {
            var board = BoardSetup.CreateStartBoard(db);
            var anchor = Anchor(db);
            var fog = db.StartBoard.LockedCells.OrderBy(c => Dist(c, anchor)).ThenBy(c => c.y).ThenBy(c => c.x).ToList();
            for (int i = 0; i < fog.Count; i++)
                board.Hide(fog[i], (fogPool ?? FogPool)[i % (fogPool ?? FogPool).Length], sealedOnReveal);

            if (fillEmpty)
            {
                // 개선 4: 가운데 십자(x=3 또는 y=3)만 비워 두고 나머지 빈칸도 아이템 숨긴 안개 칸으로 (가십하버 "꽉 찬 보드")
                var empties = board.AllCells().Where(c => board.IsEmpty(c) && c.x != 3 && c.y != 3)
                    .OrderBy(c => Dist(c, anchor)).ThenBy(c => c.y).ThenBy(c => c.x).ToList();
                for (int i = 0; i < empties.Count; i++)
                    board.Hide(empties[i], (extraPool ?? ExtraPool)[i % (extraPool ?? ExtraPool).Length], sealedOnReveal);
            }
            return board;
        }

        /// <summary>12-10 가십하버식 초반에서 새로 안개로 덮은 16칸 (예전 링 판에서는 빈칸).</summary>
        private static readonly Vector2Int[] NewFog =
        {
            new Vector2Int(2, 1), new Vector2Int(4, 1), new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2), new Vector2Int(4, 2),
            new Vector2Int(5, 2), new Vector2Int(6, 2), new Vector2Int(0, 4), new Vector2Int(1, 4), new Vector2Int(2, 4), new Vector2Int(4, 4),
            new Vector2Int(5, 4), new Vector2Int(6, 4), new Vector2Int(2, 5), new Vector2Int(4, 5),
        };

        private static BoardModel WithNewFog(GameDatabase db, bool keepFog, bool keepItems, bool assemble)
        {
            var board = BoardSetup.CreateStartBoard(db);
            if (assemble) BoardSetup.AssembleAllPieces(board);
            foreach (var c in NewFog)
            {
                if (!keepItems) board.Unhide(c);
                if (!keepFog && board.IsLocked(c)) board.Unlock(c);
            }
            return board;
        }

        [Test, Explicit("측정용 (12-10 가십하버식 초반 1~3단계, 마을별 시간)")]
        public void Measure_GossipHarborOpening_PerVillage()
        {
            var variants = new (string name, Func<GameDatabase, BoardModel> factory, bool ramp)[]
            {
                ("지금 (꽉 찬 판·조각·칸 1→2→3)", null, true),
                ("새 안개 16칸 속 비움", d => WithNewFog(d, true, false, false), true),
                ("예전에 가까운 판 (새 안개 없음·조립됨·칸 단계 없음)", d => WithNewFog(d, false, false, true), false),
            };
            var skills = new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert };
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# 가십하버식 초반 마을별 시간 (12-10, 시드 {Seeds}개 평균, 분)");
            md.AppendLine();
            md.AppendLine("| 판 | 봇 | 끝냄 | V01 | V02 | V03 | V04 | V05 | V06 | V07 | V08 | V09 | V10 | 합 | V01 끝 빈칸 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            string rampVillage = _config.orderSlotRampVillage;
            foreach (var v in variants)
            foreach (var skill in skills)
            {
                _config.orderSlotRampVillage = v.ramp ? rampVillage : "";
                var runs = Enumerable.Range(1, Seeds).Select(seed =>
                {
                    var st = QaPlaySettings.ForSkill(skill, seed);
                    st.StartBoardFactory = v.factory;
                    return new QaPlaythrough(_db, _time).PlayAllVillages(st);
                }).ToList();
                int full = runs.Count(r => r.AllCompleted && r.Villages.Last().VillageId == "V10");
                var cols = Enumerable.Range(1, 10).Select(i =>
                {
                    string id = $"V{i:00}";
                    var xs = runs.Select(r => r.Villages.FirstOrDefault(x => x.VillageId == id)).Where(x => x != null && x.Completed).ToList();
                    return xs.Count == 0 ? "-" : (xs.Average(x => x.TotalGameSec) / 60d).ToString("0.0");
                });
                double endEmpty = runs.Select(r => r.Villages.First(x => x.VillageId == "V01")).Average(x => (double)x.EndEmptyCells);
                string line = $"| {v.name} | {names[skill]} | {full}/{Seeds} | {string.Join(" | ", cols)} | {runs.Average(r => r.Villages.Sum(x => x.TotalGameSec)) / 60d:0} | {endEmpty:0.0} |";
                md.AppendLine(line);
                TestContext.WriteLine(line);
                foreach (var r in runs)
                    foreach (var x in r.Villages.Where(x => !x.Completed))
                        md.AppendLine($"  - ⚠ {v.name} {names[skill]} {x.VillageId} 막힘: {x.FailReason}");
            }
            _config.orderSlotRampVillage = rampVillage;
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "gossip_harbor_opening.md"), md.ToString());
        }

        /// <summary>
        /// 12-11 남은 작업 4-2 (결정 D2 실험): 생산기 기본 충전량 10 / 16 / 20, 업그레이드를 충전량형(지금)·확률형으로 바꿔
        /// 실력별 10마을 시간·쿨타임 대기·에너지 대기를 비교한다. 결과 Logs/BalanceSim/d2_capacity_upgrade.md.
        /// </summary>
        [Test, Explicit("측정용 (12-11 4-2 충전량·업그레이드 실험)")]
        public void Measure_D2_CapacityAndUpgradeKind()
        {
            var variants = new (string name, int cap, bool prob)[]
            {
                ("지금 (충전 10, 업그레이드 충전+2)", 10, false),
                ("충전 16", 16, false),
                ("충전 20", 20, false),
                ("충전 16 + 확률형 업그레이드", 16, true),
                ("충전 20 + 확률형 업그레이드", 20, true),
            };
            var skills = new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert };
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };
            var original = _db.Generators.ToDictionary(g => g, g => g.Capacity);
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# D2 실험: 생산기 충전량 · 업그레이드 방식 (12-11, 시드 {Seeds}개 평균, 분)");
            md.AppendLine();
            md.AppendLine("확률형 = 레벨이 충전량을 늘리지 않고 2단계 확률만 Lv2 10% · Lv3 20% · Lv4 30% · Lv5 40% (쿨타임 -10%는 그대로).");
            md.AppendLine();
            md.AppendLine("| 판 | 봇 | 끝냄 | V01 | V02 | V03 | V04 | V05 | V06 | V07 | V08 | V09 | V10 | 합 | 쿨타임 대기 합 | 에너지 대기 합 | 탭 합 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            try
            {
                foreach (var v in variants)
                {
                    foreach (var g in _db.Generators) g.Capacity = v.cap;
                    GeneratorLevels.ProbabilityUpgradeForMeasure = v.prob;
                    foreach (var skill in skills)
                    {
                        var runs = Enumerable.Range(1, Seeds).Select(seed => new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(skill, seed))).ToList();
                        int full = runs.Count(r => r.AllCompleted && r.Villages.Last().VillageId == "V10");
                        var cols = Enumerable.Range(1, 10).Select(i =>
                        {
                            string id = $"V{i:00}";
                            var xs = runs.Select(r => r.Villages.FirstOrDefault(x => x.VillageId == id)).Where(x => x != null && x.Completed).ToList();
                            return xs.Count == 0 ? "-" : (xs.Average(x => x.TotalGameSec) / 60d).ToString("0.0");
                        });
                        string line = $"| {v.name} | {names[skill]} | {full}/{Seeds} | {string.Join(" | ", cols)} | " +
                                      $"{runs.Average(r => r.Villages.Sum(x => x.TotalGameSec)) / 60d:0} | " +
                                      $"{runs.Average(r => r.Villages.Sum(x => x.CooldownWaitGameSec)) / 60d:0} | " +
                                      $"{runs.Average(r => r.Villages.Sum(x => x.EnergyWaitGameSec)) / 60d:0} | " +
                                      $"{runs.Average(r => r.Villages.Sum(x => (double)x.SuccessfulTaps)):0} |";
                        md.AppendLine(line);
                        TestContext.WriteLine(line);
                        foreach (var r in runs)
                            foreach (var x in r.Villages.Where(x => !x.Completed))
                                md.AppendLine($"  - ⚠ {v.name} {names[skill]} {x.VillageId} 막힘: {x.FailReason}");
                    }
                }
            }
            finally
            {
                foreach (var kv in original) kv.Key.Capacity = kv.Value;
                GeneratorLevels.ProbabilityUpgradeForMeasure = false;
            }
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "d2_capacity_upgrade.md"), md.ToString());
        }

        /// <summary>12-11: 바깥 테두리 12칸 (V02 예고 사과·실) 을 거미줄로 묶는다 / V01 재료로 바꾼다.</summary>
        private static BoardModel BorderVariant(GameDatabase db, bool bind, bool toV01)
        {
            var start = db.StartBoard;
            var border = start.FogItems.Where(f => !f.Item.ChainId.StartsWith("$") && (f.Item.ChainId == "C" || f.Item.ChainId == "D")).ToList();
            var added = new List<Vector2Int>();
            var swapped = new List<(int idx, LockKey old)>();
            if (bind)
                foreach (var f in border) { var c = new Vector2Int(f.X, f.Y); if (start.FogBound.Add(c)) added.Add(c); }
            if (toV01)
            {
                var pool = new[] { I("A", 1), I("B", 1), I("A", 2), I("A", 1), I("B", 2), I("A", 1) };
                for (int i = 0, k = 0; i < start.FogItems.Count; i++)
                {
                    var f = start.FogItems[i];
                    if (!border.Contains(f)) continue;
                    swapped.Add((i, f));
                    start.FogItems[i] = new LockKey(f.X, f.Y, pool[k++ % pool.Length]);
                }
            }
            try { return BoardSetup.CreateStartBoard(db); }
            finally
            {
                foreach (var c in added) start.FogBound.Remove(c);
                foreach (var (idx, old) in swapped) start.FogItems[idx] = old;
            }
        }

        [Test, Explicit("측정용 (12-11 테두리 12칸 거미줄로 묶기 vs 지금 vs V01 재료)")]
        public void Measure_BorderTeaserBound()
        {
            var variants = new (string name, Func<GameDatabase, BoardModel> f)[]
            {
                ("지금 (풀린 사과·실)", null),
                ("테두리 거미줄로 묶기", d => BorderVariant(d, true, false)),
                ("테두리 V01 재료로", d => BorderVariant(d, false, true)),
            };
            var skills = new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert };
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };
            const int seeds = 5;
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# 테두리 예고 12칸 실험 (12-11, 시드 {seeds}개 평균, 플레이 분 = 에너지 대기 제외)");
            md.AppendLine();
            md.AppendLine("| 판 | 봇 | 끝냄 | V01 분 | V01 첫 납품 분 | V01 끝 빈칸 | V01 최소 빈칸 | V01 버림+억지머지 | V01 끝 잠긴 칸 | V02 입장 사과·실 | V02 분 | V02 입장 빈칸 | V02 버림+억지머지 | 묶임 푼 수(V01·V02) | V03 분 | 10마을 분 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var v in variants)
            {
                var b0 = v.f != null ? v.f(_db) : BoardSetup.CreateStartBoard(_db);
                TestContext.WriteLine($"{v.name}: 시작 빈칸 {b0.EmptyCount}, 잠긴 칸 {b0.LockedCount}, 숨김 {b0.HiddenCount}, 묶임 {b0.SealedCells().Count()}");
                foreach (var skill in skills)
                {
                    var runs = Enumerable.Range(1, seeds).Select(seed =>
                    {
                        var st = QaPlaySettings.ForSkill(skill, seed);
                        st.StartBoardFactory = v.f;
                        return new QaPlaythrough(_db, _time).PlayAllVillages(st);
                    }).ToList();
                    QaVillageResult X(QaCampaignResult r, string id) => r.Villages.FirstOrDefault(x => x.VillageId == id);
                    string Avg(string id, Func<QaVillageResult, double> sel, string fmt = "0.0")
                    {
                        var xs = runs.Select(r => X(r, id)).Where(x => x != null).ToList();
                        return xs.Count == 0 ? "-" : xs.Average(sel).ToString(fmt);
                    }
                    double Play(QaVillageResult x) => (x.TotalGameSec - x.EnergyWaitGameSec) / 60d;
                    int full = runs.Count(r => r.AllCompleted && r.Villages.Last().VillageId == "V10");
                    string line = $"| {v.name} | {names[skill]} | {full}/{seeds} | {Avg("V01", Play)} | {Avg("V01", x => x.FirstDeliveryGameSec / 60d)} | {Avg("V01", x => x.EndEmptyCells)} | {Avg("V01", x => x.MinEmptyCells)} | {Avg("V01", x => x.Discarded + x.FreedByMerge)} | {Avg("V01", x => x.EndLockedCells)} | {Avg("V02", x => (x.StartItemsByChain.TryGetValue("C", out int c) ? c : 0) + (x.StartItemsByChain.TryGetValue("D", out int d) ? d : 0))} | {Avg("V02", Play)} | {Avg("V02", x => x.StartEmptyCells)} | {Avg("V02", x => x.Discarded + x.FreedByMerge)} | {Avg("V01", x => x.SealedOpened)}·{Avg("V02", x => x.SealedOpened)} | {Avg("V03", Play)} | {runs.Average(r => r.Villages.Sum(Play)):0} |";
                    md.AppendLine(line);
                    TestContext.WriteLine(line);
                    foreach (var r in runs)
                        foreach (var x in r.Villages.Where(x => !x.Completed))
                            md.AppendLine($"  - ⚠ {v.name} {names[skill]} {x.VillageId} 막힘: {x.FailReason}");
                }
            }
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "border_teaser_bound.md"), md.ToString());
        }

        [Test, Explicit("측정용 (12-11 마을마다 보드에 남은 아이템 vs 그 마을 주문 체인)")]
        public void Measure_LeftoverItems_PerVillage()
        {
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# 마을 입장 때 보드에 있는 아이템 (12-11, 보통 봇 시드 {Seeds}개 평균)");
            md.AppendLine();
            md.AppendLine("| 마을 | 이 마을 주문 체인 | 입장 빈칸 | 입장 아이템 | 그중 주문에 안 쓰는 체인 | 안 쓰는 체인별 |");
            md.AppendLine("|---|---|---|---|---|---|");
            var runs = Enumerable.Range(1, Seeds).Select(seed => new QaPlaythrough(_db, _time).PlayAllVillages(QaPlaySettings.ForSkill(QaSkill.Normal, seed))).ToList();
            foreach (var vid in runs[0].Villages.Select(v => v.VillageId))
            {
                var used = new HashSet<string>(_db.GetOrders(vid).SelectMany(o => o.Req.Select(r => r.Item.ChainId)));
                if (_db.NpcOrders != null)
                    foreach (var r in _db.NpcOrders.Pool.Where(p => p.VillageId == vid || p.GuestIn.Contains(vid))) foreach (var c in r.Likes) used.Add(c); // 주민 + 손님
                var vs = runs.Select(r => r.Villages.FirstOrDefault(x => x.VillageId == vid)).Where(x => x != null).ToList();
                var chains = vs.SelectMany(x => x.StartItemsByChain.Keys).Distinct().OrderBy(c => c).ToList();
                double total = vs.Average(x => x.StartItemsByChain.Values.Sum());
                var unused = chains.Where(c => !used.Contains(c)).ToList();
                double unusedSum = vs.Average(x => x.StartItemsByChain.Where(kv => !used.Contains(kv.Key)).Sum(kv => kv.Value));
                string per = string.Join(" ", unused.Select(c => $"{c}:{vs.Average(x => x.StartItemsByChain.TryGetValue(c, out int n) ? n : 0):0.#}"));
                string line = $"| {vid} | {string.Join(",", used.OrderBy(c => c))} | {vs.Average(x => x.StartEmptyCells):0.#} | {total:0.#} | {unusedSum:0.#} | {per} |";
                md.AppendLine(line);
                TestContext.WriteLine(line);
            }
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "leftover_items.md"), md.ToString());
        }

        private sealed class Variant
        {
            public string Name;
            public string Desc;
            public Func<GameDatabase, BoardModel> Factory;
        }

        [Test, Explicit("측정용 (12-10 가십하버식 시작 보드 실험)")]
        public void Measure_StartBoardVariants_V01()
        {
            var variants = new[]
            {
                new Variant { Name = "A 지금", Desc = "start_board.csv 그대로 (12-10부터 안개 12칸에 사과·실 = E 판)", Factory = null },
                new Variant { Name = "E 안개 속 예고", Desc = "안개 12칸 안에 V01 주문에 안 쓰는 사과·실 (V02 주문 체인 C·D 1~2단계)", Factory = d => FogWithItems(d, false, false, TeaserPool) },
                new Variant { Name = "F 꽉 찬 보드 + 예고", Desc = "E + 가운데 십자 밖 빈칸도 사과·실 숨긴 안개 칸으로", Factory = d => FogWithItems(d, false, true, TeaserPool, TeaserPool) },
            };
            var skills = new[] { QaSkill.Beginner, QaSkill.Normal, QaSkill.Expert };
            var names = new Dictionary<QaSkill, string> { { QaSkill.Beginner, "초보" }, { QaSkill.Normal, "보통" }, { QaSkill.Expert, "고수" } };

            var md = new System.Text.StringBuilder();
            md.AppendLine("# 가십하버식 시작 보드 실험 2차 (12-10, 주문 재료가 아닌 아이템)");
            md.AppendLine();
            md.AppendLine($"데이터 표는 그대로, 봇이 첫 마을에 들어갈 때 시작 보드만 바꿔 끼웠다. 증강·광고 없음, 생산기 업그레이드 있음, 시드 {Seeds}개 평균, 끝까지 앉아 기다림(접속 세션 없음). 실제 표 + Drafts V03~V10.");
            md.AppendLine();
            md.AppendLine("| 판 | 설명 | 시작 빈칸 | 시작 잠긴 칸 | 숨긴 아이템 |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (var v in variants)
            {
                var b = v.Factory != null ? v.Factory(_db) : BoardSetup.CreateStartBoard(_db);
                md.AppendLine($"| {v.Name} | {v.Desc} | {b.EmptyCount} | {b.LockedCount} | {b.HiddenCount} |");
            }
            md.AppendLine();
            md.AppendLine("| 판 | 봇 | 끝낸 시드 | V01 시간(분) | V01 첫 납품(분) | 첫 납품까지 탭 | V01 탭 | V01 끝 빈칸 | V01 끝 잠긴 칸 | V02 시간(분) | 10마을 합(분) |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");

            foreach (var v in variants)
            foreach (var skill in skills)
            {
                var runs = Enumerable.Range(1, Seeds).Select(seed =>
                {
                    var s = QaPlaySettings.ForSkill(skill, seed);
                    s.StartBoardFactory = v.Factory;
                    return new QaPlaythrough(_db, _time).PlayAllVillages(s);
                }).ToList();
                var v01 = runs.Select(r => r.Villages.First(x => x.VillageId == "V01")).ToList();
                var v02 = runs.Select(r => r.Villages.FirstOrDefault(x => x.VillageId == "V02")).Where(x => x != null).ToList();
                int full = runs.Count(r => r.AllCompleted && r.Villages.Last().VillageId == "V10");
                string line = $"| {v.Name} | {names[skill]} | {full}/{Seeds} | {v01.Average(x => x.TotalGameSec) / 60d:0.0} | " +
                              $"{v01.Where(x => x.FirstDeliveryGameSec >= 0).DefaultIfEmpty().Average(x => x == null ? 0 : x.FirstDeliveryGameSec) / 60d:0.00} | " +
                              $"{v01.Average(x => (double)x.FirstDeliveryTaps):0.0} | {v01.Average(x => (double)x.SuccessfulTaps):0} | " +
                              $"{v01.Average(x => (double)x.EndEmptyCells):0.0} | {v01.Average(x => (double)x.EndLockedCells):0.0} | " +
                              $"{(v02.Count > 0 ? v02.Average(x => x.TotalGameSec) / 60d : 0):0.0} | {runs.Average(r => r.Villages.Sum(x => x.TotalGameSec)) / 60d:0} |";
                md.AppendLine(line);
                TestContext.WriteLine(line);
                foreach (var r in runs)
                    foreach (var x in r.Villages.Where(x => !x.Completed))
                    {
                        md.AppendLine($"  - ⚠ {v.Name} {names[skill]} {x.VillageId} 막힘: {x.FailReason}");
                        TestContext.WriteLine($"  막힘 {v.Name} {names[skill]} {x.VillageId}: {x.FailReason}");
                    }
            }

            string dir = Path.Combine(Application.dataPath, "..", "Logs", "BalanceSim");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "start_board_variants_2.md"), md.ToString());
        }
    }
}
