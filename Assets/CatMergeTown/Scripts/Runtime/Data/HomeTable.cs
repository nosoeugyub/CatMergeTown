using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace CatMergeTown.Data
{
    /// <summary>섬 홈 복구 과제의 역할 (12-04 T-108).</summary>
    public enum HomeTaskRole
    {
        /// <summary>일반 복구.</summary>
        None,

        /// <summary>스페셜 건물: 고치면 나무 보물상자를 준다.</summary>
        Chest,

        /// <summary>해금 건물 (마을에서 가장 비싼 건물): 고치면 마을 완료 → 다음 마을 해금 (T-105).</summary>
        Unlock,
    }

    /// <summary>homes.csv 한 줄 — 섬 홈 복구 과제의 비용·선행 과제·역할·주민·생산기 (12-04).</summary>
    public sealed class HomeTaskRow
    {
        public int Line;
        public string VillageId;
        public string TaskId;

        /// <summary>건물 이름 (12-05: 잠긴 생산기 안내 "목공소를 복구하세요").</summary>
        public string Name;

        public int Cost;

        /// <summary>먼저 고쳐야 하는 과제 (모두). 비면 처음부터 열린다 — A 를 고치면 B·C 가 열리는 노드 구조 (T-107).</summary>
        public List<string> Requires = new List<string>();

        public HomeTaskRole Role;

        // 완전히 복구한 일반 건물은 다음 머지 플레이에 쓸 에너지를 준다.
        // 상자와 마을 해금 건물은 기존 전용 보상과 중복하지 않는다.
        public int CompletionEnergy => Role != HomeTaskRole.None ? 0 :
            VillageId == "V01" && TaskId == "roof" ? 15 : 5;

        /// <summary>집 건물이면 고친 뒤 이사 오는 주민 (orders.csv npc_id). 이 주민의 주문은 그 뒤부터 나온다.</summary>
        public string Resident;

        /// <summary>집을 고치면 보드에 생기는 생산기 (generators.csv gen_id). 비면 없음.</summary>
        public string GenId;

        /// <summary>고치면 열리는 보드 구역 (start_board.csv zone_cells 의 구역 ID, 12-10). 비면 없음.</summary>
        public string Zone;

        public bool IsHouse => !string.IsNullOrEmpty(Resident);
    }

    /// <summary>
    /// 섬 홈 복구 과제 표 (homes.csv, 12-04 T-105·T-107·T-108).
    /// - 마을 완료 = role unlock 과제(가장 비싼 건물)를 고친다 → 다음 마을 해금. 복구율은 없다.
    /// - 주민: resident 가 있는 집을 고치면 그 주민의 주문이 보드에 나오고 gen_id 생산기가 생긴다.
    ///   어느 집에도 적히지 않은 주민은 처음부터 마을에 있다.
    /// - 노드: requires 를 모두 고쳐야 말풍선이 뜬다.
    /// </summary>
    public sealed class HomeTable
    {
        public const string Table = "homes.csv";

        public readonly List<HomeTaskRow> Rows = new List<HomeTaskRow>();
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        public List<HomeTaskRow> GetVillage(string villageId) => Rows.Where(r => r.VillageId == villageId).ToList();

        public HomeTaskRow Get(string villageId, string taskId) =>
            Rows.FirstOrDefault(r => r.VillageId == villageId && r.TaskId == taskId);

        /// <summary>마을 완료(다음 마을 해금) 과제. 없으면 null.</summary>
        public HomeTaskRow UnlockTask(string villageId) =>
            Rows.FirstOrDefault(r => r.VillageId == villageId && r.Role == HomeTaskRole.Unlock);

        /// <summary>그 주민이 사는 집 과제 (없으면 null = 처음부터 있는 주민).</summary>
        public HomeTaskRow HouseOf(string villageId, string npcId) =>
            string.IsNullOrEmpty(npcId) ? null : Rows.FirstOrDefault(r => r.VillageId == villageId && r.Resident == npcId);

        /// <summary>주민이 지금 마을에 있는가 (집이 없거나, 집을 고쳤다).</summary>
        public bool IsResidentActive(string villageId, string npcId, ICollection<string> done)
        {
            var house = HouseOf(villageId, npcId);
            return house == null || (done != null && done.Contains(house.TaskId));
        }

        /// <summary>선행 과제를 모두 고쳐 말풍선을 띄울 수 있는가.</summary>
        public bool IsAvailable(HomeTaskRow row, ICollection<string> done) =>
            row != null && row.Requires.All(r => done != null && done.Contains(r));

        /// <summary>고친 집이 보드에 주는 생산기 (마을 순서).</summary>
        public List<string> HouseGenerators(string villageId, ICollection<string> done) =>
            Rows.Where(r => r.VillageId == villageId && !string.IsNullOrEmpty(r.GenId) && done != null && done.Contains(r.TaskId))
                .Select(r => r.GenId).ToList();

        /// <summary>생산기를 여는 건물 (없으면 null).</summary>
        public HomeTaskRow HouseOfGenerator(string villageId, string genId) =>
            string.IsNullOrEmpty(genId) ? null : Rows.FirstOrDefault(r => r.VillageId == villageId && r.GenId == genId) ?? Rows.FirstOrDefault(r => r.GenId == genId); // 12-06: 다른 마을 건물 생산기

        /// <summary>잠긴 생산기를 눌렀을 때 안내 (12-05): "목공소를 복구하세요". 건물을 모르면 "섬 홈에서 건물을 복구하세요".</summary>
        public string LockedGeneratorMessage(string villageId, string genId)
        {
            var row = HouseOfGenerator(villageId, genId);
            string name = row != null && !string.IsNullOrEmpty(row.Name) ? row.Name : null;
            return name == null ? "섬 홈에서 건물을 복구하세요" : $"{name}{KoreanJosa.EulReul(name)} 복구하세요";
        }

        /// <summary>집을 고쳐야 생기는 생산기 (처음엔 잠김).</summary>
        public List<string> AllHouseGenerators(string villageId) =>
            Rows.Where(r => r.VillageId == villageId && !string.IsNullOrEmpty(r.GenId)).Select(r => r.GenId).ToList();

        public static HomeTable FromCsv(GameDatabase db, string csv)
        {
            var t = new HomeTable();
            if (string.IsNullOrEmpty(csv)) return t;
            foreach (var r in CsvTable.Parse(Table, csv).Rows)
            {
                var row = new HomeTaskRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id").Trim(),
                    TaskId = r.Get("task_id").Trim(),
                    Name = r.Get("name").Trim(),
                    Resident = r.Get("resident").Trim(),
                    GenId = r.Get("gen_id").Trim(),
                    Zone = (r.Get("zone") ?? "").Trim(),
                };
                string cost = r.Get("cost").Trim();
                if (!int.TryParse(cost, NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Cost))
                    t.Err(r.Line, "cost", $"숫자가 아니다 '{cost}'");
                foreach (var q in r.Get("requires").Split(';'))
                    if (!string.IsNullOrWhiteSpace(q)) row.Requires.Add(q.Trim());
                string role = r.Get("role").Trim();
                if (role.Length == 0) row.Role = HomeTaskRole.None;
                else if (!Enum.TryParse(role, true, out row.Role)) t.Err(r.Line, "role", $"모르는 역할 '{role}' (chest/unlock/빈칸)");
                t.Rows.Add(row);
            }
            if (db != null) t.Validate(db);
            return t;
        }

        private void Validate(GameDatabase db)
        {
            foreach (var g in Rows.GroupBy(r => r.VillageId))
            {
                var v = db.GetVillage(g.Key);
                if (v == null) { Err(g.First().Line, "village_id", $"없는 마을 '{g.Key}'"); continue; }
                var ids = new HashSet<string>();
                foreach (var r in g)
                {
                    if (string.IsNullOrEmpty(r.TaskId) || !ids.Add(r.TaskId)) Err(r.Line, "task_id", $"비었거나 중복 '{r.TaskId}'");
                    if (r.Cost < 1) Err(r.Line, "cost", "1 이상");
                }
                foreach (var r in g)
                {
                    foreach (var q in r.Requires)
                        if (!ids.Contains(q) || q == r.TaskId) Err(r.Line, "requires", $"없는 과제 '{q}'");
                    if (!string.IsNullOrEmpty(r.GenId) && db.GetGenerator(r.GenId) == null) Err(r.Line, "gen_id", $"없는 생산기 '{r.GenId}'");
                    if (!string.IsNullOrEmpty(r.Zone) && db.StartBoard.GetZone(r.Zone) == null) Err(r.Line, "zone", $"start_board.csv zone_cells 에 없는 구역 '{r.Zone}'");
                    if (!string.IsNullOrEmpty(r.Zone) && r.Role == HomeTaskRole.Unlock) Err(r.Line, "zone", "해금 건물을 고치면 마을이 끝나 열린 구역을 이 마을에서 쓸 수 없다 (앞 건물에 둔다)");
                                        // 12-06: 랜덤 주문 주민 표를 같이 읽었을 때만 본다 (표 없이 읽는 테스트는 랜덤 주문 주민을 모른다)
                    if (r.IsHouse && db.NpcOrders != null && db.GetOrders(r.VillageId).All(o => o.NpcId != r.Resident)
                        && !db.NpcOrders.InPool(r.VillageId, r.Resident))
                        Err(r.Line, "resident", $"{r.Resident} 주문이 orders.csv·npc_pool.csv 에 없다");
                    if (r.IsHouse && r.Role == HomeTaskRole.Unlock)
                        Err(r.Line, "resident", "해금 건물을 고치면 마을이 끝나 주민 주문을 받을 수 없다");
                }
                var unlock = g.Where(r => r.Role == HomeTaskRole.Unlock).ToList();
                if (unlock.Count != 1) Err(g.First().Line, "role", $"{g.Key} 해금 건물(unlock)은 정확히 1개 ({unlock.Count}개)");
                else if (g.Any(r => r != unlock[0] && r.Cost >= unlock[0].Cost))
                    Err(unlock[0].Line, "cost", $"{g.Key} 해금 건물이 마을에서 가장 비싸야 한다");
                if (HasCycle(g.ToList())) Err(g.First().Line, "requires", $"{g.Key} 선행 과제가 돌고 돈다");
                // 시작 주민 = 집이 없는 주민. 없으면 첫 골드를 벌 수 없다.
                var houses = new HashSet<string>(g.Where(r => r.IsHouse).Select(r => r.Resident));
                if (db.GetOrders(g.Key).All(o => houses.Contains(o.NpcId))) Err(g.First().Line, "resident", $"{g.Key} 처음부터 주문하는 주민이 없다");
            }
        }

        private static bool HasCycle(List<HomeTaskRow> rows)
        {
            var map = rows.Where(r => !string.IsNullOrEmpty(r.TaskId)).GroupBy(r => r.TaskId).ToDictionary(g => g.Key, g => g.First());
            var state = new Dictionary<string, int>();
            bool Visit(string id)
            {
                if (!map.TryGetValue(id, out var r)) return false;
                state.TryGetValue(id, out int s);
                if (s == 1) return true;
                if (s == 2) return false;
                state[id] = 1;
                foreach (var q in r.Requires) if (Visit(q)) return true;
                state[id] = 2;
                return false;
            }
            return map.Keys.Any(Visit);
        }

        private void Err(int line, string column, string message) =>
            Issues.Add(new DataIssue(IssueSeverity.Error, Table, line, column, message));
    }

    /// <summary>
    /// 건물 한 채를 나눠 고치는 단계 (12-14 성엽님: 치우기 → 고치기 → 꾸미기, 가십하버 과업 수에 맞춤).
    /// homes.csv cost = 한 채의 총비용. 단계마다 25·35·40% 를 낸다. 주민·생산기·구역·상자·마을 완료는 마지막 단계를 끝내야 나온다.
    /// </summary>
    public static class RepairSteps
    {
        public const int Count = 3;
        private static readonly float[] UpTo = { 0f, 0.25f, 0.6f, 1f };

        /// <summary>step(0~2) 번째 단계 비용. 세 단계를 더하면 꼭 총비용.</summary>
        public static int Cost(int total, int step)
        {
            step = Mathf.Clamp(step, 0, Count - 1);
            return Mathf.Max(1, Sum(total, step + 1) - Sum(total, step));
        }

        private static int Sum(int total, int steps) => (int)Math.Round(total * (double)UpTo[steps], MidpointRounding.AwayFromZero);
    }

    /// <summary>섬 홈 과제 완료 기록 저장소 (다 고친 과제 = "roof", 고치는 중 = "roof#1" = 1단계까지 끝).</summary>
    public interface IHomeProgressStore
    {
        HashSet<string> Load(string villageId);
        void Save(string villageId, HashSet<string> done);
    }

    /// <summary>기기 저장: 키 cmt.home.{마을} = "과제,과제" (12-02 부터 같은 키).</summary>
    public sealed class PlayerPrefsHomeProgressStore : IHomeProgressStore
    {
        public static string Key(string villageId) => "cmt.home." + villageId;

        public HashSet<string> Load(string villageId)
        {
            var set = new HashSet<string>();
            if (string.IsNullOrEmpty(villageId)) return set;
            foreach (var id in PlayerPrefs.GetString(Key(villageId), "").Split(','))
                if (!string.IsNullOrEmpty(id)) set.Add(id);
            return set;
        }

        public void Save(string villageId, HashSet<string> done)
        {
            if (string.IsNullOrEmpty(villageId)) return;
            PlayerPrefs.SetString(Key(villageId), string.Join(",", done ?? new HashSet<string>()));
            PlayerPrefs.Save();
        }
    }

    public sealed class MemoryHomeProgressStore : IHomeProgressStore
    {
        private readonly Dictionary<string, HashSet<string>> _saved = new Dictionary<string, HashSet<string>>();

        public HashSet<string> Load(string villageId) =>
            villageId != null && _saved.TryGetValue(villageId, out var s) ? new HashSet<string>(s) : new HashSet<string>();

        public void Save(string villageId, HashSet<string> done)
        {
            if (villageId != null) _saved[villageId] = new HashSet<string>(done ?? new HashSet<string>());
        }
    }

    /// <summary>섬 홈 과제 완료 기록 (로비가 쓰고, 보드가 주민·생산기를 정할 때 읽는다). 테스트는 Store 를 바꿔 끼운다.</summary>
    public static class HomeProgress
    {
        public static IHomeProgressStore Store = new PlayerPrefsHomeProgressStore();

        /// <summary>
        /// 보드(주문·생산기)가 읽는 완료 기록. null 이면 플레이 중엔 Store, 에디터 테스트(플레이 아님)에선 빈 기록
        /// (개발 PC 에 남은 로비 기록이 EditMode 테스트 결과를 바꾸지 않게). 테스트는 이것을 바꿔 끼운다.
        /// </summary>
        public static Func<string, HashSet<string>> BoardSource;

        /// <summary>과제를 새로 고쳤다 (마을 ID, 과제 ID). 보드 배경이 고친 모습으로 바꾸는 데 쓴다 (A27).</summary>
        public static event Action<string, string> TaskDone;

        public static HashSet<string> DoneForBoard(string villageId)
        {
            if (BoardSource != null) return BoardSource(villageId) ?? new HashSet<string>();
            return Application.isPlaying ? Done(villageId) : new HashSet<string>();
        }

        /// <summary>
        /// 이 주문을 지금 열 수 있는가 (12-04 T-107): 주민이 마을에 있고(집이 없거나 고쳤다),
        /// 재료 체인을 만드는 생산기가 있다 (시작 배치·주문 해금·고친 집). homes.csv 가 없으면 늘 true.
        /// </summary>
        public static bool IsOrderEligible(GameDatabase db, string villageId, OrderRow order, ICollection<string> done)
        {
            if (db?.Homes == null || order == null || db.Homes.GetVillage(villageId).Count == 0) return true;
            if (!db.Homes.IsResidentActive(villageId, order.NpcId, done)) return false;
            var gens = AvailableGenerators(db, villageId, done);
            foreach (var req in order.Req)
            {
                var chains = db.ProducerChains(req.Item); // 12-09: 특제품은 레시피 두 재료의 생산기가 다 있어야 한다
                if (chains.Count == 0) return false;
                foreach (var chain in chains)
                    if (!db.Generators.Any(g => g.ChainId == chain && gens.Contains(g.GenId))) return false;
            }
            return true;
        }

        /// <summary>
        /// 지금 보드에서 쓸 수 있는 생산기: 시작 보드 + 이 마을에서 고친 집 + 앞 마을에서 고친 집 (12-06 보드 1개) + 주문 해금 생산기.
        /// </summary>
        public static HashSet<string> AvailableGenerators(GameDatabase db, string villageId, ICollection<string> done)
        {
            var gens = new HashSet<string>(db.StartBoard.StartGenerators);
            if (db.Homes == null || db.Homes.GetVillage(villageId).Count == 0)
            {
                gens.UnionWith(db.Generators.Select(g => g.GenId));
                return gens;
            }
            var houseLocked = new HashSet<string>(db.Homes.AllHouseGenerators(villageId));
            gens.UnionWith(db.Homes.HouseGenerators(villageId, done));
            foreach (var vid in db.Homes.Rows.Select(r => r.VillageId).Distinct())
                if (vid != villageId) gens.UnionWith(db.Homes.HouseGenerators(vid, DoneForBoard(vid)));
            foreach (var o in db.GetOrders(villageId))
                if (!string.IsNullOrEmpty(o.UnlockGen) && !houseLocked.Contains(o.UnlockGen)) gens.Add(o.UnlockGen); // 주문 해금은 OrderProgress 가 따로 기다린다
            return gens;
        }

        /// <summary>지금 만들 수 있는 체인 (AvailableGenerators 의 체인).</summary>
        public static List<string> AvailableChains(GameDatabase db, string villageId, ICollection<string> done)
        {
            var gens = AvailableGenerators(db, villageId, done);
            return db.Generators.Where(g => gens.Contains(g.GenId)).Select(g => g.ChainId).Distinct().ToList();
        }

        private const char StepMark = '#';

        /// <summary>다 고친 과제만 (고치는 중인 것은 <see cref="StepsDone"/>).</summary>
        public static HashSet<string> Done(string villageId)
        {
            if (string.IsNullOrEmpty(villageId)) return new HashSet<string>();
            var set = Store.Load(villageId);
            set.RemoveWhere(id => id.IndexOf(StepMark) >= 0);
            return set;
        }

        /// <summary>이 과제에서 끝낸 단계 수 (0~3, 3 = 다 고침).</summary>
        public static int StepsDone(string villageId, string taskId)
        {
            if (string.IsNullOrEmpty(villageId) || string.IsNullOrEmpty(taskId)) return 0;
            return StepsIn(Store.Load(villageId), taskId);
        }

        private static int StepsIn(HashSet<string> saved, string taskId)
        {
            if (saved.Contains(taskId)) return RepairSteps.Count;
            for (int s = RepairSteps.Count - 1; s > 0; s--)
                if (saved.Contains(taskId + StepMark + s)) return s;
            return 0;
        }

        /// <summary>이 마을에서 한 단계라도 고쳤는가.</summary>
        public static bool AnyProgress(string villageId) => !string.IsNullOrEmpty(villageId) && Store.Load(villageId).Count > 0;

        /// <summary>마을의 끝낸 단계 수 합 (화면을 다시 그릴지 판단용).</summary>
        public static int StepCount(string villageId)
        {
            if (string.IsNullOrEmpty(villageId)) return 0;
            int n = 0;
            foreach (var id in Store.Load(villageId))
            {
                int at = id.IndexOf(StepMark);
                n += at < 0 ? RepairSteps.Count : int.TryParse(id.Substring(at + 1), out int s) ? s : 0;
            }
            return n;
        }

        /// <summary>한 단계를 기록한다. 마지막 단계였으면(= 다 고침) true.</summary>
        public static bool MarkStep(string villageId, string taskId)
        {
            if (string.IsNullOrEmpty(villageId) || string.IsNullOrEmpty(taskId)) return false;
            var saved = Store.Load(villageId);
            int next = StepsIn(saved, taskId) + 1;
            if (next > RepairSteps.Count) return false;
            if (next == RepairSteps.Count) return MarkDone(villageId, taskId);
            saved.RemoveWhere(id => id.StartsWith(taskId + StepMark, StringComparison.Ordinal));
            saved.Add(taskId + StepMark + next);
            Store.Save(villageId, saved);
            return false;
        }

        public static bool IsDone(string villageId, string taskId) =>
            !string.IsNullOrEmpty(taskId) && Done(villageId).Contains(taskId);

        /// <summary>완료를 기록한다. 이미 있으면 false.</summary>
        public static bool MarkDone(string villageId, string taskId)
        {
            if (string.IsNullOrEmpty(villageId) || string.IsNullOrEmpty(taskId)) return false;
            var done = Store.Load(villageId);
            if (!done.Add(taskId)) return false;
            done.RemoveWhere(id => id.StartsWith(taskId + StepMark, StringComparison.Ordinal));
            Store.Save(villageId, done);
            Telemetry.GameEvents.Log("home_task", ("task", taskId));
            TaskDone?.Invoke(villageId, taskId);
            return true;
        }
    }
}
