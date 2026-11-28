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

    /// <summary>마을 완료 (M6: 모든 필수 주문 완료 → 복구율 100%). 마을마다 1회만 발생한다.</summary>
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
    /// 메커닉 M6 마을 복구.
    /// 복구율 = 완료한 필수 주문의 restore_pct 합 (OrderProgress.RestorePct 를 그대로 읽는다 → 따로 누적하지 않아 항상 일치).
    /// 단계 = villages.csv restore_stages (예: 0;40;100) 중 복구율 이하인 마지막 기준의 번호.
    /// 주문 완료(OrderService.OrderCompleted)마다 단계를 다시 판정해, 바뀌면 StageChanged 를,
    /// 모든 필수 주문을 마치면 VillageCompleted 를 1회 보낸다.
    /// </summary>
    public sealed class RestoreService : IDisposable
    {
        private readonly OrderService _orders;
        private readonly OrderProgress _progress;
        private readonly VillageRow _village;
        private readonly List<int> _stages;

        public string VillageId => _progress.VillageId;

        /// <summary>현재 복구율 (0~100).</summary>
        public int RestorePct => _progress.RestorePct;

        /// <summary>단계 기준 복구율 (오름차순). 단계 번호 = 이 목록의 인덱스.</summary>
        public IReadOnlyList<int> StageThresholds => _stages;

        public int StageCount => _stages.Count;
        public int FinalStage => Math.Max(0, _stages.Count - 1);

        /// <summary>지금 보여야 하는 단계 (마지막으로 알린 단계).</summary>
        public int CurrentStage { get; private set; }

        public bool IsVillageCompleted => _progress.AllCompleted;

        /// <summary>마을 완료 이벤트를 이미 보냈다 (또는 완료 상태로 복원되어 다시 보내지 않는다).</summary>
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

        public event Action<RestoreStageChange> StageChanged;
        public event Action<VillageCompletedEvent> VillageCompleted;

        public RestoreService(GameDatabase db, OrderService orders)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            _orders = orders ?? throw new ArgumentNullException(nameof(orders));
            _progress = orders.Progress;
            _village = db.GetVillage(orders.VillageId);
            _stages = new List<int>(_village != null ? _village.RestoreStages : new List<int>());
            _stages.Sort();
            if (_stages.Count == 0) _stages.Add(0); // 데이터 누락 시 단계 1개 (DataValidator 가 오류로 보고)
            SyncSilently();
            _orders.OrderCompleted += OnOrderCompleted;
        }

        public void Dispose() => _orders.OrderCompleted -= OnOrderCompleted;

        /// <summary>복구율 → 단계 번호. 기준 이하인 마지막 단계 (0% 미만이어도 0).</summary>
        public static int StageFor(IReadOnlyList<int> thresholds, int pct)
        {
            int stage = 0;
            if (thresholds == null) return 0;
            for (int i = 0; i < thresholds.Count; i++)
                if (pct >= thresholds[i]) stage = i;
            return stage;
        }

        public int StageForPct(int pct) => StageFor(_stages, pct);

        /// <summary>
        /// 저장 복원·마을 시작 직후 호출: 이벤트 없이 현재 복구율에 맞춰 단계를 맞춘다.
        /// 이미 완료된 마을이면 완료 이벤트를 다시 보내지 않는다 (M6 "보상은 다시 주지 않는다").
        /// </summary>
        public void SyncSilently()
        {
            CurrentStage = StageForPct(RestorePct);
            CompletionRaised = IsVillageCompleted;
        }

        private void OnOrderCompleted(OrderCompletedEvent e)
        {
            int pct = RestorePct;
            int stage = StageForPct(pct);
            if (stage != CurrentStage)
            {
                int from = CurrentStage;
                CurrentStage = stage;
                StageChanged?.Invoke(new RestoreStageChange(VillageId, from, stage, pct, stage == FinalStage && FinalStage > 0));
            }

            if (IsVillageCompleted && !CompletionRaised)
            {
                CompletionRaised = true;
                VillageCompleted?.Invoke(new VillageCompletedEvent(VillageId,
                    StageGold, _village != null ? _village.StageEnergy : 0));
            }
        }
    }
}
