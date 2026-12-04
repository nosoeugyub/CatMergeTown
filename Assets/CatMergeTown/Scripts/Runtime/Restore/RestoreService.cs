using System;
using System.Collections.Generic;
using CatMergeTown.Data;
using CatMergeTown.Orders;

namespace CatMergeTown.Restore
{
    /// <summary>복구 단계가 바뀜 (M6). 한 번의 납품으로 여러 단계를 넘으면 마지막 단계로 1회만 알린다.</summary>
    public readonly struct RestoreStageChange
    {
        public readonly string VillageId;
        public readonly int FromStage;
        public readonly int ToStage;
        public readonly int RestorePct;

        /// <summary>마지막 단계(복구 후, 100%)로 바뀌었다 = 복구 완료 연출.</summary>
        public readonly bool IsFinal;

        public RestoreStageChange(string villageId, int from, int to, int pct, bool isFinal)
        {
            VillageId = villageId;
            FromStage = from;
            ToStage = to;
            RestorePct = pct;
            IsFinal = isFinal;
        }

        public override string ToString() => $"{VillageId} 복구 단계 {FromStage}→{ToStage} ({RestorePct}%){(IsFinal ? " 완료" : "")}";
    }

    /// <summary>마을 완료 (12-04: 섬 홈 해금 건물을 고쳤다). 마을마다 1회만 발생한다.</summary>
    public readonly struct VillageCompletedEvent
    {
        public readonly string VillageId;

        /// <summary>villages.csv stage_gold·stage_energy (지급은 이 이벤트를 받는 쪽에서 한다).</summary>
        public readonly int StageGold;

        public readonly int StageEnergy;

        public VillageCompletedEvent(string villageId, int stageGold, int stageEnergy)
        {
            VillageId = villageId;
            StageGold = stageGold;
            StageEnergy = stageEnergy;
        }
    }

    /// <summary>마을 완료 골드 보정 (M7 수익 증강 stage_gold_up). 증강 서비스가 구현한다. 에너지 보정은 없다.</summary>
    public interface IStageRewardModifiers
    {
        int ModifyStageGold(string villageId, int baseGold);
    }

    /// <summary>
    /// 마을 완료 (12-04 T-105: 복구율 삭제). 마을 완료 = 섬 홈의 해금 건물(homes.csv role unlock, 마을에서 가장 비싼 건물)을 고쳤다.
    /// 주민 주문은 끝나지 않으므로 주문으로는 끝나지 않는다. 로비가 해금 건물을 고치면 <see cref="CompleteVillage"/> 를 부르고,
    /// 이 서비스가 VillageCompleted 를 1회 보낸다 (VillageCompletionService 가 스테이지 보상·완료 기록·다음 마을 해금).
    /// </summary>
    public sealed class RestoreService : IDisposable
    {
        private readonly VillageRow _village;

        public string VillageId { get; }

        /// <summary>복구 장면 그림 단계 (복구율이 없어 늘 0 = 보드 위 마을 그림 그대로).</summary>
        public int CurrentStage => 0;

        public bool IsVillageCompleted => CompletionRaised;

        /// <summary>마을 완료 이벤트를 이미 보냈다.</summary>
        public bool CompletionRaised { get; private set; }

        /// <summary>증강 완료 골드 보정 (M7). null 이면 villages.csv stage_gold 그대로.</summary>
        public IStageRewardModifiers StageRewardModifiers { get; set; }

        /// <summary>마을 완료 시 받을 골드 (증강 stage_gold_up 반영).</summary>
        public int StageGold
        {
            get
            {
                int baseGold = _village != null ? Math.Max(0, _village.StageGold) : 0;
                return StageRewardModifiers != null
                    ? Math.Max(0, StageRewardModifiers.ModifyStageGold(VillageId, baseGold))
                    : baseGold;
            }
        }

        public event Action<VillageCompletedEvent> VillageCompleted;

        public RestoreService(GameDatabase db, OrderService orders)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (orders == null) throw new ArgumentNullException(nameof(orders));
            VillageId = orders.VillageId;
            _village = db.GetVillage(VillageId);
        }

        public void Dispose() { }

        /// <summary>해금 건물을 고쳤다 → 마을 완료 이벤트 1회. 이미 보냈으면 false.</summary>
        public bool CompleteVillage()
        {
            if (CompletionRaised) return false;
            CompletionRaised = true;
            VillageCompleted?.Invoke(new VillageCompletedEvent(VillageId, StageGold, _village != null ? _village.StageEnergy : 0));
            return true;
        }
    }
}
