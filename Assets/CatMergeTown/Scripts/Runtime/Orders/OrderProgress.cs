using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;

namespace CatMergeTown.Orders
{
    /// <summary>필수 주문 1개의 진행 상태 (M5).</summary>
    public enum OrderStatus
    {
        /// <summary>아직 열리지 않았다.</summary>
        Locked,

        /// <summary>화면에 열려 있다 (납품 대기).</summary>
        Open,

        /// <summary>납품을 마쳤다.</summary>
        Completed,
    }

    /// <summary>
    /// 마을 하나의 필수 주문 진행 상태 모델 (열림·완료).
    /// 열기 규칙: 주문은 order_no 순서로 열린다. 마을 시작 시 openOrdersAtVillageStart 개,
    /// 주문을 완료할 때마다 열린 주문이 open_orders_max 개가 될 때까지 다음 번호를 연다.
    /// 수치는 GameConfig 에서 매번 읽는다.
    /// </summary>
    public sealed class OrderProgress
    {
        private readonly GameConfig _config;
        private readonly List<OrderRow> _orders;
        private readonly Dictionary<int, OrderStatus> _status = new Dictionary<int, OrderStatus>();

        public string VillageId { get; }

        /// <summary>마을의 필수 주문 (order_no 순).</summary>
        public IReadOnlyList<OrderRow> Orders => _orders;

        /// <summary>주문이 새로 열리면 호출된다.</summary>
        public event Action<OrderRow> Opened;

        /// <summary>
        /// 생산기 id → 체인 id (generators.csv). 있으면 "아직 열리지 않은 생산기" 의 재료가 필요한 주문은
        /// 그 생산기를 여는 주문(unlock_gen)을 끝낼 때까지 열지 않는다.
        /// 플레이테스트: 마을 1 주문 4(판자)가 공구 상자를 여는 주문 3 과 동시에 열려 만들 방법이 없었다.
        /// </summary>
        public Func<string, string> GeneratorChainOf { get; set; }

        /// <summary>order 가 아직 열리지 않은 생산기를 기다리는 중인가 (그 생산기를 여는 주문이 완료 전).</summary>
        public bool IsWaitingForGenerator(OrderRow order)
        {
            if (GeneratorChainOf == null || order == null) return false;
            foreach (var other in _orders)
            {
                if (other.OrderNo == order.OrderNo || string.IsNullOrEmpty(other.UnlockGen)) continue;
                if (_status[other.OrderNo] == OrderStatus.Completed) continue;
                string chain = GeneratorChainOf(other.UnlockGen);
                if (string.IsNullOrEmpty(chain)) continue;
                foreach (var req in order.Req)
                    if (req.Item.ChainId == chain) return true;
            }
            return false;
        }

        public OrderProgress(GameConfig config, string villageId, IEnumerable<OrderRow> orders)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            VillageId = villageId;
            _orders = (orders ?? throw new ArgumentNullException(nameof(orders)))
                .OrderBy(o => o.OrderNo).ToList();
            foreach (var o in _orders) _status[o.OrderNo] = OrderStatus.Locked;
        }

        public int OpenOrdersMax => Math.Max(1, _config.openOrdersMax);
        public int OpenOrdersAtStart => Math.Max(1, Math.Min(_config.openOrdersAtVillageStart, OpenOrdersMax));

        public OrderStatus GetStatus(int orderNo) =>
            _status.TryGetValue(orderNo, out var s) ? s : OrderStatus.Locked;

        public OrderRow GetOrder(int orderNo) => _orders.FirstOrDefault(o => o.OrderNo == orderNo);

        /// <summary>열린 주문 (order_no 순).</summary>
        public List<OrderRow> OpenOrders => _orders.Where(o => _status[o.OrderNo] == OrderStatus.Open).ToList();

        public int OpenCount => _orders.Count(o => _status[o.OrderNo] == OrderStatus.Open);
        public int CompletedCount => _orders.Count(o => _status[o.OrderNo] == OrderStatus.Completed);
        public bool AllCompleted => _orders.Count > 0 && CompletedCount == _orders.Count;

        /// <summary>복구율 = 완료한 필수 주문의 restore_pct 합 (M6, 0~100).</summary>
        public int RestorePct =>
            Math.Min(100, _orders.Where(o => _status[o.OrderNo] == OrderStatus.Completed).Sum(o => o.RestorePct));

        /// <summary>마을 시작: 모든 주문을 잠그고 시작 개수만큼 연다.</summary>
        public void StartVillage()
        {
            foreach (var o in _orders) _status[o.OrderNo] = OrderStatus.Locked;
            OpenUpTo(OpenOrdersAtStart);
        }

        /// <summary>
        /// 저장된 상태 복원. 완료·열림 번호를 그대로 쓰고, 열린 주문이 상한을 넘으면 번호가 작은 것만 남긴다.
        /// </summary>
        public void Restore(IEnumerable<int> completed, IEnumerable<int> open)
        {
            foreach (var o in _orders) _status[o.OrderNo] = OrderStatus.Locked;
            if (completed != null)
                foreach (int no in completed)
                    if (_status.ContainsKey(no)) _status[no] = OrderStatus.Completed;
            if (open != null)
                foreach (int no in open.OrderBy(n => n))
                    if (_status.TryGetValue(no, out var s) && s == OrderStatus.Locked && OpenCount < OpenOrdersMax)
                        _status[no] = OrderStatus.Open;
        }

        /// <summary>열린 주문을 완료로 바꾸고 빈자리를 다음 주문으로 채운다. 열려 있지 않으면 false.</summary>
        public bool Complete(int orderNo)
        {
            if (GetStatus(orderNo) != OrderStatus.Open) return false;
            _status[orderNo] = OrderStatus.Completed;
            OpenUpTo(OpenOrdersMax);
            return true;
        }

        public List<int> CompletedOrderNos =>
            _orders.Where(o => _status[o.OrderNo] == OrderStatus.Completed).Select(o => o.OrderNo).ToList();

        public List<int> OpenOrderNos =>
            _orders.Where(o => _status[o.OrderNo] == OrderStatus.Open).Select(o => o.OrderNo).ToList();

        private void OpenUpTo(int target)
        {
            target = Math.Min(target, OpenOrdersMax);
            foreach (var o in _orders)
            {
                if (OpenCount >= target) break;
                if (_status[o.OrderNo] != OrderStatus.Locked) continue;
                if (IsWaitingForGenerator(o)) break; // 순서를 지킨다: 뒤 주문도 대개 같은 재료라 건너뛰지 않는다
                _status[o.OrderNo] = OrderStatus.Open;
                Opened?.Invoke(o);
            }
        }
    }
}
