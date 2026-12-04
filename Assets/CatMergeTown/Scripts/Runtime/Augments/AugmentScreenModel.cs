using System.Collections.Generic;
using System.Linq;
using CatMergeTown.Data;
using CatMergeTown.Orders;

namespace CatMergeTown.Augments
{
    /// <summary>증강 카드 1장에 보여줄 내용 (메커닉 §5 증강 화면, 콘텐츠 §2-6).</summary>
    public sealed class AugmentCardInfo
    {
        public string AugId;
        public string Name;

        /// <summary>효과 문구 = augments.csv desc (레벨 §2 증강 표 '효과' 칸 그대로).</summary>
        public string Desc;

        public AugmentBranch Branch;
        public string EffectType;

        /// <summary>영향받는 주문 번호 (valid_orders). AllOrders 면 비어 있다.</summary>
        public List<int> AffectedOrders = new List<int>();

        public bool AllOrders;

        /// <summary>영향받는 주문 표시 (예: "주문 4~6", "주문 4", "모든 주문").</summary>
        public string AffectedOrdersText;

        /// <summary>효과가 쓰이려면 해금돼야 하는데 아직 잠긴 생산기 (requires_gen). 없으면 null.</summary>
        public string LockedGenId;

        /// <summary>"{생산기 이름} 해금 후 적용". 표시할 것이 없으면 빈 문자열.</summary>
        public string LockNote = "";

        public bool HasLockNote => !string.IsNullOrEmpty(LockNote);
    }

    /// <summary>입장 증강 미리보기의 생산기 1개.</summary>
    public sealed class GeneratorPreviewInfo
    {
        public string GenId;
        public string Name;
        public bool Locked;

        /// <summary>잠겨 있으면 해금 주문 번호 (unlock_gen). 시작 배치면 0.</summary>
        public int UnlockOrderNo;

        /// <summary>잠김 표시 문구 (예: "잠김 · 주문 2 후 해금"). 잠기지 않았으면 빈 문자열.</summary>
        public string LockText = "";
    }

    /// <summary>입장 증강 미리보기의 대표 주문 1개.</summary>
    public sealed class OrderPreviewInfo
    {
        public int OrderNo;
        public string NpcId;
        public List<ItemCount> Req = new List<ItemCount>();

        /// <summary>요구 아이템 표시 (예: "이불 ×1, 사과 파이 ×1").</summary>
        public string ReqText;
    }

    /// <summary>입장 증강 화면 상단 "이 마을의 생산기·대표 주문" (컨셉 §2, 레벨 §2).</summary>
    public sealed class EntryPreviewInfo
    {
        public string VillageId;
        public string VillageName;
        public List<GeneratorPreviewInfo> Generators = new List<GeneratorPreviewInfo>();
        public List<OrderPreviewInfo> Orders = new List<OrderPreviewInfo>();
    }

    /// <summary>
    /// 증강 선택 화면(T-016)에 보일 내용을 데이터에서 만든다 (화면 없이 테스트 가능).
    /// - 카드: 이름·효과(desc)·갈래·영향받는 주문(valid_orders)·"해금 후 적용"(requires_gen 이 지금 잠김).
    /// - 입장 미리보기: 이 마을 생산기(시작 배치 + 주문 해금, 잠김 표시)와 대표 주문(villages.csv preview_orders).
    /// 생산기 잠김 = 그 생산기를 해금하는 주문(unlock_gen)이 이 마을에 있고 아직 완료되지 않음.
    /// </summary>
    public static class AugmentScreenModel
    {
        public static string BranchLabel(AugmentBranch branch)
        {
            switch (branch)
            {
                case AugmentBranch.Speed: return "속도";
                case AugmentBranch.Profit: return "수익";
                default: return "효율";
            }
        }

        public static AugmentCardInfo BuildCard(GameDatabase db, string villageId, AugmentRow aug, OrderProgress progress)
        {
            var card = new AugmentCardInfo
            {
                AugId = aug.AugId,
                Name = aug.Name ?? aug.AugId,
                Desc = aug.Desc ?? "",
                Branch = aug.Branch,
                EffectType = aug.EffectType,
                AllOrders = aug.AllOrdersValid,
                AffectedOrders = aug.ValidOrders.Distinct().OrderBy(n => n).ToList(),
            };
            card.AffectedOrdersText = FormatOrders(card.AllOrders, card.AffectedOrders);

            if (!string.IsNullOrEmpty(aug.RequiresGen) && IsGeneratorLocked(db, villageId, aug.RequiresGen, progress))
            {
                card.LockedGenId = aug.RequiresGen;
                var gen = db.GetGenerator(aug.RequiresGen);
                card.LockNote = $"{(gen != null && !string.IsNullOrEmpty(gen.Name) ? gen.Name : aug.RequiresGen)} 해금 후 적용";
            }
            return card;
        }

        public static List<AugmentCardInfo> BuildCards(GameDatabase db, string villageId, IEnumerable<AugmentRow> candidates,
            OrderProgress progress) =>
            (candidates ?? Enumerable.Empty<AugmentRow>()).Where(a => a != null)
            .Select(a => BuildCard(db, villageId, a, progress)).ToList();

        /// <summary>"모든 주문" / "주문 4" / "주문 4~6" / "주문 1, 3~4".</summary>
        public static string FormatOrders(bool all, IList<int> orderNos)
        {
            if (all) return "모든 주문";
            if (orderNos == null || orderNos.Count == 0) return "";
            var sorted = orderNos.Distinct().OrderBy(n => n).ToList();
            var parts = new List<string>();
            int start = sorted[0], prev = sorted[0];
            for (int i = 1; i <= sorted.Count; i++)
            {
                if (i < sorted.Count && sorted[i] == prev + 1)
                {
                    prev = sorted[i];
                    continue;
                }
                parts.Add(start == prev ? start.ToString() : $"{start}~{prev}");
                if (i < sorted.Count) start = prev = sorted[i];
            }
            return "주문 " + string.Join(", ", parts);
        }

        /// <summary>
        /// 생산기가 지금 잠겼는가: 이 마을에서 그 생산기를 해금하는 주문이 있고 아직 완료되지 않음.
        /// 시작 배치 생산기·해금 주문이 없는 생산기는 잠기지 않은 것으로 본다. progress 가 null 이면 마을 시작 상태(주문 완료 없음).
        /// </summary>
        public static bool IsGeneratorLocked(GameDatabase db, string villageId, string genId, OrderProgress progress)
        {
            if (db == null || string.IsNullOrEmpty(genId)) return false;
            var village = db.GetVillage(villageId);
            if (village != null && village.BoardLayout.Any(p => p.GenId == genId)) return false;
            // 12-04: 섬 홈 집 건물 생산기 — 그 집을 고치기 전엔 잠김
            var house = db.Homes != null ? db.Homes.GetVillage(villageId).FirstOrDefault(r => r.GenId == genId) : null;
            if (house != null) return !HomeProgress.DoneForBoard(villageId).Contains(house.TaskId);
            var unlock = db.GetUnlockOrder(villageId, genId);
            if (unlock == null) return false;
            return progress == null || progress.GetStatus(unlock.OrderNo) != OrderStatus.Completed;
        }

        public static EntryPreviewInfo BuildEntryPreview(GameDatabase db, string villageId, OrderProgress progress)
        {
            var village = db.GetVillage(villageId);
            var info = new EntryPreviewInfo
            {
                VillageId = villageId,
                VillageName = village != null && !string.IsNullOrEmpty(village.Name) ? village.Name : villageId,
            };

            // 생산기: 시작 배치 → 주문 해금 순 (AugmentService.VillageGenerators 와 같은 순서)
            var genIds = new List<string>();
            if (village != null) genIds.AddRange(village.BoardLayout.Select(p => p.GenId));
            genIds.AddRange(db.GetOrders(villageId).Where(o => !string.IsNullOrEmpty(o.UnlockGen)).Select(o => o.UnlockGen));
            if (db.Homes != null) genIds.AddRange(db.Homes.AllHouseGenerators(villageId)); // 12-04 섬 홈 집 건물 생산기
            foreach (var id in genIds.Where(id => !string.IsNullOrEmpty(id)).Distinct())
            {
                var gen = db.GetGenerator(id);
                if (gen == null) continue;
                bool locked = IsGeneratorLocked(db, villageId, id, progress);
                var unlock = db.GetUnlockOrder(villageId, id);
                int unlockNo = unlock != null && (village == null || village.BoardLayout.All(p => p.GenId != id)) ? unlock.OrderNo : 0;
                info.Generators.Add(new GeneratorPreviewInfo
                {
                    GenId = id,
                    Name = string.IsNullOrEmpty(gen.Name) ? id : gen.Name,
                    Locked = locked,
                    UnlockOrderNo = unlockNo,
                    LockText = !locked ? "" : unlockNo > 0 ? $"잠김 · 주문 {unlockNo} 후 해금" : "잠김 · 섬 홈 집을 고치면 해금",
                });
            }

            // 대표 주문 (preview_orders)
            if (village != null)
            {
                foreach (int no in village.PreviewOrders.Distinct())
                {
                    var order = db.GetOrder(villageId, no);
                    if (order == null) continue;
                    info.Orders.Add(new OrderPreviewInfo
                    {
                        OrderNo = no,
                        NpcId = order.NpcId,
                        Req = new List<ItemCount>(order.Req),
                        ReqText = FormatItems(db, order.Req),
                    });
                }
            }
            return info;
        }

        /// <summary>"이불 ×1, 사과 파이 ×1".</summary>
        public static string FormatItems(GameDatabase db, IEnumerable<ItemCount> items) =>
            string.Join(", ", (items ?? Enumerable.Empty<ItemCount>()).Select(ic =>
                $"{(db.TryGetItem(ic.Item, out var row) && !string.IsNullOrEmpty(row.Name) ? row.Name : ic.Item.ToString())} ×{ic.Count}"));
    }
}
