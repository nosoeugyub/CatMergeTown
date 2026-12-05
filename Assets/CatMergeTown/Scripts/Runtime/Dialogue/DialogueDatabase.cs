using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CatMergeTown.Data;

namespace CatMergeTown.Dialogue
{
    /// <summary>주민 1명 (콘텐츠 §2-2 주민 표).</summary>
    public sealed class NpcRow
    {
        public int Line;
        public string NpcId;
        public string Name;
        public string Species;
        public string VillageId;
        public string Role;
    }

    /// <summary>주문 1개의 대사 (콘텐츠 §2-4: 요청 1줄 + 감사 1줄).</summary>
    public sealed class OrderDialogueRow
    {
        public int Line;
        public string VillageId;
        public int OrderNo;
        public string NpcId;
        public string Request;
        public string Thanks;
    }

    /// <summary>
    /// 주민 표(npcs.csv)와 주문 대사(order_dialogues.csv)를 읽어 둔 결과.
    /// 형식 오류·참조 오류는 Issues 에 줄 번호와 함께 쌓인다.
    /// </summary>
    public sealed class DialogueDatabase
    {
        public const string NpcsTable = "npcs.csv";
        public const string DialoguesTable = "order_dialogues.csv";

        public static readonly string[] NpcColumns = { "npc_id", "name" };
        public static readonly string[] DialogueColumns = { "village_id", "order_no", "npc_id", "request", "thanks" };

        public readonly List<NpcRow> Npcs = new List<NpcRow>();
        public readonly List<OrderDialogueRow> Dialogues = new List<OrderDialogueRow>();
        public readonly List<DataIssue> Issues = new List<DataIssue>();

        private readonly Dictionary<string, NpcRow> _npcs = new Dictionary<string, NpcRow>(StringComparer.Ordinal);

        private readonly Dictionary<(string, int), OrderDialogueRow> _dialogues =
            new Dictionary<(string, int), OrderDialogueRow>();

        private DialogueDatabase() { }

        public static DialogueDatabase Load(DialogueDataSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return FromCsv(source.npcs != null ? source.npcs.text : null,
                source.orderDialogues != null ? source.orderDialogues.text : null);
        }

        public static DialogueDatabase FromCsv(string npcsCsv, string dialoguesCsv)
        {
            var db = new DialogueDatabase();
            db.LoadNpcs(db.Open(NpcsTable, npcsCsv, NpcColumns));
            db.LoadDialogues(db.Open(DialoguesTable, dialoguesCsv, DialogueColumns));
            db.ValidateRefs();
            return db;
        }

        // ───────── 조회 ─────────

        public NpcRow GetNpc(string npcId) =>
            npcId != null && _npcs.TryGetValue(npcId, out var n) ? n : null;

        public OrderDialogueRow GetDialogue(string villageId, int orderNo) =>
            villageId != null && _dialogues.TryGetValue((villageId, orderNo), out var d) ? d : null;

        /// <summary>표시용 이름. 주민 표에 없으면 npc_id 를 그대로 쓴다.</summary>
        public string GetDisplayName(string npcId)
        {
            var n = GetNpc(npcId);
            return n != null && !string.IsNullOrEmpty(n.Name) ? n.Name : npcId ?? "";
        }

        /// <summary>
        /// orders.csv 와 대조: 모든 주문에 대사가 있고 npc_id 가 같은지, 대사가 가리키는 주문이 있는지.
        /// 문제가 있으면 목록으로 돌려준다 (Issues 에는 넣지 않는다).
        /// </summary>
        public List<DataIssue> ValidateAgainst(GameDatabase game)
        {
            var list = new List<DataIssue>();
            if (game == null) return list;
            foreach (var o in game.Orders)
            {
                var d = GetDialogue(o.VillageId, o.OrderNo);
                if (d == null)
                    list.Add(new DataIssue(IssueSeverity.Error, DialoguesTable, 0, "order_no",
                        $"주문 {o.VillageId}-{o.OrderNo} 의 대사가 없다"));
                else if (!string.Equals(d.NpcId, o.NpcId, StringComparison.Ordinal))
                    list.Add(new DataIssue(IssueSeverity.Error, DialoguesTable, d.Line, "npc_id",
                        $"주문 {o.VillageId}-{o.OrderNo} 주민이 orders.csv({o.NpcId}) 와 다르다: {d.NpcId}"));
            }
            foreach (var d in Dialogues)
                if (game.GetOrder(d.VillageId, d.OrderNo) == null)
                    list.Add(new DataIssue(IssueSeverity.Warning, DialoguesTable, d.Line, "order_no",
                        $"orders.csv 에 없는 주문의 대사다: {d.VillageId}-{d.OrderNo}"));
            // 12-06: 랜덤 주문 주민도 이름이 있어야 한다
            if (game.NpcOrders != null)
                foreach (var p in game.NpcOrders.Pool)
                    if (GetNpc(p.NpcId) == null)
                        list.Add(new DataIssue(IssueSeverity.Error, NpcsTable, 0, "npc_id",
                            $"npc_pool.csv 의 주민 {p.NpcId} 가 npcs.csv 에 없다"));
            return list;
        }

        // ───────── 로드 ─────────

        private CsvTable Open(string name, string text, string[] required)
        {
            if (text == null)
            {
                Issues.Add(new DataIssue(IssueSeverity.Error, name, 0, null, "테이블 파일이 없다"));
                return null;
            }
            var table = CsvTable.Parse(name, text);
            var missing = required.Where(c => !table.HasColumn(c)).ToArray();
            if (missing.Length > 0)
            {
                Issues.Add(new DataIssue(IssueSeverity.Error, name, table.HeaderLine, null,
                    "필수 열이 없다: " + string.Join(", ", missing)));
                return null;
            }
            return table;
        }

        private void LoadNpcs(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                var n = new NpcRow
                {
                    Line = r.Line,
                    NpcId = r.Get("npc_id"),
                    Name = r.Get("name"),
                    Species = r.Get("species"),
                    VillageId = r.Get("village_id"),
                    Role = r.Get("role"),
                };
                Npcs.Add(n);
                if (string.IsNullOrEmpty(n.NpcId))
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "npc_id", "값이 비어 있다"));
                else if (_npcs.ContainsKey(n.NpcId))
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "npc_id", $"중복 ID: {n.NpcId}"));
                else _npcs.Add(n.NpcId, n);
            }
        }

        private void LoadDialogues(CsvTable t)
        {
            if (t == null) return;
            foreach (var r in t.Rows)
            {
                string noText = r.Get("order_no");
                if (!int.TryParse(noText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int no))
                {
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "order_no", $"'{noText}' 는 정수가 아니다"));
                    continue;
                }
                var d = new OrderDialogueRow
                {
                    Line = r.Line,
                    VillageId = r.Get("village_id"),
                    OrderNo = no,
                    NpcId = r.Get("npc_id"),
                    Request = r.Get("request"),
                    Thanks = r.Get("thanks"),
                };
                Dialogues.Add(d);
                if (d.Request.Length == 0)
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "request", "값이 비어 있다"));
                if (d.Thanks.Length == 0)
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "thanks", "값이 비어 있다"));
                var key = (d.VillageId, d.OrderNo);
                if (_dialogues.ContainsKey(key))
                    Issues.Add(new DataIssue(IssueSeverity.Error, t.Name, r.Line, "order_no", $"중복 주문: {d.VillageId}-{d.OrderNo}"));
                else _dialogues.Add(key, d);
            }
        }

        private void ValidateRefs()
        {
            foreach (var d in Dialogues)
                if (!_npcs.ContainsKey(d.NpcId ?? ""))
                    Issues.Add(new DataIssue(IssueSeverity.Error, DialoguesTable, d.Line, "npc_id",
                        $"주민 표에 없는 주민: {d.NpcId}"));
        }
    }
}
