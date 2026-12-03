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
    /// 메커닉 M6 처리 순서 4 / 컨셉 §4 "마을 이동 시 초기화·유지":
    /// 삭제 = 보드 내용물, 주문 진행, 생산기 상태, 마을 인벤토리 내용물, 증강, 남은 리롤.
    /// 유지 = 에너지(상한 초과분 포함), 골드, 구매한 인벤토리 슬롯 수 — 여기서 건드리지 않는다.
    /// 주문 진행은 아직 저장소가 없어 OrderService 인스턴스를 버리는 것으로 지운다 (호출하는 쪽이 참조를 버린다).
    /// </summary>
    public static class VillageDataCleaner
    {
        public static void Clear(VillageDataRefs refs)
        {
            if (refs == null) return;

            // 생산기: 보드 이벤트 구독을 먼저 풀어야 보드를 비울 때 상태가 다시 저장되지 않는다.
            if (refs.Generators != null)
            {
                refs.Generators.Dispose();
                refs.Generators.ClearSaved();
            }
            if (refs.GeneratorStore != null && !string.IsNullOrEmpty(refs.VillageId)) refs.GeneratorStore.Clear(refs.VillageId);

            // 증강·남은 리롤·대기 후보 (마을별 저장본 삭제).
            if (refs.Augments != null) refs.Augments.ClearSaved();
            if (refs.AugmentStore != null && !string.IsNullOrEmpty(refs.VillageId)) refs.AugmentStore.Clear(refs.VillageId);

            // 미션 진행·소멸형 생산기 드롭 수 (12-03). 버블·소멸형 생산기 조각은 아래 보드 비우기로 지워진다.
            if (refs.ExtrasStore != null && !string.IsNullOrEmpty(refs.VillageId)) refs.ExtrasStore.Clear(refs.VillageId);

            // 보드 내용물 (생산기 포함 전부).
            if (refs.Board != null)
                foreach (var cell in refs.Board.Pieces().Select(p => p.Key).ToList())
                    refs.Board.Remove(cell);

            // 마을 인벤토리: 내용물만 삭제, 구매한 슬롯 수 유지 (M9).
            refs.Inventory?.ClearForVillageChange();
        }
    }
}
