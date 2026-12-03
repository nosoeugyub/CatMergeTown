using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Board;
using CatMergeTown.Data;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using UnityEngine;

namespace CatMergeTown.Orders
{
    /// <summary>납품 시도 결과.</summary>
    public enum DeliverResult
    {
        Delivered,

        /// <summary>열린 주문이 아니다 (잠김·완료·없는 번호).</summary>
        NotOpen,

        /// <summary>보드에 요구 아이템이 모자란다.</summary>
        MissingItems,
    }

    /// <summary>
    /// 주문 완료 이벤트. 복구율(M6)·생산기 해금(M3)·증강 등장(M7)·감사 대사 연결용.
    /// 골드·에너지는 이미 지급된 뒤에 호출된다.
    /// </summary>
    public readonly struct OrderCompletedEvent
    {
        public readonly string VillageId;
        public readonly OrderRow Order;
        public readonly int GoldGranted;
        public readonly int EnergyGranted;

        /// <summary>이 주문의 복구 기여도.</summary>
        public readonly int RestorePctGained;

        /// <summary>완료 후 마을 복구율.</summary>
        public readonly int RestorePctAfter;

        /// <summary>완료 전 마을 복구율 (복구율 기준 증강 "도달" 판정용).</summary>
        public readonly int RestorePctBefore;

        /// <summary>해금되는 생산기 ID (없으면 빈 문자열).</summary>
        public readonly string UnlockGen;

        /// <summary>마을의 모든 필수 주문을 마쳤다 (마을 완료).</summary>
        public readonly bool VillageCompleted;

        /// <summary>이번 완료로 새로 열린 주문.</summary>
        public readonly IReadOnlyList<OrderRow> NewlyOpened;

        public OrderCompletedEvent(string villageId, OrderRow order, int gold, int energy,
            int pctBefore, int pctAfter, bool villageCompleted, IReadOnlyList<OrderRow> newlyOpened)
        {
            VillageId = villageId;
            Order = order;
            GoldGranted = gold;
            EnergyGranted = energy;
            RestorePctGained = order.RestorePct;
            RestorePctBefore = pctBefore;
            RestorePctAfter = pctAfter;
            UnlockGen = order.UnlockGen ?? "";
            VillageCompleted = villageCompleted;
            NewlyOpened = newlyOpened;
        }

        public int OrderNo => Order.OrderNo;
        public bool HasUnlock => !string.IsNullOrEmpty(UnlockGen);
    }

    /// <summary>주문 보상 골드 보정 (M7 수익 증강 gold_up). 증강 서비스가 구현한다. 에너지 보정은 없다.</summary>
    public interface IOrderRewardModifiers
    {
        int ModifyOrderGold(OrderRow order, int baseGold);
    }

    /// <summary>주문 요구 수량 보정 (M7 효율 증강 order_discount). 결과는 OrderService 가 최소 1로 자른다.</summary>
    public interface IOrderRequirementModifiers
    {
        int ModifyRequiredCount(OrderRow order, ItemRef item, int baseCount);
    }

    /// <summary>납품 시 돌려받는 아이템 (M7 효율 증강 return_on_deliver).</summary>
    public interface IDeliverReturnModifiers
    {
        /// <param name="delivered">실제로 낸 아이템 (요구량 감소 반영, 같은 아이템 합산).</param>
        List<ItemCount> GetDeliverReturns(OrderRow order, IReadOnlyList<ItemCount> delivered);
    }

    /// <summary>
    /// 메커닉 M5 주문: 열린 주문 관리, 납품 가능 판정, 납품(보드 아이템 소모), 보상 지급.
    /// 납품 판정은 보드(BoardModel) 위 아이템만 센다 — 마을 인벤토리(M9)의 아이템은 포함하지 않는다.
    /// 보상 양은 orders.csv gold·energy. 골드만 RewardModifiers(증강 gold_up)로 보정한다 (증강은 에너지를 주지 않는다).
    /// </summary>
    public sealed class OrderService
    {
        /// <summary>증강 골드 보정 (M7). null 이면 orders.csv gold 그대로.</summary>
        public IOrderRewardModifiers RewardModifiers { get; set; }

        /// <summary>이 주문을 지금 납품하면 받을 골드 (증강 반영).</summary>
        public int GetRewardGold(OrderRow order)
        {
            if (order == null) return 0;
            int baseGold = Math.Max(0, order.Gold);
            return RewardModifiers != null ? Math.Max(0, RewardModifiers.ModifyOrderGold(order, baseGold)) : baseGold;
        }

        /// <summary>요구 수량 보정 (M7 order_discount). null 이면 orders.csv req 그대로.</summary>
        public IOrderRequirementModifiers RequirementModifiers { get; set; }

        /// <summary>납품 반환 (M7 return_on_deliver). null 이면 돌려받지 않는다.</summary>
        public IDeliverReturnModifiers ReturnModifiers { get; set; }

        /// <summary>납품 반환 아이템을 보드에 놓았다 (칸, 아이템). 연출용.</summary>
        public event Action<Vector2Int, ItemRef> ItemReturned;

        /// <summary>보드가 가득 차 반환 아이템을 놓지 못했다 (놓지 못한 아이템).</summary>
        public event Action<ItemRef> ReturnDropped;

        /// <summary>
        /// 이 주문의 실제 요구 아이템 (같은 아이템 합산, req 순서 유지, order_discount 반영, 최소 1).
        /// 주문 패널 표시와 납품 판정이 모두 이 값을 쓴다.
        /// </summary>
        public List<ItemCount> GetRequirements(OrderRow order)
        {
            var result = new List<ItemCount>();
            if (order == null) return result;
            foreach (var r in order.Req)
            {
                if (r.Count <= 0) continue;
                int i = result.FindIndex(ic => ic.Item.Equals(r.Item));
                if (i >= 0) result[i] = new ItemCount(r.Item, result[i].Count + r.Count);
                else result.Add(r);
            }
            if (RequirementModifiers == null) return result;
            for (int i = 0; i < result.Count; i++)
            {
                int n = RequirementModifiers.ModifyRequiredCount(order, result[i].Item, result[i].Count);
                result[i] = new ItemCount(result[i].Item, Math.Max(1, n));
            }
            return result;
        }

        private readonly BoardModel _board;
        private readonly EnergyService _energy;
        private readonly GoldWallet _gold;

        public OrderProgress Progress { get; }
        public string VillageId => Progress.VillageId;

        /// <summary>주문 완료 (보상 지급 후).</summary>
        public event Action<OrderCompletedEvent> OrderCompleted;

        /// <summary>주문이 새로 열림.</summary>
        public event Action<OrderRow> OrderOpened;

        public OrderService(GameDatabase db, string villageId, BoardModel board, EnergyService energy, GoldWallet gold)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _energy = energy ?? throw new ArgumentNullException(nameof(energy));
            _gold = gold ?? throw new ArgumentNullException(nameof(gold));
            Progress = new OrderProgress(db.Config, villageId, db.GetOrders(villageId))
            {
                GeneratorChainOf = genId => db.GetGenerator(genId)?.ChainId,
            };
            Progress.Opened += o => OrderOpened?.Invoke(o);
        }

        public List<OrderRow> OpenOrders => Progress.OpenOrders;

        /// <summary>마을 시작: 시작 주문을 연다 (마을 1 = 주문 1).</summary>
        public void StartVillage() => Progress.StartVillage();

        /// <summary>보드 위 아이템 수 (생산기 제외).</summary>
        public int CountOnBoard(ItemRef item) =>
            _board.Pieces().Count(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(item));

        /// <summary>요구 아이템 1종이 보드에 요구 수량만큼 있는가 (주문 패널 "보드에 있음" 체크용).</summary>
        public bool HasOnBoard(ItemCount req) => CountOnBoard(req.Item) >= req.Count;

        /// <summary>열린 주문이고 요구 아이템이 모두 보드에 있으면 true ("납품" 버튼 활성).</summary>
        public bool CanDeliver(int orderNo)
        {
            if (Progress.GetStatus(orderNo) != OrderStatus.Open) return false;
            var order = Progress.GetOrder(orderNo);
            return order != null && GetRequirements(order).All(r => CountOnBoard(r.Item) >= r.Count);
        }

        /// <summary>
        /// 납품: 요구 수량만큼 보드에서 아이템을 지우고 골드·에너지를 지급한 뒤 주문을 완료한다.
        /// 같은 아이템이 여러 개면 위 줄 → 왼쪽 칸 순서로 지운다.
        /// </summary>
        public DeliverResult TryDeliver(int orderNo) => TryDeliver(orderNo, out _);

        public DeliverResult TryDeliver(int orderNo, out OrderCompletedEvent completed)
        {
            completed = default;
            if (Progress.GetStatus(orderNo) != OrderStatus.Open) return DeliverResult.NotOpen;
            if (!CanDeliver(orderNo)) return DeliverResult.MissingItems;

            var order = Progress.GetOrder(orderNo);
            var delivered = GetRequirements(order);
            Vector2Int? firstCell = null;
            foreach (var req in delivered)
            {
                var cells = _board.Pieces()
                    .Where(p => p.Value.IsItem && !p.Value.IsBubble && p.Value.Item.Equals(req.Item))
                    .Select(p => p.Key)
                    .Take(req.Count)
                    .ToList();
                foreach (Vector2Int c in cells)
                {
                    if (!firstCell.HasValue) firstCell = c;
                    _board.Remove(c);
                }
            }

            int gold = GetRewardGold(order);
            _gold.Add(gold);
            _energy.Grant(order.Energy);

            int before = Progress.RestorePct;
            var newly = new List<OrderRow>();
            Action<OrderRow> collect = o => newly.Add(o);
            Progress.Opened += collect;
            Progress.Complete(orderNo);
            Progress.Opened -= collect;

            completed = new OrderCompletedEvent(VillageId, order, gold, Math.Max(0, order.Energy),
                before, Progress.RestorePct, Progress.AllCompleted, newly);
            OrderCompleted?.Invoke(completed);

            // 반환은 주문 완료 처리(생산기 해금 배치 등) 뒤에 놓는다 — 해금 생산기가 빈칸을 먼저 쓴다.
            PlaceReturns(order, delivered, firstCell ?? new Vector2Int(_board.Width / 2, _board.Height / 2));
            return DeliverResult.Delivered;
        }

        /// <summary>return_on_deliver: 납품한 칸(첫 아이템 자리)에서 가장 가까운 빈칸부터 놓는다. 빈칸이 없으면 놓지 못한다.</summary>
        private void PlaceReturns(OrderRow order, List<ItemCount> delivered, Vector2Int origin)
        {
            var returns = ReturnModifiers?.GetDeliverReturns(order, delivered);
            if (returns == null) return;
            foreach (var ret in returns)
            {
                for (int i = 0; i < ret.Count; i++)
                {
                    if (_board.TryFindNearestEmpty(origin, out var cell) &&
                        _board.TryPlace(BoardPiece.CreateItem(ret.Item), cell))
                    {
                        ItemReturned?.Invoke(cell, ret.Item);
                    }
                    else
                    {
                        Debug.LogWarning($"[CatMergeTown] 보드가 가득 차 납품 반환 '{ret.Item}' 를 놓지 못했다");
                        ReturnDropped?.Invoke(ret.Item);
                    }
                }
            }
        }
    }
}
