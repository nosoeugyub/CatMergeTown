using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Orders;

namespace CatMergeTown.Dialogue
{
    public enum DialogueLineKind
    {
        /// <summary>주문이 열릴 때 (요청).</summary>
        Request,

        /// <summary>납품할 때 (감사).</summary>
        Thanks,
    }

    /// <summary>화면에 보여 줄 대사 1줄.</summary>
    public readonly struct DialogueLine
    {
        public readonly string VillageId;
        public readonly int OrderNo;
        public readonly string NpcId;
        public readonly string SpeakerName;
        public readonly string Text;
        public readonly DialogueLineKind Kind;
        public readonly NpcExpression Expression;

        public DialogueLine(string villageId, int orderNo, string npcId, string speakerName, string text,
            DialogueLineKind kind, NpcExpression expression)
        {
            VillageId = villageId;
            OrderNo = orderNo;
            NpcId = npcId;
            SpeakerName = speakerName;
            Text = text;
            Kind = kind;
            Expression = expression;
        }

        public override string ToString() => $"{SpeakerName}: \"{Text}\"";
    }

    /// <summary>
    /// 주문 이벤트(OrderService.OrderOpened / OrderCompleted)를 주민 대사로 바꿔 순서대로 쌓는다.
    /// 납품으로 다음 주문이 열리면 OrderService 는 "열림" 을 먼저 알리므로,
    /// 감사 대사를 그 주문들의 요청 대사보다 앞에 끼워 넣는다 (감사 → 다음 요청 순).
    /// 대사가 없는 주문은 건너뛴다 (오류 없음).
    /// </summary>
    public sealed class OrderDialogueDirector : IDisposable
    {
        private readonly DialogueDatabase _db;
        private readonly NpcExpression _requestExpression;
        private readonly NpcExpression _thanksExpression;
        private readonly List<DialogueLine> _queue = new List<DialogueLine>();
        private OrderService _orders;

        /// <summary>새 대사가 대기열에 들어왔다.</summary>
        public event Action QueueChanged;

        public OrderDialogueDirector(DialogueDatabase db,
            NpcExpression requestExpression = NpcExpression.Normal,
            NpcExpression thanksExpression = NpcExpression.Smile)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _requestExpression = requestExpression;
            _thanksExpression = thanksExpression;
        }

        public IReadOnlyList<DialogueLine> Pending => _queue;
        public bool HasPending => _queue.Count > 0;

        /// <summary>주문 서비스에 연결한다. StartVillage 전에 연결해야 첫 요청 대사도 받는다.</summary>
        public void Bind(OrderService orders)
        {
            Unbind();
            _orders = orders ?? throw new ArgumentNullException(nameof(orders));
            _orders.OrderOpened += OnOrderOpened;
            _orders.OrderCompleted += OnOrderCompleted;
        }

        public void Unbind()
        {
            if (_orders == null) return;
            _orders.OrderOpened -= OnOrderOpened;
            _orders.OrderCompleted -= OnOrderCompleted;
            _orders = null;
        }

        public void Dispose() => Unbind();

        /// <summary>다음 대사를 꺼낸다. 없으면 false.</summary>
        public bool TryDequeue(out DialogueLine line)
        {
            if (_queue.Count == 0)
            {
                line = default;
                return false;
            }
            line = _queue[0];
            _queue.RemoveAt(0);
            return true;
        }

        public void Clear() => _queue.Clear();

        // ───────── 대사 만들기 (테스트에서도 쓴다) ─────────

        public bool TryMakeRequest(string villageId, OrderRow order, out DialogueLine line) =>
            TryMake(villageId, order, DialogueLineKind.Request, out line);

        public bool TryMakeThanks(string villageId, OrderRow order, out DialogueLine line) =>
            TryMake(villageId, order, DialogueLineKind.Thanks, out line);

        private bool TryMake(string villageId, OrderRow order, DialogueLineKind kind, out DialogueLine line)
        {
            line = default;
            if (order == null) return false;
            string village = !string.IsNullOrEmpty(order.VillageId) ? order.VillageId : villageId;
            if (order.IsRandom)
            {
                // 12-06: 랜덤 주문은 만들 때 고른 주민 대사(npc_lines.csv)를 들고 있다
                string randomText = kind == DialogueLineKind.Request ? order.RequestText : order.ThanksText;
                if (string.IsNullOrEmpty(randomText) || string.IsNullOrEmpty(order.NpcId)) return false;
                line = new DialogueLine(village, order.OrderNo, order.NpcId, _db.GetDisplayName(order.NpcId), randomText, kind,
                    kind == DialogueLineKind.Request ? _requestExpression : _thanksExpression);
                return true;
            }
            var d = _db.GetDialogue(village, order.OrderNo);
            if (d == null) return false;
            string text = kind == DialogueLineKind.Request ? d.Request : d.Thanks;
            if (string.IsNullOrEmpty(text)) return false;
            // 화자는 주문(orders.csv)의 주민. 비어 있으면 대사 표의 주민.
            string npcId = !string.IsNullOrEmpty(order.NpcId) ? order.NpcId : d.NpcId;
            var expr = kind == DialogueLineKind.Request ? _requestExpression : _thanksExpression;
            line = new DialogueLine(village, order.OrderNo, npcId, _db.GetDisplayName(npcId), text, kind, expr);
            return true;
        }

        private void OnOrderOpened(OrderRow order)
        {
            if (!ShowRequestAfterDeliver && _orders != null && !_orders.IsStarting) return;
            if (!TryMakeRequest(_orders?.VillageId, order, out var line)) return;
            _queue.Add(line);
            QueueChanged?.Invoke();
        }

        /// <summary>12-06: 납품(머지 주문 완료) 때 감사 대사는 띄우지 않는다 (성엽님 요청). 다시 쓰려면 이 값을 켠다.</summary>
        public bool ShowThanksOnDeliver { get; set; }

        /// <summary>
        /// 12-06: 마을 시작 때 첫 주문 말고는 요청 대사를 띄우지 않는다 (성엽님 요청: 납품 뒤 다음 주문·랜덤 주문 대사 삭제).
        /// 켜면 예전처럼 새로 열리는 주문마다 요청 대사.
        /// </summary>
        public bool ShowRequestAfterDeliver { get; set; }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            if (!ShowThanksOnDeliver) return;
            if (!TryMakeThanks(e.VillageId, e.Order, out var line)) return;
            // 이번 납품으로 열린 주문의 요청 대사보다 앞에 둔다.
            int insertAt = _queue.Count;
            if (e.NewlyOpened != null)
            {
                var newly = new HashSet<int>(e.NewlyOpened.Select(o => o.OrderNo));
                for (int i = 0; i < _queue.Count; i++)
                {
                    var q = _queue[i];
                    if (q.Kind == DialogueLineKind.Request && q.VillageId == line.VillageId && newly.Contains(q.OrderNo))
                    {
                        insertAt = i;
                        break;
                    }
                }
            }
            _queue.Insert(insertAt, line);
            QueueChanged?.Invoke();
        }
    }
}
