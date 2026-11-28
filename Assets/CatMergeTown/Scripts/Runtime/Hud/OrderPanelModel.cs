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
                    Gold = orders.GetRewardGold(order), // 증강 gold_up 반영 (받을 골드)
                    Energy = order.Energy,
                    CanDeliver = orders.CanDeliver(order.OrderNo),
                };
                var totals = new List<KeyValuePair<ItemRef, int>>();
                foreach (var r in order.Req)
                {
                    if (r.Count <= 0) continue;
                    int i = totals.FindIndex(kv => kv.Key.Equals(r.Item));
                    if (i >= 0) totals[i] = new KeyValuePair<ItemRef, int>(r.Item, totals[i].Value + r.Count);
                    else totals.Add(new KeyValuePair<ItemRef, int>(r.Item, r.Count));
                }
                foreach (var kv in totals)
                    card.Reqs.Add(new OrderReqView(kv.Key, kv.Value, orders.CountOnBoard(kv.Key)));
                cards.Add(card);
            }
            return cards;
        }
    }
}
