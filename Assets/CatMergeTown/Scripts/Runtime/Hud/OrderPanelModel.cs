using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Orders;

namespace CatMergeTown.Hud
{
    /// <summary>주문 카드 1장의 요구 아이템 1종.</summary>
    public readonly struct OrderReqView
    {
        public readonly ItemRef Item;
        public readonly int Required;
        public readonly int OnBoard;

        public OrderReqView(ItemRef item, int required, int onBoard)
        {
            Item = item;
            Required = required;
            OnBoard = onBoard;
        }

        /// <summary>"보드에 있음" 체크 (메커닉 §5): 보드에 요구 수량 이상 있다.</summary>
        public bool HasOnBoard => OnBoard >= Required;
    }

    /// <summary>주문 카드 1장 (열린 주문 1개).</summary>
    public sealed class OrderCardView
    {
        public int OrderNo;
        public string NpcId;
        public int Gold;
        public int Energy;
        public List<OrderReqView> Reqs = new List<OrderReqView>();

        /// <summary>"납품" 버튼 활성 (M5: 보드 위 요구 아이템이 모두 있음).</summary>
        public bool CanDeliver;
    }

    /// <summary>
    /// 주문 패널 표시 내용 계산 (순수 → 테스트). 열린 주문을 order_no 순으로 최대 open_orders_max 장.
    /// 같은 아이템이 req 에 두 번 적혀 있으면 한 칸으로 합친다 (OrderService 납품 판정과 같은 규칙).
    /// 보드 개수는 OrderService.CountOnBoard (보드만 센다, 마을 인벤토리 제외).
    /// </summary>
    public static class OrderPanelModel
    {
        public static List<OrderCardView> Build(OrderService orders)
        {
            var cards = new List<OrderCardView>();
            if (orders == null) return cards;
            int max = orders.Progress.OpenOrdersMax;
            foreach (var order in orders.OpenOrders.Take(max))
            {
                var card = new OrderCardView
                {
                    OrderNo = order.OrderNo,
                    NpcId = order.NpcId,
                    Gold = orders.GetRewardGold(order), // 받을 골드
                    Energy = order.Energy,
                    CanDeliver = orders.CanDeliver(order.OrderNo),
                };
                // 같은 아이템 합산 (납품 판정과 같은 값)
                foreach (var r in orders.GetRequirements(order))
                    card.Reqs.Add(new OrderReqView(r.Item, r.Count, orders.CountOnBoard(r.Item)));
                cards.Add(card);
            }
            return cards;
        }

        /// <summary>
        /// 12-06: 카드 자리 고정. 앞 화면에서 자리(slots[i] = 주문 번호, 0 = 빈자리)에 있던 주문은 그 자리에 그대로 두고,
        /// 새로 열린 주문은 빈자리(납품해서 비운 자리)에 왼쪽부터 넣는다. 결과는 자리 순서 (빈자리는 건너뜀).
        /// </summary>
        public static List<OrderCardView> KeepSlots(List<OrderCardView> cards, int[] slots)
        {
            if (cards == null || slots == null) return cards;
            var byNo = new Dictionary<int, OrderCardView>();
            foreach (var c in cards) byNo[c.OrderNo] = c;
            var placed = new HashSet<int>();
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != 0 && byNo.ContainsKey(slots[i]) && placed.Add(slots[i])) continue;
                slots[i] = 0;
            }
            foreach (var c in cards)
            {
                if (placed.Contains(c.OrderNo)) continue;
                int free = System.Array.IndexOf(slots, 0);
                if (free < 0) break;
                slots[free] = c.OrderNo;
                placed.Add(c.OrderNo);
            }
            var result = new List<OrderCardView>();
            foreach (int no in slots) if (no != 0) result.Add(byNo[no]);
            return result;
        }

        /// <summary>
        /// 12-14 손님 줄 (가십하버식): 납품한 손님이 빠지면 뒤 손님들이 앞으로 당겨지고, 새 손님은 줄 맨 끝에 선다.
        /// slots 는 앞 화면의 순서 (0 = 빈자리) → 이번 순서로 덮어쓴다.
        /// </summary>
        public static List<OrderCardView> QueueSlots(List<OrderCardView> cards, int[] slots)
        {
            if (cards == null || slots == null) return cards;
            var byNo = new Dictionary<int, OrderCardView>();
            foreach (var c in cards) byNo[c.OrderNo] = c;
            var order = new List<int>();
            foreach (int no in slots) if (no != 0 && byNo.ContainsKey(no) && !order.Contains(no)) order.Add(no); // 남은 손님은 원래 순서대로 앞으로
            foreach (var c in cards) if (!order.Contains(c.OrderNo)) order.Add(c.OrderNo); // 새 손님은 끝에
            for (int i = 0; i < slots.Length; i++) slots[i] = i < order.Count ? order[i] : 0;
            var result = new List<OrderCardView>();
            for (int i = 0; i < order.Count && i < slots.Length; i++) result.Add(byNo[order[i]]);
            return result;
        }
    }
}
