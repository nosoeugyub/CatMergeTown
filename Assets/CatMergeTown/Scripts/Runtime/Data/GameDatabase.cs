using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>
    /// 데이터 테이블 5종(items·generators·villages·orders·augments, 메커닉 §4)을 읽어 둔 결과.
    /// 형식 오류(숫자 아님, 필수 열 없음 등)는 LoadIssues 에 줄 번호와 함께 쌓인다.
    /// 참조 ID 누락·중복은 DataValidator.Validate 로 검사한다.
    /// </summary>
    public sealed class GameDatabase
    {
        public const string ItemsTable = "items.csv";
        public const string GeneratorsTable = "generators.csv";
        public const string VillagesTable = "villages.csv";
        public const string OrdersTable = "orders.csv";
        public const string AugmentsTable = "augments.csv";
        public const string StartBoardTable = "start_board.csv";

        // 메커닉 §4 열 정의 (필수). 그 밖의 열(name, desc 등)은 있으면 읽는다.
        public static readonly string[] ItemColumns = { "chain_id", "tier", "name", "sprite" };
        public static readonly string[] GeneratorColumns = { "gen_id", "chain_id", "capacity", "cooldown_sec" };
        public static readonly string[] VillageColumns = { "village_id", "augment_thresholds" };
        public static readonly string[] StartBoardColumns = { "board_layout", "start_items" };
        public static readonly string[] OrderColumns = { "village_id", "order_no", "npc_id", "req", "gold", "energy", "unlock_gen" };
        public static readonly string[] AugmentColumns = { "aug_id", "pool", "effect_type", "target", "value", "cap_group", "valid_orders" };

        public GameConfig Config { get; }

        public readonly List<ItemRow> Items = new List<ItemRow>();
        public readonly List<GeneratorRow> Generators = new List<GeneratorRow>();
        public readonly List<VillageRow> Villages = new List<VillageRow>();
        public readonly List<OrderRow> Orders = new List<OrderRow>();
        public readonly List<AugmentRow> Augments = new List<AugmentRow>();

        /// <summary>게임 처음 시작 보드 (12-06 start_board.csv). 표가 없으면 빈 보드.</summary>
        public StartBoardRow StartBoard { get; private set; } = new StartBoardRow();

        public readonly List<DataIssue> LoadIssues = new List<DataIssue>();

        /// <summary>
        /// 아이템·생산기 아이콘 찾기 (items.csv / generators.csv sprite 칸 → Sprite). Load(source) 가 source.icons 로 만든다.
        /// FromCsv 로만 만든 DB 는 null (화면은 이름 글자로 표시).
        /// </summary>
        public IconService Icons { get; set; }

        /// <summary>레벨 부가 테이블 (미션·버블·소멸형 생산기, 12-03). 데이터 소스에 없으면 null.</summary>
        public LevelExtras Extras { get; set; }

        /// <summary>랜덤 주문 주민 풀·대사 (npc_pool.csv·npc_lines.csv, 12-06). 없으면 null = 납품한 이야기 주문을 다시 연다.</summary>
        public NpcOrderTable NpcOrders { get; set; }

        /// <summary>섬 홈 복구 과제 표 (homes.csv, 12-04). 데이터 소스에 없으면 null (주민·생산기 제한 없음).</summary>
        public HomeTable Homes { get; set; }

        /// <summary>이종머지 레시피 (recipes.csv, 12-09 마을 8부터). 없으면 null = 이종머지 없음.</summary>
        public RecipeTable Recipes { get; set; }

        /// <summary>기능 해금 표 (features.csv, 12-10 3-2). null 이면 모든 기능이 처음부터 열림.</summary>
        public FeatureTable Features { get; set; }

        /// <summary>
        /// 이 아이템을 만들려면 돌려야 하는 생산기 체인 (12-09). 보통은 아이템 체인 하나,
        /// 특제품(체인 R)은 레시피 두 재료의 체인. 레시피가 없는 특제품은 빈 목록.
        /// </summary>
        public List<string> ProducerChains(ItemRef item)
        {
            if (!RecipeTable.IsSpecial(item)) return new List<string> { item.ChainId };
            var r = Recipes?.FindByOutput(item);
            return r == null ? new List<string>() : new List<string> { r.InA.ChainId, r.InB.ChainId };
        }

        // 중복 ID 는 첫 행을 쓴다 (중복 자체는 DataValidator 가 보고).
        private readonly Dictionary<ItemRef, ItemRow> _items = new Dictionary<ItemRef, ItemRow>();
        private readonly Dictionary<string, GeneratorRow> _generators = new Dictionary<string, GeneratorRow>(StringComparer.Ordinal);
        private readonly Dictionary<string, VillageRow> _villages = new Dictionary<string, VillageRow>(StringComparer.Ordinal);
        private readonly Dictionary<string, AugmentRow> _augments = new Dictionary<string, AugmentRow>(StringComparer.Ordinal);

        private GameDatabase(GameConfig config)
        {
            Config = config;
        }

        // ───────── 로드 ─────────

        public static GameDatabase Load(GameDataSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var db = FromCsv(source.config,
                source.items != null ? source.items.text : null,
                source.generators != null ? source.generators.text : null,
                source.villages != null ? source.villages.text : null,
                source.orders != null ? source.orders.text : null,
                source.augments != null ? source.augments.text : null,
                source.startBoard != null ? source.startBoard.text : null);
            if (source.config == null)
                db.LoadIssues.Add(new DataIssue(IssueSeverity.Error, "GameDataSource", 0, "config", "GameConfig 가 연결되지 않았다"));
            db.Icons = new IconService(db, source.icons);
            // 12-06 4단계: 랜덤 주문 주민 풀 (집 주민 검증보다 먼저 — 풀에만 있는 주민도 집을 가질 수 있다)
            if (source.npcPool != null)
            {
                db.NpcOrders = NpcOrderTable.FromCsv(db, source.npcPool.text, source.npcLines != null ? source.npcLines.text : null);
                foreach (var issue in db.NpcOrders.Issues) Debug.LogWarning($"[CatMergeTown] 랜덤 주문 주민 표: {issue}");
            }
            if (source.recipes != null)
            {
                db.Recipes = RecipeTable.FromCsv(db, source.recipes.text);
                foreach (var issue in db.Recipes.Issues) Debug.LogWarning($"[CatMergeTown] 이종머지 레시피 표: {issue}");
            }
            if (source.homes != null)
            {
                db.Homes = HomeTable.FromCsv(db, source.homes.text);
                foreach (var issue in db.Homes.Issues) Debug.LogWarning($"[CatMergeTown] 섬 홈 과제 표: {issue}");
            }
            if (source.missions != null || source.bubbles != null || source.tempGenerators != null)
            {
                db.Extras = LevelExtras.FromCsv(db, source.missions != null ? source.missions.text : null,
                    source.bubbles != null ? source.bubbles.text : null,
                    source.tempGenerators != null ? source.tempGenerators.text : null);
                foreach (var issue in db.Extras.Issues) Debug.LogWarning($"[CatMergeTown] 레벨 부가 테이블: {issue}");
            }
            if (source.features != null)
            {
                db.Features = FeatureTable.FromCsv(source.features.text);
                foreach (var issue in db.Features.Issues) Debug.LogWarning($"[CatMergeTown] 기능 해금 표: {issue}");
            }
            if (db.Extras != null) db.Extras.Features = db.Features; // 열리기 전 마을의 미션·버블·소멸형 생산기는 끈다
            return db;
        }

        public static GameDatabase FromCsv(GameConfig config, string itemsCsv, string generatorsCsv,
            string villagesCsv, string ordersCsv, string augmentsCsv, string startBoardCsv = null)
        {
            var db = new GameDatabase(config);
            db.LoadItems(Open(db, ItemsTable, itemsCsv, ItemColumns));
            db.LoadGenerators(Open(db, GeneratorsTable, generatorsCsv, GeneratorColumns));
            db.LoadVillages(Open(db, VillagesTable, villagesCsv, VillageColumns));
            db.LoadOrders(Open(db, OrdersTable, ordersCsv, OrderColumns));
            db.LoadAugments(Open(db, AugmentsTable, augmentsCsv, AugmentColumns));
            if (startBoardCsv != null) db.LoadStartBoard(Open(db, StartBoardTable, startBoardCsv, StartBoardColumns));
            db.BuildLookups();
            return db;
        }

        /// <summary>CSV 를 읽고 필수 열을 확인한다. 필수 열이 없으면 그 테이블은 건너뛴다(null).</summary>
        private static CsvTable Open(GameDatabase db, string name, string text, string[] required)
        {
            if (text == null)
            {
                db.LoadIssues.Add(new DataIssue(IssueSeverity.Error, name, 0, null, "테이블 파일이 없다"));
                return null;
            }
            var table = CsvTable.Parse(name, text);
            var missing = required.Where(c => !table.HasColumn(c)).ToArray();
            if (missing.Length > 0)
            {
                db.LoadIssues.Add(new DataIssue(IssueSeverity.Error, name, table.HeaderLine, null,
                    "필수 열이 없다: " + string.Join(", ", missing)));
                return null;
            }
            return table;
        }

        private void LoadItems(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                Items.Add(new ItemRow
                {
                    Line = r.Line,
                    ChainId = r.Get("chain_id"),
                    Tier = ReadInt(t, r, "tier", required: true),
                    Name = r.Get("name"),
                    Sprite = r.Get("sprite"),
                });
            }
        }

        private void LoadGenerators(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                Generators.Add(new GeneratorRow
                {
                    Line = r.Line,
                    GenId = r.Get("gen_id"),
                    ChainId = r.Get("chain_id"),
                    Name = r.Get("name"),
                    Sprite = r.Get("sprite"),
                    Capacity =ReadOptionalInt(t, r, "capacity"),
                    CooldownSec = ReadOptionalInt(t, r, "cooldown_sec"),
                });
            }
        }

        private void LoadVillages(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                var v = new VillageRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id"),
                    Name = r.Get("name"),
                    StageGold = ReadInt(t, r, "stage_gold", required: false),
                    StageEnergy = ReadInt(t, r, "stage_energy", required: false),
                };
                foreach (var token in SplitList(r.Get("cell_colors")))
                {
                    if (ColorUtility.TryParseHtmlString(token, out _)) v.CellColors.Add(token);
                    else AddFormatIssue(t, r, "cell_colors", $"'{token}' 는 #RRGGBB 색이 아니다");
                }
                if (v.CellColors.Count == 1) AddFormatIssue(t, r, "cell_colors", "칸 색은 2개 (#RRGGBB;#RRGGBB)");
                string fx = r.Get("unlock_fx")?.Trim();
                if (!string.IsNullOrEmpty(fx))
                {
                    if (fx == VillageRow.UnlockFxDust || fx == VillageRow.UnlockFxLeaves) v.UnlockFx = fx;
                    else AddFormatIssue(t, r, "unlock_fx", $"'{fx}' 는 dust 또는 leaves 가 아니다");
                }
                string tiers = r.Get("random_tiers")?.Trim();
                if (!string.IsNullOrEmpty(tiers))
                {
                    var parts = tiers.Split('-');
                    if (parts.Length == 2 && int.TryParse(parts[0], out int lo) && int.TryParse(parts[1], out int hi) && lo >= 1 && hi >= lo)
                    {
                        v.RandomTierMin = lo;
                        v.RandomTierMax = hi;
                    }
                    else AddFormatIssue(t, r, "random_tiers", $"'{tiers}' 는 최소-최대 단계(예: 2-4) 형식이 아니다");
                }
                foreach (var token in SplitList(r.Get("board_gens")))
                    if (!v.BoardGens.Contains(token)) v.BoardGens.Add(token); // 생산기 존재 확인은 BuildLookups
                foreach (var token in SplitList(r.Get("thick_fog")))
                {
                    var xy = token.Split(',');
                    if (xy.Length == 2 && int.TryParse(xy[0].Trim(), out int fogX) && int.TryParse(xy[1].Trim(), out int fogY))
                        v.ThickFog.Add(new Vector2Int(fogX, fogY));
                    else AddFormatIssue(t, r, "thick_fog", $"'{token}' 는 x,y 형식이 아니다");
                }
                foreach (var token in SplitList(r.Get("preview_fog")))
                {
                    if (LockKey.TryParse(token, out var pk)) v.PreviewFog.Add(pk);
                    else AddFormatIssue(t, r, "preview_fog", $"'{token}' 는 x,y=체인:단계 형식이 아니다");
                }
                foreach (var token in SplitList(r.Get("seal_keys")))
                {
                    if (LockKey.TryParse(token, out var sk)) v.SealKeys.Add(sk);
                    else AddFormatIssue(t, r, "seal_keys", $"'{token}' 는 x,y=체인:단계 형식이 아니다");
                }
                foreach (var token in SplitList(r.Get("augment_thresholds")))
                {
                    if (AugmentThreshold.TryParse(token, out var th)) v.AugmentThresholds.Add(th);
                    else AddFormatIssue(t, r, "augment_thresholds", $"'{token}' 는 after_order:n / special:n 형식이 아니다");
                }
                Villages.Add(v);
            }
        }

        /// <summary>처음 시작 보드 (12-06). 첫 행만 쓴다.</summary>
        private void LoadStartBoard(CsvTable t)
        {
            if (t == null || t.Rows.Count == 0) return;
            var r = t.Rows[0];
            var b = new StartBoardRow { Line = r.Line };
            foreach (var token in SplitList(r.Get("board_layout")))
            {
                if (TryParsePlacement(token, out var p)) b.BoardLayout.Add(p);
                else AddFormatIssue(t, r, "board_layout", $"'{token}' 는 gen_id 또는 gen_id@x,y 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("locked_gen_layout")))
            {
                if (TryParsePlacement(token, out var p) && p.HasPosition) b.LockedGenLayout.Add(p);
                else AddFormatIssue(t, r, "locked_gen_layout", $"'{token}' 는 gen_id@x,y 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("gen_spots")))
            {
                if (TryParsePlacement(token, out var p) && p.HasPosition) b.GenSpots.Add(p);
                else AddFormatIssue(t, r, "gen_spots", $"'{token}' 는 gen_id@x,y 형식이 아니다");
            }
            b.StartItems = ReadItemCounts(t, r, "start_items");
            foreach (var token in SplitList(r.Get("gen_pieces")))
            {
                if (TryParsePlacement(token, out var p) && p.HasPosition) b.GenPieces.Add(p);
                else AddFormatIssue(t, r, "gen_pieces", $"'{token}' 는 gen_id@x,y 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("lock_keys")))
            {
                if (LockKey.TryParse(token, out var k)) b.LockKeys.Add(k);
                else AddFormatIssue(t, r, "lock_keys", $"'{token}' 는 x,y=체인:단계 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("zone_items"))) // 12-11 5-5
            {
                if (LockKey.TryParse(token, out var zk)) b.ZoneItems.Add(zk);
                else AddFormatIssue(t, r, "zone_items", $"'{token}' 는 x,y=체인:단계 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("fog_items")))
            {
                string fogToken = token;
                bool bound = false;
                int eqAt = fogToken.IndexOf('=');
                if (eqAt > 0 && fogToken.Substring(eqAt + 1).TrimStart().StartsWith("c#", StringComparison.Ordinal))
                {
                    bound = true; // 12-10: 묶인 채 나온다
                    fogToken = fogToken.Substring(0, eqAt + 1) + fogToken.Substring(eqAt + 1).TrimStart().Substring(2);
                }
                if (LockKey.TryParse(fogToken, out var k))
                {
                    b.FogItems.Add(k);
                    if (bound) b.FogBound.Add(new Vector2Int(k.X, k.Y));
                }
                else AddFormatIssue(t, r, "fog_items", $"'{token}' 는 x,y=체인:단계 (묶임은 x,y=c#체인:단계) 형식이 아니다");
            }
            foreach (var token in SplitList(r.Get("locked_cells")))
            {
                var xy = token.Split(',');
                if (xy.Length == 2 && int.TryParse(xy[0].Trim(), out int lx) && int.TryParse(xy[1].Trim(), out int ly))
                    b.LockedCells.Add(new Vector2Int(lx, ly));
                else AddFormatIssue(t, r, "locked_cells", $"'{token}' 는 x,y 형식이 아니다");
            }
            // 12-10 구역 잠금: "Z1=0,0;1,0;0,1|Z2=5,0;6,0;6,1"
            foreach (var part in (r.Get("zone_cells") ?? "").Split('|'))
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                int eq = part.IndexOf('=');
                string id = eq > 0 ? part.Substring(0, eq).Trim() : "";
                if (id.Length == 0) { AddFormatIssue(t, r, "zone_cells", $"'{part}' 는 구역ID=x,y;x,y 형식이 아니다"); continue; }
                var zone = new BoardZone { Id = id };
                foreach (var token in part.Substring(eq + 1).Split(';'))
                {
                    if (string.IsNullOrWhiteSpace(token)) continue;
                    var xy = token.Split(',');
                    if (xy.Length == 2 && int.TryParse(xy[0].Trim(), out int zx) && int.TryParse(xy[1].Trim(), out int zy))
                        zone.Cells.Add(new Vector2Int(zx, zy));
                    else AddFormatIssue(t, r, "zone_cells", $"구역 {id} 의 '{token}' 는 x,y 형식이 아니다");
                }
                if (b.GetZone(id) != null) AddFormatIssue(t, r, "zone_cells", $"구역 ID '{id}' 가 두 번 나온다");
                else if (zone.Cells.Count == 0) AddFormatIssue(t, r, "zone_cells", $"구역 {id} 에 칸이 없다");
                else b.Zones.Add(zone);
            }
            StartBoard = b;
        }

        private void LoadOrders(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                Orders.Add(new OrderRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id"),
                    OrderNo = ReadInt(t, r, "order_no", required: true),
                    NpcId = r.Get("npc_id"),
                    Req = ReadItemCounts(t, r, "req"),
                    Gold = ReadInt(t, r, "gold", required: false),
                    Energy = ReadInt(t, r, "energy", required: false),
                    UnlockGen = r.Get("unlock_gen"),
                });
            }
        }

        private void LoadAugments(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                var a = new AugmentRow
                {
                    Line = r.Line,
                    AugId = r.Get("aug_id"),
                    Pool = r.Get("pool"),
                    EffectType = r.Get("effect_type"),
                    Target = r.Get("target"),
                    Value = ReadFloat(t, r, "value"),
                    CapGroup = r.Get("cap_group"),
                    Name = r.Get("name"),
                    Desc = r.Get("desc"),
                    RequiresGen = r.Get("requires_gen"),
                };

                string valid = r.Get("valid_orders");
                if (valid == AugmentRow.Wildcard) a.AllOrdersValid = true;
                else
                {
                    foreach (var token in SplitList(valid))
                    {
                        if (!TryParseOrderRange(token, a.ValidOrders))
                            AddFormatIssue(t, r, "valid_orders", $"'{token}' 는 주문 번호(4), 범위(1-6), 전부(*) 형식이 아니다");
                    }
                }
                Augments.Add(a);
            }
        }

        private void BuildLookups()
        {
            foreach (var i in Items)
                if (!_items.ContainsKey(i.Ref)) _items.Add(i.Ref, i);
            foreach (var g in Generators)
                if (!string.IsNullOrEmpty(g.GenId) && !_generators.ContainsKey(g.GenId)) _generators.Add(g.GenId, g);
            foreach (var v in Villages)
                if (!string.IsNullOrEmpty(v.VillageId) && !_villages.ContainsKey(v.VillageId)) _villages.Add(v.VillageId, v);
            // 12-08 A안: board_gens 에 없는 생산기를 적으면 오류로 알리고 목록에서 뺀다
            foreach (var v in Villages)
                for (int k = v.BoardGens.Count - 1; k >= 0; k--)
                {
                    if (_generators.ContainsKey(v.BoardGens[k])) continue;
                    LoadIssues.Add(new DataIssue(IssueSeverity.Error, VillagesTable, v.Line, "board_gens", $"생산기 '{v.BoardGens[k]}' 가 generators.csv 에 없다"));
                    v.BoardGens.RemoveAt(k);
                }
            foreach (var a in Augments)
                if (!string.IsNullOrEmpty(a.AugId) && !_augments.ContainsKey(a.AugId)) _augments.Add(a.AugId, a);
        }

        // ───────── 조회 ─────────

        public bool TryGetItem(ItemRef item, out ItemRow row) => _items.TryGetValue(item, out row);
        public bool HasItem(ItemRef item) => _items.ContainsKey(item);
        public bool HasChain(string chainId) => Items.Any(i => i.ChainId == chainId);

        /// <summary>체인의 최고 단계 (없으면 0). 최고 단계는 머지할 수 없다 (M2).</summary>
        public int GetMaxTier(string chainId)
        {
            int max = 0;
            foreach (var i in Items)
                if (i.ChainId == chainId && i.Tier > max) max = i.Tier;
            return max;
        }

        public GeneratorRow GetGenerator(string genId) =>
            genId != null && _generators.TryGetValue(genId, out var g) ? g : null;

        public VillageRow GetVillage(string villageId) =>
            villageId != null && _villages.TryGetValue(villageId, out var v) ? v : null;

        public AugmentRow GetAugment(string augId) =>
            augId != null && _augments.TryGetValue(augId, out var a) ? a : null;

        /// <summary>마을의 주문을 order_no 순으로.</summary>
        public List<OrderRow> GetOrders(string villageId) =>
            Orders.Where(o => o.VillageId == villageId).OrderBy(o => o.OrderNo).ToList();

        public OrderRow GetOrder(string villageId, int orderNo) =>
            Orders.FirstOrDefault(o => o.VillageId == villageId && o.OrderNo == orderNo);

        /// <summary>마을 전용 풀.</summary>
        public List<AugmentRow> GetVillageAugments(string villageId) =>
            Augments.Where(a => a.Pool == villageId).ToList();

        /// <summary>대체 풀.</summary>
        public List<AugmentRow> GetFallbackAugments() =>
            Augments.Where(a => a.IsFallback).ToList();

        /// <summary>생산기 생산량. CSV 칸이 비었으면 GameConfig.genCapacity (설정을 매번 읽는다).</summary>
        public int GetCapacity(GeneratorRow gen) =>
            gen.Capacity ?? (Config != null ? Config.genCapacity : 0);

        /// <summary>생산기 쿨타임(초). CSV 칸이 비었으면 GameConfig.genCooldownSec.</summary>
        public int GetCooldownSec(GeneratorRow gen) =>
            gen.CooldownSec ?? (Config != null ? Config.genCooldownSec : 0);

        // ───────── 레벨 계산 (메커닉 §3 공식) ─────────

        /// <summary>필요 생산 횟수 = 2^(단계-1) × 수량 (증강·확률 없음, M2).</summary>
        public static int RequiredProductions(ItemCount ic) =>
            ic.Item.Tier < 1 ? 0 : (1 << (ic.Item.Tier - 1)) * ic.Count;

        /// <summary>주문 1개의 필요 생산 횟수 (요구 아이템 합).</summary>
        public static int RequiredProductions(OrderRow order) =>
            order == null ? 0 : order.Req.Sum(ic => RequiredProductions(ic));

        /// <summary>마을 총 생산 횟수 = Σ 필수 주문의 필요 생산 횟수.</summary>
        public int GetVillageProductions(string villageId) =>
            GetOrders(villageId).Sum(o => RequiredProductions(o));

        /// <summary>이 마을에서 생산기를 해금하는 주문 (없으면 null = 시작 배치이거나 해금 안 됨).</summary>
        public OrderRow GetUnlockOrder(string villageId, string genId) =>
            GetOrders(villageId).FirstOrDefault(o => o.UnlockGen == genId);

        /// <summary>현재 보드 크기 (GameConfig 에서 매번 읽는다).</summary>
        public Vector2Int BoardSize => Config != null ? Config.BoardSize : Vector2Int.zero;

        // ───────── 파싱 도우미 ─────────

        public static IEnumerable<string> SplitList(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) yield break;
            foreach (var part in text.Split(';'))
            {
                var s = part.Trim();
                if (s.Length > 0) yield return s;
            }
        }

        private static bool TryParsePlacement(string token, out GeneratorPlacement p)
        {
            p = default;
            int at = token.IndexOf('@');
            if (at < 0)
            {
                p.GenId = token;
                return true;
            }
            p.GenId = token.Substring(0, at).Trim();
            var xy = token.Substring(at + 1).Split(',');
            if (p.GenId.Length == 0 || xy.Length != 2) return false;
            if (!int.TryParse(xy[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out p.X)) return false;
            if (!int.TryParse(xy[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out p.Y)) return false;
            p.HasPosition = true;
            return true;
        }

        private static bool TryParseOrderRange(string token, List<int> into)
        {
            int dash = token.IndexOf('-');
            if (dash < 0)
            {
                if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return false;
                into.Add(n);
                return true;
            }
            if (!int.TryParse(token.Substring(0, dash).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int from)) return false;
            if (!int.TryParse(token.Substring(dash + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int to)) return false;
            if (to < from) return false;
            for (int i = from; i <= to; i++) into.Add(i);
            return true;
        }

        private List<ItemCount> ReadItemCounts(CsvTable t, CsvRow r, string column)
        {
            var list = new List<ItemCount>();
            foreach (var token in SplitList(r.Get(column)))
            {
                if (ItemCount.TryParse(token, out var ic)) list.Add(ic);
                else AddFormatIssue(t, r, column, $"'{token}' 는 체인:단계x수량 형식(예: A:2x1)이 아니다");
            }
            return list;
        }

        private int ReadInt(CsvTable t, CsvRow r, string column, bool required)
        {
            string s = r.Get(column);
            if (s.Length == 0)
            {
                if (required) AddFormatIssue(t, r, column, "값이 비어 있다");
                return 0;
            }
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            AddFormatIssue(t, r, column, $"'{s}' 는 정수가 아니다");
            return 0;
        }

        private int? ReadOptionalInt(CsvTable t, CsvRow r, string column)
        {
            string s = r.Get(column);
            if (s.Length == 0) return null;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            AddFormatIssue(t, r, column, $"'{s}' 는 정수가 아니다");
            return null;
        }

        private float ReadFloat(CsvTable t, CsvRow r, string column)
        {
            string s = r.Get(column);
            if (s.Length == 0)
            {
                AddFormatIssue(t, r, column, "값이 비어 있다");
                return 0f;
            }
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return v;
            AddFormatIssue(t, r, column, $"'{s}' 는 숫자가 아니다");
            return 0f;
        }

        private void AddFormatIssue(CsvTable t, CsvRow r, string column, string message) =>
            LoadIssues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, column, message));
    }
}
