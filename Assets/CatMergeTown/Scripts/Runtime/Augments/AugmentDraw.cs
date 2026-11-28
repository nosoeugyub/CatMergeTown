using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Common;
using CatMergeTown.Data;
using CatMergeTown.Orders;

namespace CatMergeTown.Augments
{
    /// <summary>
    /// 메커닉 M7 · 레벨 §2 증강 후보 추첨.
    /// 1) 제외: 이번 마을에서 이미 고른 증강, 상한에 걸려 효과가 더 생기지 않는 증강 (AugmentService.HasEffect).
    /// 2) 마을 전용 풀(pool = 이 마을) 중 유효한 후보 = 남은 필수 주문 중 valid_orders 에 든 것이 1개 이상 (valid_orders "*" 는 항상 유효).
    /// 3) 마을 전용 풀에서 먼저 뽑고, 3장이 안 되면 부족한 자리만 대체 풀(pool = fallback)에서 채운다 (대체 증강은 유효성 검사 없음).
    /// 4) 갈래는 가능하면 서로 다르게: 매 자리마다 아직 안 나온 갈래의 후보 중에서 균등 추첨, 그런 후보가 없으면 남은 후보 전체에서 추첨.
    /// 연속 선택은 앞 증강을 Select 한 뒤 다시 Draw 하면 된다 (선택·상한 상태를 매번 새로 읽는다).
    /// 후보가 모두 모자라면 3장보다 적게 돌려준다.
    /// </summary>
    public static class AugmentDraw
    {
        /// <summary>
        /// 남은 필수 주문 = 아직 납품하지 않은 주문 (잠김·열림). OrderProgress 가 없으면 마을의 모든 주문.
        /// </summary>
        public static List<int> RemainingOrderNos(GameDatabase db, string villageId, OrderProgress progress)
        {
            var orders = progress != null ? progress.Orders : (IReadOnlyList<OrderRow>)db.GetOrders(villageId);
            return orders
                .Where(o => progress == null || progress.GetStatus(o.OrderNo) != OrderStatus.Completed)
                .Select(o => o.OrderNo)
                .ToList();
        }

        /// <summary>마을 전용 후보 유효성: 남은 필수 주문 중 valid_orders 에 든 것이 1개 이상. 대체 증강은 항상 true.</summary>
        public static bool IsValidForRemainingOrders(AugmentRow aug, IEnumerable<int> remainingOrderNos)
        {
            if (aug == null) return false;
            if (aug.IsFallback) return true;
            var remaining = remainingOrderNos as ICollection<int> ?? remainingOrderNos?.ToList() ?? new List<int>();
            if (remaining.Count == 0) return false;
            if (aug.AllOrdersValid) return true;
            return aug.ValidOrders.Any(remaining.Contains);
        }

        /// <summary>이번 추첨에 나올 수 있는 마을 전용 후보 (데이터 순서).</summary>
        public static List<AugmentRow> EligibleVillage(GameDatabase db, AugmentService augments, IEnumerable<int> remainingOrderNos)
        {
            var remaining = remainingOrderNos?.ToList() ?? new List<int>();
            return db.GetVillageAugments(augments.VillageId)
                .Where(a => IsEligibleBase(augments, a) && IsValidForRemainingOrders(a, remaining))
                .ToList();
        }

        /// <summary>이번 추첨에 나올 수 있는 대체 후보 (데이터 순서).</summary>
        public static List<AugmentRow> EligibleFallback(GameDatabase db, AugmentService augments) =>
            db.GetFallbackAugments().Where(a => IsEligibleBase(augments, a)).ToList();

        /// <summary>후보를 뽑는다 (기본 3장 = GameConfig.augmentCandidateCount).</summary>
        public static List<AugmentRow> Draw(GameDatabase db, AugmentService augments, IEnumerable<int> remainingOrderNos,
            IRandomSource random, int count)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (augments == null) throw new ArgumentNullException(nameof(augments));
            if (random == null) throw new ArgumentNullException(nameof(random));

            var result = new List<AugmentRow>();
            if (count <= 0) return result;

            var village = EligibleVillage(db, augments, remainingOrderNos);
            var fallback = EligibleFallback(db, augments);

            // 마을 전용 풀 우선 — 이 풀에서 뽑을 수 있는 만큼 뽑는다.
            PickInto(result, village, Math.Min(count, village.Count), random);
            // 부족한 자리만 대체 풀에서.
            PickInto(result, fallback, count - result.Count, random);
            return result;
        }

        private static bool IsEligibleBase(AugmentService augments, AugmentRow a) =>
            a != null && !augments.IsSelected(a.AugId) && augments.HasEffect(a);

        /// <summary>pool 에서 n 장을 뽑아 result 에 더한다. 이미 result 에 있는 갈래는 가능하면 피한다.</summary>
        private static void PickInto(List<AugmentRow> result, List<AugmentRow> pool, int n, IRandomSource random)
        {
            var left = new List<AugmentRow>(pool);
            for (int i = 0; i < n && left.Count > 0; i++)
            {
                var used = new HashSet<AugmentBranch>(result.Select(r => r.Branch));
                var fresh = left.Where(a => !used.Contains(a.Branch)).ToList();
                var from = fresh.Count > 0 ? fresh : left;
                var pick = from[random.Next(from.Count)];
                result.Add(pick);
                left.Remove(pick);
            }
        }
    }
}
