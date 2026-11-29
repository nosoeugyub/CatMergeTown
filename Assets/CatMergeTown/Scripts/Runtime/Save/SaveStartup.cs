using CatMergeTown.Villages;

namespace CatMergeTown.Save
{
    /// <summary>앱을 켰을 때 시작할 곳.</summary>
    public enum StartLocation
    {
        /// <summary>마을 보드 화면 (저장된 마을 복원 또는 새 마을 시작).</summary>
        Village,

        /// <summary>로비 (마을 완료 후 — M6 "연출 중 앱이 꺼지면 다시 켰을 때 로비로").</summary>
        Lobby,
    }

    /// <summary>시작 계획.</summary>
    public readonly struct StartPlan
    {
        public readonly StartLocation Location;

        /// <summary>Village: 들어갈 마을. Lobby: 다음에 들어갈 마을 (모두 완료했으면 빈 문자열).</summary>
        public readonly string VillageId;

        /// <summary>Village 일 때 저장된 마을 상태(보드 등)를 복원한다. false 면 마을 처음 상태로 시작한다.</summary>
        public readonly bool RestoreSavedVillage;

        /// <summary>이번 시작에서 마저 지운 완료 마을 (없으면 null).</summary>
        public readonly string CleanedVillageId;

        public StartPlan(StartLocation location, string villageId, bool restore, string cleaned)
        {
            Location = location;
            VillageId = villageId ?? "";
            RestoreSavedVillage = restore;
            CleanedVillageId = cleaned;
        }

        public override string ToString() =>
            Location == StartLocation.Lobby
                ? $"로비 시작 (다음 마을 '{VillageId}'{(CleanedVillageId != null ? $", 완료 마을 {CleanedVillageId} 데이터 정리" : "")})"
                : $"마을 {VillageId} {(RestoreSavedVillage ? "저장 복원" : "새로 시작")}";
    }

    /// <summary>
    /// 앱 시작 시 복원 판단 (순수 로직 — EditMode 테스트용).
    /// 1. 완료 기록 후 마을 데이터를 지우기 전에 꺼졌다(삭제 대기) → 마을 데이터를 지우고 로비. 보상은 이미 저장돼 있으므로 다시 주지 않는다.
    /// 2. 진행 중인 마을 저장본이 있고 들어갈 수 있는 마을이다 → 그 마을을 저장본대로 복원.
    /// 3. 이미 완료한 마을이 있다(마을 완료 후 로비에 있다가 꺼짐) → 로비.
    /// 4. 처음 실행 → 현재 마을(첫 마을)을 새로 시작.
    /// </summary>
    public static class SaveStartup
    {
        public static StartPlan Prepare(GameSaveService save, VillageProgressService progress)
        {
            if (save == null) throw new System.ArgumentNullException(nameof(save));
            if (progress == null) throw new System.ArgumentNullException(nameof(progress));

            string cleaned = null;
            if (progress.HasPendingCleanup)
            {
                cleaned = progress.PendingCleanupVillageId;
                save.ClearVillage(cleaned);
                progress.MarkCleanupDone(cleaned);
            }

            var data = save.Data;
            // 완료한 마을의 저장본이 남아 있으면 버린다 (재방문 불가).
            if (data.HasVillage && progress.IsCompleted(data.village.villageId)) save.ClearVillage(data.village.villageId);

            if (cleaned != null) return new StartPlan(StartLocation.Lobby, progress.CurrentVillageId, false, cleaned);

            if (data.HasVillage && data.village.hasBoard && progress.CanEnter(data.village.villageId))
                return new StartPlan(StartLocation.Village, data.village.villageId, true, null);

            // 보드가 없는 반쪽 저장본은 쓰지 않는다 (마을 처음 상태로 시작).
            if (data.HasVillage) save.ClearVillage(data.village.villageId);

            if (progress.CompletedVillageIds.Count > 0 || string.IsNullOrEmpty(progress.CurrentVillageId))
                return new StartPlan(StartLocation.Lobby, progress.CurrentVillageId, false, null);

            return new StartPlan(StartLocation.Village, progress.CurrentVillageId, false, null);
        }
    }
}
