using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CatMergeTown.Data
{
    /// <summary>미션 목표 종류.</summary>
    public enum MissionGoal
    {
        /// <summary>생산기(target = gen_id)를 count 번 눌러 생산한다.</summary>
        Produce,

        /// <summary>아이템(target = 체인:단계)을 count 개 만든다 (생산·머지 어느 쪽이든).</summary>
        Make,

        /// <summary>체인(target = chain_id)에서 머지를 count 번 한다.</summary>
        Merge,
    }

    /// <summary>missions.csv 한 줄 — 보드 안 목표형 미션 (12-03).</summary>
    public sealed class MissionRow
    {
        public int Line;
        public string VillageId;
        public int MissionNo;

        /// <summary>이 주문을 납품한 직후 미션이 열린다 (0 = 마을 입장 때).</summary>
        public int AfterOrder;

        public MissionGoal Goal;
        public string Target;
        public int Count;
        public int RewardGold;
        public int RewardEnergy;
        public string Name;
    }

    /// <summary>bubbles.csv 한 줄 — 고단계 머지 때 확률로 같은 아이템이 버블에 담겨 나온다 (12-03).</summary>
    public sealed class BubbleRuleRow
    {
        public int Line;
        public string VillageId;

        /// <summary>이 주문을 납품한 뒤부터 이 규칙을 쓴다 (0 = 처음부터). 같은 마을은 from_order 가 큰 줄이 이긴다.</summary>
        public int FromOrder;

        /// <summary>머지 결과가 이 단계 이상일 때만 버블이 생길 수 있다.</summary>
        public int MinTier;

        public int ChancePct;

        /// <summary>버블이 남아 있는 시간(초). 그 안에 터뜨리면(광고·재화) 아이템, 아니면 골드로 바뀐다.</summary>
        public int LifeSec;

        public int ExpireGold;

        /// <summary>예전 골드로 꺼내기 값 (12-04 T-109 부터 다이아·광고로 꺼낸다 — 열이 있어도 쓰지 않는다).</summary>
        public int PopGold;
    }

    /// <summary>temp_generators.csv 한 줄 — 소멸형 생산기: summons 번 생산하면 사라진다. 머지 때 확률 드롭 (12-03).</summary>
    /// <summary>
    /// 에너지 상자 (12-11, 가십하버 레벨업 에너지 상자 2901 구조: 에너지 0 으로 탭해 에너지 조각을 정해진 개수만큼 뱉고 사라진다).
    /// 소멸형 생산기 틀을 그대로 쓴다 — temp_generators.csv 에 없는 내장 행이고, 머지로 떨어지지 않는다 (보물상자에서만 나온다).
    /// 은 = 에너지 조각 1단계(2) ×5 = 10 · 금 = 2단계(6) ×5 = 30. 뱉은 조각끼리 머지하면 더 커진다 (2+2 → 6).
    /// </summary>
    public static class EnergyChests
    {
        public const string SilverId = "energy_chest_s";
        public const string GoldId = "energy_chest_g";

        public static readonly TempGeneratorRow Silver = new TempGeneratorRow
            { TempGenId = SilverId, ChainId = "$E", Summons = 5, OutputTier = 1, Name = "에너지 상자" };

        public static readonly TempGeneratorRow Gold = new TempGeneratorRow
            { TempGenId = GoldId, ChainId = "$E", Summons = 5, OutputTier = 2, Name = "큰 에너지 상자" };

        public static TempGeneratorRow Get(string id) => id == SilverId ? Silver : id == GoldId ? Gold : null;

        public static bool Is(string id) => Get(id) != null;

        /// <summary>다 뽑았을 때 받는 에너지 합.</summary>
        public static int Total(TempGeneratorRow row) =>
            row == null ? 0 : row.Summons * CatMergeTown.Board.BoardRewards.Value(new ItemRef(row.ChainId, row.OutputTier));
    }

    public sealed class TempGeneratorRow
    {
        public int Line;
        public string TempGenId;
        public string VillageId;
        public string ChainId;
        public int Summons;
        public int OutputTier;

        /// <summary>이 아이템이 머지로 만들어질 때 확률로 드롭한다.</summary>
        public ItemRef DropFrom;

        public int DropChancePct;

        /// <summary>이 주문을 납품한 뒤부터 드롭한다 (0 = 처음부터).</summary>
        public int FromOrder;

        /// <summary>마을당 최대 드롭 수.</summary>
        public int MaxPerVillage;

        public string Name;
    }

    /// <summary>
    /// 레벨 부가 테이블 3종(missions·bubbles·temp_generators, 12-03) — 등장 타이밍을 레벨 단위로 정한다.
    /// 아직 보드 동작은 없고, 데이터와 레벨 규칙 검증만 있다 (기획서 §레벨 부가 요소).
    /// 레벨 규칙: 모두 마을 필수 주문이 minOrdersAfterLastAugment(2) 개 이상 남은 시점까지만 새로 등장하고,
    /// 대상 체인은 그 시점에 이미 만들 수 있어야 한다 (board_layout 또는 그 주문까지의 unlock_gen).
    /// </summary>
    public sealed class LevelExtras
    {
        public const string MissionsTable = "missions.csv";
        public const string BubblesTable = "bubbles.csv";
        public const string TempGeneratorsTable = "temp_generators.csv";

        /// <summary>소멸형 생산기 기본 생산 횟수 (컨셉: 5번 소환하면 사라짐).</summary>
        public const int DefaultSummons = 5;

        public readonly List<MissionRow> Missions = new List<MissionRow>();
        public readonly List<BubbleRuleRow> Bubbles = new List<BubbleRuleRow>();
        public readonly List<TempGeneratorRow> TempGenerators = new List<TempGeneratorRow>();

        /// <summary>형식 오류 + 레벨 규칙 위반.</summary>
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        /// <summary>
        /// 기능 해금 표 (12-10 3-2). 있으면 미션·버블·소멸형 생산기가 열리기 전 마을의 줄은 없는 것으로 본다.
        /// null 이면(테스트에서 표 없이 만들 때) 모두 켜짐.
        /// </summary>
        public FeatureTable Features;

        private bool On(string feature, string villageId) => FeatureTable.IsUnlocked(Features, feature, villageId);

        public List<MissionRow> GetMissions(string villageId) =>
            !On(FeatureTable.Mission, villageId) ? new List<MissionRow>()
                : Missions.Where(m => m.VillageId == villageId).OrderBy(m => m.MissionNo).ToList();

        /// <summary>이 마을 버블 규칙 (열리기 전이면 비어 있음).</summary>
        public IEnumerable<BubbleRuleRow> GetBubbleRules(string villageId) =>
            !On(FeatureTable.Bubble, villageId) ? Enumerable.Empty<BubbleRuleRow>() : Bubbles.Where(b => b.VillageId == villageId);

        /// <summary>주문 completedOrderNo 까지 납품했을 때 쓰는 버블 규칙 (없으면 null).</summary>
        public BubbleRuleRow GetBubbleRule(string villageId, int completedOrderNo) =>
            GetBubbleRules(villageId).Where(b => b.FromOrder <= completedOrderNo)
                .OrderByDescending(b => b.FromOrder).FirstOrDefault();

        public List<TempGeneratorRow> GetTempGenerators(string villageId) =>
            !On(FeatureTable.TempGenerator, villageId) ? new List<TempGeneratorRow>()
                : TempGenerators.Where(t => t.VillageId == villageId).ToList();

        public TempGeneratorRow GetTempGenerator(string tempGenId) =>
            string.IsNullOrEmpty(tempGenId) ? null : EnergyChests.Get(tempGenId) ?? TempGenerators.FirstOrDefault(t => t.TempGenId == tempGenId);

        public static LevelExtras FromCsv(GameDatabase db, string missionsCsv, string bubblesCsv, string tempGeneratorsCsv)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            var x = new LevelExtras();
            x.ParseMissions(missionsCsv);
            x.ParseBubbles(bubblesCsv);
            x.ParseTempGenerators(tempGeneratorsCsv);
            x.Validate(db);
            return x;
        }

        // ───────── 읽기 ─────────

        private int Int(CsvRow r, string table, string col, int fallback = 0)
        {
            string s = r.Get(col).Trim();
            if (s.Length == 0) return fallback;
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            Err(table, r.Line, col, $"숫자가 아니다 '{s}'");
            return fallback;
        }

        private void ParseMissions(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return;
            foreach (var r in CsvTable.Parse(MissionsTable, csv).Rows)
            {
                var m = new MissionRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id").Trim(),
                    MissionNo = Int(r, MissionsTable, "mission_no"),
                    AfterOrder = Int(r, MissionsTable, "after_order"),
                    Target = r.Get("target").Trim(),
                    Count = Int(r, MissionsTable, "count"),
                    RewardGold = Int(r, MissionsTable, "reward_gold"),
                    RewardEnergy = Int(r, MissionsTable, "reward_energy"),
                    Name = r.Get("name").Trim(),
                };
                string goal = r.Get("goal").Trim();
                if (!Enum.TryParse(goal, true, out m.Goal)) Err(MissionsTable, r.Line, "goal", $"모르는 목표 '{goal}' (produce/make/merge)");
                Missions.Add(m);
            }
        }

        private void ParseBubbles(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return;
            foreach (var r in CsvTable.Parse(BubblesTable, csv).Rows)
                Bubbles.Add(new BubbleRuleRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id").Trim(),
                    FromOrder = Int(r, BubblesTable, "from_order"),
                    MinTier = Int(r, BubblesTable, "min_tier"),
                    ChancePct = Int(r, BubblesTable, "chance_pct"),
                    LifeSec = Int(r, BubblesTable, "life_sec"),
                    ExpireGold = Int(r, BubblesTable, "expire_gold"),
                    PopGold = Int(r, BubblesTable, "pop_gold", 5),
                });
        }

        private void ParseTempGenerators(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return;
            foreach (var r in CsvTable.Parse(TempGeneratorsTable, csv).Rows)
            {
                var t = new TempGeneratorRow
                {
                    Line = r.Line,
                    TempGenId = r.Get("temp_gen_id").Trim(),
                    VillageId = r.Get("village_id").Trim(),
                    ChainId = r.Get("chain_id").Trim(),
                    Summons = Int(r, TempGeneratorsTable, "summons", DefaultSummons),
                    OutputTier = Int(r, TempGeneratorsTable, "output_tier", 1),
                    DropChancePct = Int(r, TempGeneratorsTable, "drop_chance_pct"),
                    FromOrder = Int(r, TempGeneratorsTable, "from_order"),
                    MaxPerVillage = Int(r, TempGeneratorsTable, "max_per_village", 1),
                    Name = r.Get("name").Trim(),
                };
                string drop = r.Get("drop_from").Trim();
                if (!ItemRef.TryParse(drop, out t.DropFrom)) Err(TempGeneratorsTable, r.Line, "drop_from", $"아이템 표기가 아니다 '{drop}'");
                TempGenerators.Add(t);
            }
        }

        // ───────── 레벨 규칙 ─────────

        /// <summary>주문 afterOrder 까지 납품했을 때 이 체인을 만드는 생산기가 보드에 있는가.</summary>
        public static bool ChainProducibleAfter(GameDatabase db, VillageRow v, string chainId, int afterOrder)
        {
            var gens = new HashSet<string>(db.StartBoard.StartGenerators);
            // 12-08 A안: 앞 마을에서 생긴 생산기도 보드에 남는다. board_gens 가 있으면 그 목록만 남고 나머지는 하우징으로 간다.
            foreach (var prev in db.Villages)
            {
                if (prev.VillageId == v.VillageId) break;
                foreach (var o in db.GetOrders(prev.VillageId))
                    if (!string.IsNullOrEmpty(o.UnlockGen)) gens.Add(o.UnlockGen);
                if (db.Homes != null) gens.UnionWith(db.Homes.AllHouseGenerators(prev.VillageId));
            }
            if (v.BoardGens != null && v.BoardGens.Count > 0) gens.IntersectWith(v.BoardGens);
            foreach (var o in db.GetOrders(v.VillageId))
                if (o.OrderNo <= afterOrder && !string.IsNullOrEmpty(o.UnlockGen)) gens.Add(o.UnlockGen);
            // 12-04: 집 건물을 고치면 생기는 생산기 (homes.csv). 미션·드롭은 그 집을 고치기 전엔 진행할 수 없다.
            if (db.Homes != null) gens.UnionWith(db.Homes.AllHouseGenerators(v.VillageId));
            else gens.UnionWith(db.Generators.Select(g => g.GenId)); // 섬 홈 표 없이 부분으로 불러온 DB(테스트): 집 생산기를 알 수 없다
            return db.Generators.Any(g => g.ChainId == chainId && gens.Contains(g.GenId));
        }

        /// <summary>
        /// 새로 등장할 수 있는 마지막 주문 번호 = 이야기 주문 수 (12-06: 이야기 주문 뒤에도 랜덤 주문이 계속 나오므로
        /// 마지막 이야기 주문 뒤에 열려도 쓸 곳이 있다. 그보다 뒤 번호는 랜덤 주문이라 기준으로 쓸 수 없다).
        /// </summary>
        public static int LastAppearOrder(GameDatabase db, string villageId) => db.GetOrders(villageId).Count;

        private bool CheckVillageAndTiming(GameDatabase db, string table, int line, string villageId, string col, int order, out VillageRow v)
        {
            v = db.GetVillage(villageId);
            if (v == null) { Err(table, line, "village_id", $"없는 마을 '{villageId}'"); return false; }
            int last = LastAppearOrder(db, villageId);
            if (order < 0 || order > last)
                Err(table, line, col, $"{villageId} 주문 {order} 뒤는 없는 이야기 주문 (0~{last})");
            return true;
        }

        private void Validate(GameDatabase db)
        {
            foreach (var g in Missions.GroupBy(m => m.VillageId))
            {
                var nos = g.Select(m => m.MissionNo).OrderBy(n => n).ToList();
                for (int i = 0; i < nos.Count; i++)
                    if (nos[i] != i + 1) { Err(MissionsTable, g.First().Line, "mission_no", $"{g.Key} 미션 번호는 1부터 연속이어야 한다"); break; }
                var ordered = g.OrderBy(m => m.MissionNo).ToList();
                for (int i = 1; i < ordered.Count; i++)
                    if (ordered[i].AfterOrder < ordered[i - 1].AfterOrder)
                        Err(MissionsTable, ordered[i].Line, "after_order", "미션은 번호 순으로 열린다 (after_order 가 앞 미션보다 작다)");
            }

            foreach (var m in Missions)
            {
                if (!CheckVillageAndTiming(db, MissionsTable, m.Line, m.VillageId, "after_order", m.AfterOrder, out var v)) continue;
                if (m.Count < 1) Err(MissionsTable, m.Line, "count", "1 이상");
                if (m.RewardGold < 0 || m.RewardEnergy < 0) Err(MissionsTable, m.Line, "reward_gold", "보상은 0 이상");
                if (m.RewardGold + m.RewardEnergy == 0) Err(MissionsTable, m.Line, "reward_gold", "보상이 없다");
                string chain = null;
                switch (m.Goal)
                {
                    case MissionGoal.Produce:
                        var gen = db.GetGenerator(m.Target);
                        if (gen == null) Err(MissionsTable, m.Line, "target", $"없는 생산기 '{m.Target}'");
                        else chain = gen.ChainId;
                        break;
                    case MissionGoal.Make:
                        if (!ItemRef.TryParse(m.Target, out var item) || !db.HasItem(item)) Err(MissionsTable, m.Line, "target", $"없는 아이템 '{m.Target}'");
                        else if (RecipeTable.IsSpecial(item)) // 12-09 특제품: 레시피 두 재료 체인이 다 있어야 한다
                        {
                            var chains = db.ProducerChains(item);
                            if (chains.Count == 0) Err(MissionsTable, m.Line, "target", $"특제품 '{m.Target}' 레시피가 없다");
                            foreach (var c in chains)
                                if (!ChainProducibleAfter(db, v, c, m.AfterOrder))
                                    Err(MissionsTable, m.Line, "target", $"{m.VillageId} 주문 {m.AfterOrder} 뒤에 체인 {c} 생산기가 아직 없다");
                        }
                        else chain = item.ChainId;
                        break;
                    case MissionGoal.Merge:
                        if (!db.HasChain(m.Target)) Err(MissionsTable, m.Line, "target", $"없는 체인 '{m.Target}'");
                        else chain = m.Target;
                        break;
                }
                if (chain != null && !ChainProducibleAfter(db, v, chain, m.AfterOrder))
                    Err(MissionsTable, m.Line, "target", $"{m.VillageId} 주문 {m.AfterOrder} 뒤에 체인 {chain} 생산기가 아직 없다");
            }

            foreach (var g in Bubbles.GroupBy(b => b.VillageId))
                if (g.Select(b => b.FromOrder).Distinct().Count() != g.Count())
                    Err(BubblesTable, g.First().Line, "from_order", $"{g.Key} 같은 from_order 가 두 줄");

            foreach (var b in Bubbles)
            {
                if (!CheckVillageAndTiming(db, BubblesTable, b.Line, b.VillageId, "from_order", b.FromOrder, out _)) continue;
                int maxTier = db.Items.Count == 0 ? 0 : db.Items.Max(i => i.Tier);
                if (b.MinTier < 2 || b.MinTier > maxTier) Err(BubblesTable, b.Line, "min_tier", $"2~{maxTier} (머지 결과 단계)");
                if (b.ChancePct < 1 || b.ChancePct > 30) Err(BubblesTable, b.Line, "chance_pct", "1~30% (버블이 너무 흔하면 보드가 막힌다)");
                if (b.LifeSec < 10) Err(BubblesTable, b.Line, "life_sec", "10초 이상");
                if (b.ExpireGold < 0) Err(BubblesTable, b.Line, "expire_gold", "0 이상");
            }

            var ids = new HashSet<string>();
            foreach (var t in TempGenerators)
            {
                if (string.IsNullOrEmpty(t.TempGenId) || !ids.Add(t.TempGenId)) Err(TempGeneratorsTable, t.Line, "temp_gen_id", $"비었거나 중복 '{t.TempGenId}'");
                if (db.GetGenerator(t.TempGenId) != null) Err(TempGeneratorsTable, t.Line, "temp_gen_id", "일반 생산기 ID 와 겹친다");
                if (!CheckVillageAndTiming(db, TempGeneratorsTable, t.Line, t.VillageId, "from_order", t.FromOrder, out var v)) continue;
                if (!db.HasChain(t.ChainId)) { Err(TempGeneratorsTable, t.Line, "chain_id", $"없는 체인 '{t.ChainId}'"); continue; }
                if (t.Summons < 1 || t.Summons > 10) Err(TempGeneratorsTable, t.Line, "summons", "1~10 (기본 5)");
                if (t.OutputTier < 1 || t.OutputTier >= db.GetMaxTier(t.ChainId)) Err(TempGeneratorsTable, t.Line, "output_tier", "1 ~ 체인 최고 단계-1");
                if (t.DropChancePct < 1 || t.DropChancePct > 50) Err(TempGeneratorsTable, t.Line, "drop_chance_pct", "1~50%");
                if (t.MaxPerVillage < 1) Err(TempGeneratorsTable, t.Line, "max_per_village", "1 이상");
                if (!db.HasItem(t.DropFrom)) Err(TempGeneratorsTable, t.Line, "drop_from", $"없는 아이템 '{t.DropFrom}'");
                else if (t.DropFrom.Tier < 2) Err(TempGeneratorsTable, t.Line, "drop_from", "머지 결과는 2단계 이상");
                else if (!ChainProducibleAfter(db, v, t.DropFrom.ChainId, t.FromOrder))
                    Err(TempGeneratorsTable, t.Line, "drop_from", $"{t.VillageId} 주문 {t.FromOrder} 뒤에 체인 {t.DropFrom.ChainId} 를 아직 못 만든다");
            }
        }

        private void Err(string table, int line, string column, string message) =>
            Issues.Add(new DataIssue(IssueSeverity.Error, table, line, column, message));
    }
}
