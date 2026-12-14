using System;
using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Common;
using CatMergeTown.Data;

namespace CatMergeTown.Orders
{
    /// <summary>
    /// 랜덤 주문 만들기 (12-06 4단계). 이야기 주문(orders.csv)을 다 열었거나 지금 열 수 없을 때 빈자리를 채운다.
    /// - 주민: 이 마을 주민 중 지금 마을에 있는 사람(집을 고쳤거나 집이 없음). 가끔(randomOrderGuestPct) 앞 마을 주민이 손님으로 온다.
    ///   손님은 좋아하는 체인 중 하나라도 보드에 생산기가 있어야 온다 (12-08).
    /// - 같은 주민이 연달아 주문하지 않고, 이미 주문이 열려 있는 주민은 되도록 빼고 고른다.
    /// - 체인: 주민이 좋아하는 체인 중 지금 만들 수 있는 것 (없으면 만들 수 있는 아무 체인).
    /// - 단계: villages.csv random_tiers 범위. 랜덤 주문을 많이 할수록 높은 단계가 섞인다.
    /// - 보상: 필요한 탭 수 기준 (GameConfig randomOrderGold* · randomOrderEnergy*). 골드는 마을 gold_pct 를 곱한다.
    /// </summary>
    public sealed class RandomOrderMaker
    {
        private readonly GameDatabase _db;
        private readonly Dictionary<string, int> _lastLine = new Dictionary<string, int>();

        public string VillageId { get; }

        public IRandomSource Random { get; set; } = new SeededRandom();

        /// <summary>주민이 지금 마을에 있는가 (집을 고쳤거나 집이 없음). null 이면 모두 있다.</summary>
        public Func<string, bool> IsNpcHere { get; set; }

        /// <summary>지금 만들 수 있는 체인 (생산기가 보드에 있다).</summary>
        public Func<IEnumerable<string>> AvailableChains { get; set; }

        public RandomOrderMaker(GameDatabase db, string villageId)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            VillageId = villageId;
        }

        /// <summary>
        /// 랜덤 주문 1개. 만들 수 없으면(주민·체인이 없음) null.
        /// </summary>
        /// <param name="orderNo">새 주문 번호 (이야기 주문 다음 번호부터 늘어난다).</param>
        /// <param name="randomIndex">이 마을에서 몇 번째 랜덤 주문인가 (0부터) — 단계가 조금씩 오른다.</param>
        /// <param name="lastNpc">바로 앞에 열린 주문의 주민 (연속 금지).</param>
        /// <param name="busyNpcs">지금 주문이 열려 있는 주민.</param>
        public OrderRow Make(int orderNo, int randomIndex, string lastNpc, ICollection<string> busyNpcs, IReadOnlyList<OrderRow> open = null)
        {
            var table = _db.NpcOrders;
            if (table == null) return null;
            var chains = (AvailableChains?.Invoke() ?? Enumerable.Empty<string>())
                .Where(c => _db.Items.Any(i => i.ChainId == c)).Distinct().ToList();
            if (chains.Count == 0) return null;

            var npc = PickNpc(table, chains, lastNpc, busyNpcs);
            if (npc == null) return null;

            var village = _db.GetVillage(VillageId);
            int min = village != null ? village.RandomTierMin : 2;
            int max = village != null ? village.RandomTierMax : 4;

            var liked = npc.Likes.Where(chains.Contains).ToList();
            if (liked.Count == 0) liked = chains;
            string chain = liked[Random.Next(liked.Count)];
            int span = Math.Max(0, Math.Min(max - min, randomIndex / 2));
            // V01: 쉬운 주문을 사이에 두고 4단계와 5단계를 소개한다.
            bool intro = VillageId == "V01" && min == 2 && max >= 4 && (chain == "A" || chain == "B");
            int tier = ClampTier(chain, min + Random.Next((intro ? Math.Min(span, 1) : span) + 1));
            if (intro && randomIndex >= 4 && (randomIndex - 4) % 3 == 0)
            {
                int high = 0;
                bool hasFive = false;
                if (open != null)
                    foreach (var current in open)
                    {
                        if (current.Req.Any(r => r.Item.Tier >= 4)) high++;
                        if (current.Req.Any(r => r.Item.Tier >= 5)) hasFive = true;
                    }
                // 전체 대기열의 고단계 주문을 최대 두 건으로 제한한다.
                if (high < 2)
                {
                    int slot = (randomIndex - 4) / 3;
                    bool both = chains.Contains("A") && chains.Contains("B");
                    string preferred = (slot + slot / 4) % 2 == 0 ? "A" : "B";
                    if (liked.Contains(preferred)) chain = preferred;
                    tier = ClampTier(chain, max >= 5 && both && slot % 4 == 3 && !hasFive ? 5 : 4);
                }
            }
            int count = tier <= min + 1 && Random.Next(2) == 1 ? 2 : 1;
            var req = new List<ItemCount> { new ItemCount(new ItemRef(chain, tier), count) };

            var cfg = _db.Config;
            float twoLinePct = cfg != null ? cfg.randomOrderTwoLinePct : 35f;
            var others = chains.Where(c => c != chain).ToList();
            if (randomIndex >= 2 && others.Count > 0 && Random.RollPercent(twoLinePct) && (!intro || tier < 5))
            {
                var otherLiked = others.Where(npc.Likes.Contains).ToList();
                var pool = otherLiked.Count > 0 ? otherLiked : others;
                string chain2 = pool[Random.Next(pool.Count)];
                req.Add(new ItemCount(new ItemRef(chain2, ClampTier(chain2, intro && tier >= 4 ? 2 : min + Random.Next(2))), 1));
            }

            Reward(cfg, req, out int gold, out int energy);
            // 고단계 단일 8/16탭, 혼합 10탭. 기본 에너지 환급에 1을 추가한다.
            if (intro && tier >= 4) energy++;
            if (village != null) gold = village.ScaleGold(gold); // 뒤 마을일수록 골드가 커진다 (건물 비용도 같이)

            var order = new OrderRow
            {
                VillageId = VillageId,
                OrderNo = orderNo,
                NpcId = npc.NpcId,
                Req = req,
                Gold = gold,
                Energy = energy,
                UnlockGen = "",
                IsRandom = true,
            };
            FillLines(table, order);
            return order;
        }

        /// <summary>필요한 탭 수 = 1단계로 환산한 개수 (개수 × 2^(단계-1) 합).</summary>
        public static int TapsFor(IEnumerable<ItemCount> req) => req.Sum(r => r.Count * (1 << Math.Max(0, r.Item.Tier - 1)));

        /// <summary>보상: 골드 = 기본 + 탭 수 × randomOrderGoldPerTap, 에너지 = 기본 + 탭 수 × randomOrderEnergyPerTapPct %.</summary>
        public static void Reward(GameConfig cfg, IEnumerable<ItemCount> req, out int gold, out int energy)
        {
            int taps = TapsFor(req);
            gold = (cfg != null ? cfg.randomOrderGoldBase : 4) + (int)Math.Round(taps * (cfg != null ? cfg.randomOrderGoldPerTap : 2f));
            energy = (cfg != null ? cfg.randomOrderEnergyBase : 1) + (int)Math.Round(taps * (cfg != null ? cfg.randomOrderEnergyPerTapPct : 40f) / 100f);
        }

        private NpcPoolRow PickNpc(NpcOrderTable table, List<string> chains, string lastNpc, ICollection<string> busyNpcs)
        {
            var residents = table.Residents(VillageId).Where(p => IsNpcHere == null || IsNpcHere(p.NpcId)).ToList();
            // 12-08: 손님은 좋아하는 체인의 생산기가 보드에 있을 때만 온다
            var guests = table.Guests(VillageId).Where(p => p.Likes.Any(chains.Contains)).ToList();
            float guestPct = _db.Config != null ? _db.Config.randomOrderGuestPct : 25f;
            var group = guests.Count > 0 && (residents.Count == 0 || Random.RollPercent(guestPct)) ? guests : residents;

            // 화면에 이미 주문이 있는 주민은 고르지 않는다. 바로 앞 주민(연속)은 열린 주문이 하나도 없을 때만 허용.
            bool Free(NpcPoolRow p) => busyNpcs == null || !busyNpcs.Contains(p.NpcId);
            bool nothingOpen = busyNpcs == null || busyNpcs.Count == 0;
            var everyone = residents.Concat(guests).ToList();
            foreach (var candidates in new[]
                     {
                         group.Where(p => Free(p) && p.NpcId != lastNpc),
                         everyone.Where(p => Free(p) && p.NpcId != lastNpc),
                         nothingOpen ? everyone : Enumerable.Empty<NpcPoolRow>(),
                         // 12-14 손님 줄(최대 10명): 주민이 모자라면 이미 줄 선 주민도 또 온다 (가십하버처럼). 바로 앞 주민만 피한다
                         everyone.Where(p => p.NpcId != lastNpc),
                         everyone,
                     })
            {
                var list = candidates.Where(p => table.LinesOf(p.NpcId).Count > 0).ToList();
                if (list.Count > 0) return list[Random.Next(list.Count)];
            }
            return null;
        }

        private int ClampTier(string chain, int tier)
        {
            int top = _db.Items.Where(i => i.ChainId == chain).Select(i => i.Tier).DefaultIfEmpty(1).Max();
            return Math.Max(1, Math.Min(tier, top));
        }

        private void FillLines(NpcOrderTable table, OrderRow order)
        {
            var lines = table.LinesOf(order.NpcId);
            if (lines.Count == 0) return;
            int index = Random.Next(lines.Count);
            if (lines.Count > 1 && _lastLine.TryGetValue(order.NpcId, out int last) && last == index)
                index = (index + 1) % lines.Count; // 같은 주민이 같은 대사를 연달아 하지 않는다
            _lastLine[order.NpcId] = index;
            string item = _db.TryGetItem(order.Req[0].Item, out var row) ? row.Name : order.Req[0].Item.ToString();
            order.RequestText = KoreanJosa.Fill(lines[index].Request, item);
            order.ThanksText = KoreanJosa.Fill(lines[index].Thanks, item);
        }
    }
}
