using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Orders;
using UnityEngine;

namespace CatMergeTown.Augments
{
    /// <summary>증강 선택 요청 1건 = 충족한 등장 기준 1개 (villages.csv augment_thresholds 의 한 항목).</summary>
    public readonly struct AugmentRequest
    {
        public readonly string VillageId;

        /// <summary>augment_thresholds 안의 순서 번호 (0부터).</summary>
        public readonly int ThresholdIndex;

        public readonly AugmentThreshold Threshold;

        /// <summary>이 마을에서 몇 번째 증강 선택인가 (1부터).</summary>
        public readonly int Sequence;

        public AugmentRequest(string villageId, int thresholdIndex, AugmentThreshold threshold, int sequence)
        {
            VillageId = villageId;
            ThresholdIndex = thresholdIndex;
            Threshold = threshold;
            Sequence = sequence;
        }

        /// <summary>입장 증강 (입장 증강 화면은 생산기·대표 주문 미리보기를 함께 보여준다 — 컨셉 §2).</summary>
        public bool IsEntry => Threshold.Kind == AugmentTriggerKind.Entry;

        public override string ToString() => $"{VillageId} 증강 선택 #{Sequence} ({Threshold.Kind}:{Threshold.Value})";
    }

    /// <summary>
    /// 메커닉 M7 증강 등장 시점 (T-015) — 증강 선택 요청 큐.
    /// 등장 기준은 villages.csv augment_thresholds 에서 읽는다 (예: V01 = after_order:1;special:1;special:2, V02 = entry;special:1;special:2).
    /// - entry: EnterVillage() (마을 입장 직후, 보드 조작 전) 에 충족.
    /// - after_order:n: 주문 n 납품 직후 충족 (첫 마을 튜토리얼 후).
    /// - special:n: 섬 홈에서 스페셜 가구·특이 건물(매우 어려움)을 n개째 수리했으면 다음 입장 때 충족 (12-03 결정, 현재 규칙).
    /// - n(%): 복구율이 n 이상이 되는 순간 충족 (예전 규칙). 각 기준은 마을당 1회만 충족한다.
    /// 한 번에 여러 기준을 넘기면 데이터 순서대로 모두 큐에 넣고 차례대로 연다 (컨셉 §2).
    /// 후보는 요청이 큐 맨 앞이 되어 열릴 때(OpenCurrent) 뽑으므로, 연속 선택의 다음 후보는 앞 선택을 적용한 뒤 뽑힌다 (M7).
    /// 마을당 선택 횟수 = 기준 개수 (= 입장/튜토리얼 1 + 마을의 스페셜 수).
    /// 큐 상태(충족한 기준·처리한 수)는 AugmentService 상태에 같이 저장된다.
    /// </summary>
    public sealed class AugmentTriggerService : IDisposable
    {
        private readonly GameDatabase _db;
        private readonly OrderService _orders;
        private readonly AugmentService _augments;
        private readonly List<AugmentThreshold> _thresholds;

        /// <summary>
        /// 마을 ID → 그 마을에서 수리를 마친 스페셜 가구·특이 건물 수 (special:n 기준용, 12-03).
        /// 섬 홈(LobbyQuestLayer)이 연결한다. 스페셜 수리는 보드 밖(섬 지도)에서 일어나므로
        /// 다음 보드 입장(EnterVillage) 때 따라잡아 증강 선택을 연다. 연결 전이면 0개로 본다.
        /// </summary>
        public static Func<string, int> SpecialRepairCounter;

        /// <summary>이 마을에서 수리를 마친 스페셜 수.</summary>
        public static int SpecialRepairsDone(string villageId)
        {
            if (SpecialRepairCounter == null || string.IsNullOrEmpty(villageId)) return 0;
            try { return Math.Max(0, SpecialRepairCounter(villageId)); }
            catch (Exception e) { Debug.LogException(e); return 0; }
        }

        public string VillageId => _augments.VillageId;

        /// <summary>이 마을의 등장 기준 (데이터 순서).</summary>
        public IReadOnlyList<AugmentThreshold> Thresholds => _thresholds;

        /// <summary>이 마을의 증강 선택 횟수 (= 기준 개수).</summary>
        public int TotalRequests => _thresholds.Count;

        /// <summary>선택을 마친 횟수.</summary>
        public int ResolvedCount => _augments.ResolvedRequestCount;

        /// <summary>충족했지만 아직 선택하지 않은 요청 수.</summary>
        public int PendingCount => _augments.TriggeredThresholds.Count - _augments.ResolvedRequestCount;

        /// <summary>증강 선택 화면이 열려 있어야 한다 (보드 조작을 막는다).</summary>
        public bool HasPendingRequest => PendingCount > 0;

        /// <summary>
        /// 요청이 큐 맨 앞이 되어 선택 화면을 열어야 한다.
        /// 받은 쪽은 OpenCurrent 로 후보를 받아 화면을 띄우고, 고르면 Choose 를 부른다.
        /// </summary>
        public event Action<AugmentRequest> RequestOpened;

        /// <summary>요청 1건의 선택이 끝났다 (선택한 aug_id, 후보가 없어 건너뛰었으면 null).</summary>
        public event Action<AugmentRequest, string> RequestResolved;

        /// <summary>
        /// 증강 화면에 후보를 보여줬다 (요청, 후보 aug_id 표시 순서, 리롤로 새로 뽑았는가) — 테스트 로그(T-027)용.
        /// OpenCurrent 는 저장된 후보를 다시 돌려줄 때도 보낸다 (받는 쪽이 같은 화면인지 가린다).
        /// </summary>
        public event Action<AugmentRequest, IReadOnlyList<string>, bool> CandidatesPresented;

        /// <summary>
        /// 행운 카드(증강)가 켜져 있다 (GameConfig.augmentsEnabled). 12-10: 30명 테스트 피드백으로 끔.
        /// 꺼져 있으면 증강 기준이 없는 마을처럼 동작한다 — 3택1 화면이 안 열리고, 장착 카드 효과도 없다. 코드·데이터는 그대로.
        /// </summary>
        public static bool IsEnabled(GameDatabase db) => db?.Config == null || db.Config.augmentsEnabled;

        public AugmentTriggerService(GameDatabase db, OrderService orders, AugmentService augments)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _orders = orders ?? throw new ArgumentNullException(nameof(orders));
            _augments = augments ?? throw new ArgumentNullException(nameof(augments));
            var village = db.GetVillage(augments.VillageId);
            _thresholds = village != null && IsEnabled(db) ? new List<AugmentThreshold>(village.AugmentThresholds) : new List<AugmentThreshold>();
            _orders.OrderCompleted += OnOrderCompleted;
        }

        public void Dispose() => _orders.OrderCompleted -= OnOrderCompleted;

        /// <summary>큐 맨 앞 요청. 없으면 false.</summary>
        public bool TryGetCurrent(out AugmentRequest request)
        {
            request = default;
            if (!HasPendingRequest) return false;
            int seq = _augments.ResolvedRequestCount;
            int index = _augments.TriggeredThresholds[seq];
            if (index >= _thresholds.Count) return false;
            request = new AugmentRequest(VillageId, index, _thresholds[index], seq + 1);
            return true;
        }

        /// <summary>
        /// 마을 입장 직후(주문 시작 뒤, 보드 조작 전) 호출한다.
        /// entry 기준을 충족시키고, 저장 복원 등으로 이미 지난 주문·스페셜 수리 기준도 따라잡는다.
        /// 대기 중 요청이 있으면(저장된 화면 포함) 맨 앞 요청으로 RequestOpened 를 보낸다.
        /// </summary>
        public void EnterVillage()
        {
            var completed = new HashSet<int>(_orders.Progress.CompletedOrderNos);
            int specials = SpecialRepairsDone(VillageId);
            for (int i = 0; i < _thresholds.Count; i++)
            {
                var th = _thresholds[i];
                bool met = th.Kind == AugmentTriggerKind.Entry
                           || (th.Kind == AugmentTriggerKind.AfterOrder && completed.Contains(th.Value))
                           || (th.Kind == AugmentTriggerKind.SpecialRepair && specials >= th.Value);
                if (met) _augments.MarkThresholdTriggered(i);
            }
            RaiseCurrent();
        }

        /// <summary>
        /// 섬 홈에서 증강 건물을 고치고 같은 마을 보드로 돌아왔다 (보드는 다시 시작하지 않는다) →
        /// special:n 기준만 따라잡아 새 요청이 생기면 연다. 새 요청이 생겼으면 true. (12-06)
        /// </summary>
        public bool CatchUpSpecialRepairs()
        {
            bool wasPending = HasPendingRequest;
            bool added = false;
            int specials = SpecialRepairsDone(VillageId);
            for (int i = 0; i < _thresholds.Count; i++)
            {
                var th = _thresholds[i];
                if (th.Kind == AugmentTriggerKind.SpecialRepair && specials >= th.Value && _augments.MarkThresholdTriggered(i)) added = true;
            }
            if (added && !wasPending) RaiseCurrent();
            return added;
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            bool wasPending = HasPendingRequest;
            bool added = false;
            for (int i = 0; i < _thresholds.Count; i++)
            {
                var th = _thresholds[i];
                bool met = th.Kind == AugmentTriggerKind.AfterOrder && e.OrderNo == th.Value;
                if (met && _augments.MarkThresholdTriggered(i)) added = true;
            }
            if (added && !wasPending) RaiseCurrent();
        }

        /// <summary>
        /// 맨 앞 요청의 후보를 돌려준다. 저장된 후보가 있으면 다시 뽑지 않는다 (메커닉 §저장).
        /// 뽑을 후보가 하나도 없으면 그 요청을 건너뛰고(RequestResolved, null) 빈 목록을 돌려준다.
        /// </summary>
        public List<AugmentRow> OpenCurrent(IRandomSource random)
        {
            if (!TryGetCurrent(out var request)) return new List<AugmentRow>();
            var candidates = _augments.DrawCandidates(RemainingOrderNos(), random);
            if (candidates.Count == 0)
            {
                Debug.LogWarning($"[CatMergeTown] {request}: 뽑을 증강 후보가 없어 건너뛴다");
                Resolve(request, null);
            }
            else
            {
                CandidatesPresented?.Invoke(request, candidates.Select(a => a.AugId).ToList(), false);
            }
            return candidates;
        }

        /// <summary>맨 앞 요청의 후보를 리롤한다 (마을당 rerollPerVillage 회).</summary>
        public bool TryReroll(IRandomSource random, out List<AugmentRow> candidates, bool paid = false)
        {
            candidates = new List<AugmentRow>();
            if (!TryGetCurrent(out var request)) return false;
            if (!_augments.TryReroll(RemainingOrderNos(), random, out candidates, paid)) return false;
            CandidatesPresented?.Invoke(request, candidates.Select(a => a.AugId).ToList(), true);
            return true;
        }

        /// <summary>
        /// 맨 앞 요청에서 증강 1개를 고른다. 후보(OpenCurrent 로 받은 것) 안에서만 고를 수 있다.
        /// 고르면 효과가 바로 적용되고, 다음 요청이 있으면 RequestOpened 를 보낸다 (다음 후보는 그 뒤 OpenCurrent 에서 뽑는다).
        /// </summary>
        public AugmentSelectResult Choose(string augId)
        {
            if (!TryGetCurrent(out var request)) return AugmentSelectResult.NoRequest;
            if (augId == null || !_augments.PendingCandidateIds.Contains(augId)) return AugmentSelectResult.NotCandidate;
            var result = _augments.Select(augId);
            if (result == AugmentSelectResult.Selected) Resolve(request, augId);
            return result;
        }

        private void Resolve(AugmentRequest request, string augId)
        {
            _augments.ClearPendingCandidates();
            _augments.MarkRequestResolved();
            RequestResolved?.Invoke(request, augId);
            RaiseCurrent();
        }

        private void RaiseCurrent()
        {
            if (TryGetCurrent(out var next)) RequestOpened?.Invoke(next);
        }

        private List<int> RemainingOrderNos() => AugmentDraw.RemainingOrderNos(_db, VillageId, _orders.Progress);
    }
}
