using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;

namespace CatMergeTown.Orders
{
    /// <summary>주문 1개의 진행 상태 (M5).</summary>
    public enum OrderStatus
    {
        /// <summary>아직 한 번도 열리지 않았다.</summary>
        Locked,

        /// <summary>화면에 열려 있다 (납품 대기).</summary>
        Open,

        /// <summary>한 번 이상 납품했고 지금은 열려 있지 않다 (다시 열릴 수 있다).</summary>
        Completed,
    }

    /// <summary>
    /// 마을 하나의 주민 주문 진행 상태 모델 (열림·완료).
    /// 12-04 결정: 주문은 끝나지 않는다. orders.csv 의 주문을 order_no 순서로 열고, 한 바퀴를 다 돌면
    /// 이미 납품한 주문을 다시 연다 (마지막으로 납품한 주문 다음 번호부터). 마을 완료는 섬 홈의 해금 건물이 정한다.
    /// 열 수 없는 주문(주민이 아직 안 왔거나 재료 생산기가 없음 = <see cref="Eligible"/> false)은 건너뛴다.
    /// 수치는 GameConfig 에서 매번 읽는다.
    /// </summary>
    public sealed class OrderProgress
    {
        private readonly GameConfig _config;
        private readonly List<OrderRow> _orders;
        private readonly HashSet<int> _done = new HashSet<int>();
        private readonly List<int> _open = new List<int>();
        private readonly List<OrderRow> _random = new List<OrderRow>();
        private int _lastCompleted;

        /// <summary>
        /// 12-06 4단계: 있으면 이야기 주문을 다 열었거나 열 수 없을 때 빈자리를 랜덤 주문으로 채운다 (납품한 이야기 주문을 다시 열지 않는다).
        /// 랜덤 주문을 만들 수 없으면(주민·체인 없음) 예전처럼 납품한 주문을 다시 연다.
        /// </summary>
        public RandomOrderMaker RandomOrders { get; set; }

        /// <summary>다음 랜덤 주문 번호 (이야기 주문 마지막 번호 + 1 부터).</summary>
        public int NextRandomNo { get; private set; }

        /// <summary>이 마을에서 납품한 랜덤 주문 수.</summary>
        public int RandomDelivered { get; private set; }

        /// <summary>마지막으로 열린 주문의 주민 (같은 주민 연속 금지).</summary>
        public string LastNpcId { get; private set; }

        /// <summary>열려 있는 랜덤 주문.</summary>
        public IReadOnlyList<OrderRow> RandomOpenOrders => _random;

        public string VillageId { get; }

        /// <summary>마을의 주문 (order_no 순).</summary>
        public IReadOnlyList<OrderRow> Orders => _orders;

        /// <summary>주문이 새로 열리면 호출된다.</summary>
        public event Action<OrderRow> Opened;

        /// <summary>
        /// 지금 열 수 있는 주문인가 (주민이 마을에 있고, 재료를 만드는 생산기가 보드에 있다). null 이면 모두 연다.
        /// 보드(BoardScreenController)·QA 자동 플레이가 섬 홈 복구 상태로 채운다 (12-04 T-107).
        /// </summary>
        public Func<OrderRow, bool> Eligible { get; set; }

        /// <summary>
        /// 생산기 id → 체인 id (generators.csv). 있으면 "아직 열리지 않은 생산기" 의 재료가 필요한 주문은
        /// 그 생산기를 여는 주문(unlock_gen)을 끝낼 때까지 열지 않는다.
        /// 플레이테스트: 마을 1 주문 4(판자)가 공구 상자를 여는 주문 3 과 동시에 열려 만들 방법이 없었다.
        /// </summary>
        public Func<string, string> GeneratorChainOf { get; set; }

        /// <summary>order 가 아직 열리지 않은 생산기를 기다리는 중인가 (그 생산기를 여는 주문을 한 번도 납품하지 않았다).</summary>
        public bool IsWaitingForGenerator(OrderRow order)
        {
            if (GeneratorChainOf == null || order == null) return false;
            foreach (var other in _orders)
            {
                if (other.OrderNo == order.OrderNo || string.IsNullOrEmpty(other.UnlockGen)) continue;
                if (_done.Contains(other.OrderNo)) continue;
                string chain = GeneratorChainOf(other.UnlockGen);
                if (string.IsNullOrEmpty(chain)) continue;
                foreach (var req in order.Req)
                    if (req.Item.ChainId == chain) return true;
            }
            return false;
        }

        /// <summary>지금 열 수 있는가 (<see cref="Eligible"/> + 생산기 해금 주문 대기).</summary>
        public bool CanOpen(OrderRow order) =>
            order != null && !IsWaitingForGenerator(order) && (Eligible == null || Eligible(order));

        public OrderProgress(GameConfig config, string villageId, IEnumerable<OrderRow> orders)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
            VillageId = villageId;
            _orders = (orders ?? throw new ArgumentNullException(nameof(orders)))
                .OrderBy(o => o.OrderNo).ToList();
            NextRandomNo = FirstRandomNo;
        }

        private int FirstRandomNo => _orders.Count > 0 ? _orders.Max(o => o.OrderNo) + 1 : 1;

        public int OpenOrdersMax => Math.Max(1, Math.Min(_config.openOrdersMax, SlotRampCap));

        /// <summary>
        /// 12-10 가십하버식 주문 칸 1→2→3: 첫 마을(orderSlotRampVillage)에서는 납품 수에 따라 손님 칸이 늘어난다.
        /// 12-14 성엽님 "손님이 계속 밀려오게, 최대 10명": 3칸을 넘으면 orderSlotMoreEvery 번 납품마다 1칸씩 는다.
        /// 다른 마을은 orderSlotsAtStart 칸에서 시작해 같은 규칙으로 는다.
        /// </summary>
        private int SlotRampCap
        {
            get
            {
                int every = Math.Max(1, _config.orderSlotMoreEvery);
                if (string.IsNullOrEmpty(_config.orderSlotRampVillage) || VillageId != _config.orderSlotRampVillage)
                    return Math.Max(1, _config.orderSlotsAtStart) + DeliveredCount / every;
                if (DeliveredCount >= _config.orderSlot3AfterDeliveries) return 3 + (DeliveredCount - _config.orderSlot3AfterDeliveries) / every;
                return DeliveredCount >= _config.orderSlot2AfterDeliveries ? 2 : 1;
            }
        }
        public int OpenOrdersAtStart => Math.Max(1, Math.Min(_config.openOrdersAtVillageStart, OpenOrdersMax));

        public OrderStatus GetStatus(int orderNo)
        {
            if (_open.Contains(orderNo)) return OrderStatus.Open;
            return _done.Contains(orderNo) ? OrderStatus.Completed : OrderStatus.Locked;
        }

        public OrderRow GetOrder(int orderNo) =>
            _orders.FirstOrDefault(o => o.OrderNo == orderNo) ?? _random.FirstOrDefault(o => o.OrderNo == orderNo);

        private IEnumerable<OrderRow> AllRows => _orders.Concat(_random);

        /// <summary>열린 주문 (order_no 순, 랜덤 주문 포함).</summary>
        public List<OrderRow> OpenOrders => AllRows.Where(o => _open.Contains(o.OrderNo)).OrderBy(o => o.OrderNo).ToList();

        public int OpenCount => _open.Count;

        /// <summary>열린 주문 중 아직 한 번도 납품하지 않은 것을 먼저 (없으면 번호가 가장 작은 열린 주문). 자동 플레이·테스트용.</summary>
        public OrderRow PreferredOpenOrder =>
            OpenOrders.FirstOrDefault(o => !_done.Contains(o.OrderNo)) ?? OpenOrders.FirstOrDefault();

        /// <summary>한 번 이상 납품한 주문 수 (다시 열린 주문도 센다).</summary>
        public int CompletedCount => _done.Count;

        /// <summary>모든 주문을 한 번 이상 납품했다 (기록용 — 마을 완료가 아니다).</summary>
        public bool AllCompleted => _orders.Count > 0 && _done.Count == _orders.Count;

        /// <summary>이번 실행에서 납품한 횟수 (다시 연 주문 포함, 복원 시 = 완료 주문 수).</summary>
        public int DeliveredCount { get; private set; }

        /// <summary>마을 시작: 모든 주문을 잠그고 시작 개수만큼 연다.</summary>
        public void StartVillage()
        {
            _done.Clear();
            _open.Clear();
            _random.Clear();
            _lastCompleted = 0;
            DeliveredCount = 0;
            RandomDelivered = 0;
            NextRandomNo = FirstRandomNo;
            LastNpcId = null;
            OpenUpTo(OpenOrdersAtStart);
        }

        // ───────── 랜덤 주문 저장 (12-06) ─────────

        /// <summary>저장용: 열린 랜덤 주문·다음 번호·마지막 주민·납품 수.</summary>
        public RandomOrderSave ExportRandom()
        {
            var save = new RandomOrderSave { nextNo = NextRandomNo, lastNpc = LastNpcId ?? "", delivered = RandomDelivered };
            foreach (var o in _random) save.open.Add(RandomOrderData.From(o));
            return save;
        }

        /// <summary>저장된 랜덤 주문을 되살린다. <see cref="Restore"/> 보다 먼저 부른다 (열린 번호가 랜덤 주문을 가리킨다).</summary>
        public void RestoreRandom(RandomOrderSave save)
        {
            _random.Clear();
            NextRandomNo = FirstRandomNo;
            RandomDelivered = 0;
            LastNpcId = null;
            if (save == null) return;
            foreach (var d in save.open ?? new List<RandomOrderData>())
            {
                var o = d.ToRow(VillageId);
                if (o != null && GetOrder(o.OrderNo) == null) _random.Add(o);
            }
            NextRandomNo = Math.Max(FirstRandomNo, Math.Max(save.nextNo, _random.Count > 0 ? _random.Max(o => o.OrderNo) + 1 : 0));
            RandomDelivered = Math.Max(0, save.delivered);
            LastNpcId = string.IsNullOrEmpty(save.lastNpc) ? null : save.lastNpc;
        }

        /// <summary>
        /// 저장된 상태 복원. 완료·열림 번호를 그대로 쓰고, 열린 주문이 상한을 넘으면 번호가 작은 것만 남긴다.
        /// 완료이면서 열린 주문(다시 열린 주문)도 그대로 둔다.
        /// </summary>
        public void Restore(IEnumerable<int> completed, IEnumerable<int> open)
        {
            _done.Clear();
            _open.Clear();
            _lastCompleted = 0;
            if (completed != null)
                foreach (int no in completed)
                    if (GetOrder(no) != null) _done.Add(no);
            DeliveredCount = _done.Count + RandomDelivered; // 12-10: 손님 칸 단계(SlotRampCap)가 납품 수를 본다 → 열린 주문보다 먼저
            if (open != null)
                foreach (int no in open.Distinct().OrderBy(n => n))
                    if (GetOrder(no) != null && _open.Count < OpenOrdersMax) _open.Add(no);
            _random.RemoveAll(o => !_open.Contains(o.OrderNo)); // 열려 있지 않은 랜덤 주문은 버린다
            DeliveredCount = _done.Count + RandomDelivered;
        }

        /// <summary>열린 주문을 완료로 바꾸고 빈자리를 다음 주문으로 채운다. 열려 있지 않으면 false.</summary>
        public bool Complete(int orderNo)
        {
            if (!_open.Remove(orderNo)) return false;
            int r = _random.FindIndex(o => o.OrderNo == orderNo);
            if (r >= 0)
            {
                _random.RemoveAt(r); // 랜덤 주문은 납품하면 사라진다
                RandomDelivered++;
            }
            else
            {
                _done.Add(orderNo);
                _lastCompleted = orderNo;
            }
            DeliveredCount++;
            OpenUpTo(OpenOrdersMax);
            return true;
        }

        /// <summary>빈자리를 지금 열 수 있는 주문으로 채운다 (주민이 새로 오거나 생산기가 생긴 뒤). 새로 연 수.</summary>
        public int Refill()
        {
            int before = _open.Count;
            OpenUpTo(OpenOrdersMax);
            return _open.Count - before;
        }

        /// <summary>한 번 이상 납품한 주문 번호 (order_no 순).</summary>
        public List<int> CompletedOrderNos => _orders.Where(o => _done.Contains(o.OrderNo)).Select(o => o.OrderNo).ToList();

        public List<int> OpenOrderNos => OpenOrders.Select(o => o.OrderNo).ToList();

        private void OpenUpTo(int target)
        {
            target = Math.Min(target, OpenOrdersMax);
            // 1) 아직 한 번도 안 연 주문을 순서대로
            foreach (var o in _orders)
            {
                if (_open.Count >= target) return;
                if (_done.Contains(o.OrderNo) || _open.Contains(o.OrderNo) || !CanOpen(o)) continue;
                Open(o);
            }
            // 2) 12-06: 랜덤 주문으로 채운다 (주민 풀·좋아하는 체인·연속 금지)
            if (RandomOrders != null)
            {
                while (_open.Count < target)
                {
                    var open = OpenOrders;
                    var busy = new HashSet<string>(open.Select(o => o.NpcId));
                    var made = RandomOrders.Make(NextRandomNo, RandomDelivered + _random.Count, LastNpcId, busy, open);
                    if (made == null) break;
                    NextRandomNo = made.OrderNo + 1;
                    _random.Add(made);
                    Open(made);
                }
            }
            // 3) 랜덤 주문이 없을 때만: 납품했던 주문을 다시 연다 (마지막 납품 다음 번호부터 돌아가며).
            //    랜덤 모드에서는 주민이 더 없으면 빈자리로 둔다 (같은 주민 주문이 둘 뜨지 않게).
            if (_open.Count >= target || _orders.Count == 0) return;
            if (RandomOrders != null && _open.Count > 0) return;
            int start = _orders.FindIndex(o => o.OrderNo > _lastCompleted);
            if (start < 0) start = 0;
            for (int k = 0; k < _orders.Count && _open.Count < target; k++)
            {
                var o = _orders[(start + k) % _orders.Count];
                if (_done.Contains(o.OrderNo) && !_open.Contains(o.OrderNo) && CanOpen(o)) Open(o);
            }
        }

        private void Open(OrderRow o)
        {
            _open.Add(o.OrderNo);
            LastNpcId = o.NpcId;
            Opened?.Invoke(o);
        }
    }
}
