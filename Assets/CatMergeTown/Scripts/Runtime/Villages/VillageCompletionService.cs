using System;
using System.Linq;
using CatMergeTown.Augments;
using CatMergeTown.Board;
using CatMergeTown.Economy;
using CatMergeTown.Energy;
using CatMergeTown.Generators;
using CatMergeTown.Inventory;
using CatMergeTown.Restore;

namespace CatMergeTown.Villages
{
    /// <summary>마을 완료 처리 결과 (완료 화면·로비 연출용).</summary>
    public readonly struct VillageCompletionResult
    {
        public readonly string VillageId;
        public readonly int StageGoldGranted;
        public readonly int StageEnergyGranted;

        /// <summary>새로 해금된 다음 마을 (없으면 null = "다음 마을은 준비 중").</summary>
        public readonly string NextVillageId;

        public VillageCompletionResult(string villageId, int gold, int energy, string next)
        {
            VillageId = villageId;
            StageGoldGranted = gold;
            StageEnergyGranted = energy;
            NextVillageId = next;
        }

        public bool HasNextVillage => !string.IsNullOrEmpty(NextVillageId);
    }

    /// <summary>
    /// 메커닉 M6 마을 완료 처리 순서 1: 마지막 납품 → (아이템 차감·주문 보상은 OrderService 가 이미 처리)
    /// 스테이지 보상 지급(villages.csv stage_gold·stage_energy, 골드는 증강 stage_gold_up 반영 값) → 완료 기록·다음 마을 해금 저장.
    /// 완료한 마을은 다시 처리하지 않는다 (보상 1회, 앱 재시작 후에도 다시 주지 않음).
    /// </summary>
    public sealed class VillageCompletionService : IDisposable
    {
        private readonly VillageProgressService _progress;
        private readonly GoldWallet _gold;
        private readonly EnergyService _energy;
        private RestoreService _restore;

        /// <summary>완료 처리(보상·기록·해금)가 끝났다. 이어서 복구 완료 연출 → 로비 → 마을 데이터 삭제.</summary>
        public event Action<VillageCompletionResult> Completed;

        public VillageCompletionService(VillageProgressService progress, GoldWallet gold, EnergyService energy)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _gold = gold ?? throw new ArgumentNullException(nameof(gold));
            _energy = energy ?? throw new ArgumentNullException(nameof(energy));
        }

        public VillageProgressService Progress => _progress;

        /// <summary>복구 서비스의 마을 완료 이벤트에 연결한다 (마을마다 1개).</summary>
        public void Attach(RestoreService restore)
        {
            Detach();
            _restore = restore;
            if (_restore != null) _restore.VillageCompleted += OnVillageCompleted;
        }

        public void Detach()
        {
            if (_restore != null) _restore.VillageCompleted -= OnVillageCompleted;
            _restore = null;
        }

        public void Dispose() => Detach();

        private void OnVillageCompleted(VillageCompletedEvent e) => TryComplete(e, out _);

        /// <summary>완료 처리. 이미 완료 기록이 있는 마을이면 false (보상을 다시 주지 않는다).</summary>
        public bool TryComplete(VillageCompletedEvent e, out VillageCompletionResult result)
        {
            result = default;
            if (string.IsNullOrEmpty(e.VillageId) || _progress.IsCompleted(e.VillageId)) return false;

            int gold = Math.Max(0, e.StageGold);
            int energy = Math.Max(0, e.StageEnergy);
            _gold.Add(gold);
            _energy.Grant(energy); // 상한을 넘어도 깎지 않는다 (M4)
            _progress.RecordCompletion(e.VillageId, out string next);

            result = new VillageCompletionResult(e.VillageId, gold, energy, next);
            Completed?.Invoke(result);
            return true;
        }
    }

    /// <summary>마을 데이터 묶음 (삭제 대상). 없는 항목은 null 로 둔다.</summary>
    public sealed class VillageDataRefs
    {
        public string VillageId;
        public BoardModel Board;
        public VillageInventory Inventory;
        public GeneratorService Generators;
        public AugmentService Augments;

        /// <summary>서비스 없이 저장본만 지울 때 (앱 재시작 후 삭제 대기 처리).</summary>
        public IGeneratorStateStore GeneratorStore;

        public IAugmentStateStore AugmentStore;

        /// <summary>미션 진행·소멸형 생산기 드롭 수 (12-03).</summary>
        public Extras.ILevelExtrasStateStore ExtrasStore;
    }

    /// <summary>
    /// 메커닉 M6 처리 순서 4 — 마을을 떠날 때 지우는 것: 주문 진행, 미션 진행, 증강, 남은 리롤.
    /// 12-06: 보드는 게임 전체 1개라 보드 내용물·잠긴 칸·생산기 상태·인벤토리 내용물은 지우지 않고 다음 마을로 이어진다.
    /// 유지 = 에너지(상한 초과분 포함), 골드, 구매한 인벤토리 슬롯 수, 보드·생산기·인벤토리.
    /// 주문 진행은 호출하는 쪽이 OrderStore 를 지우고 OrderService 참조를 버린다.
    /// </summary>
    public static class VillageDataCleaner
    {
        public static void Clear(VillageDataRefs refs)
        {
            if (refs == null) return;

            // 생산기: 상태는 지우지 않는다. 보드 이벤트 구독만 푼다 (다음 마을 연결 때 저장본에서 다시 만든다).
            refs.Generators?.Dispose();

            // 증강·남은 리롤·대기 후보 (마을별 저장본 삭제).
            if (refs.Augments != null) refs.Augments.ClearSaved();
            if (refs.AugmentStore != null && !string.IsNullOrEmpty(refs.VillageId)) refs.AugmentStore.Clear(refs.VillageId);

            // 미션 진행·소멸형 생산기 드롭 수 (12-03).
            if (refs.ExtrasStore != null && !string.IsNullOrEmpty(refs.VillageId)) refs.ExtrasStore.Clear(refs.VillageId);
        }
    }
}
