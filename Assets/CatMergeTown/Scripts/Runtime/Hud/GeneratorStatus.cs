using CatMergeTown.Generators;

namespace CatMergeTown.Hud
{
    /// <summary>
    /// 생산기 1개의 표시 상태 (메커닉 §5 "생산기: 남은 생산량 표시, 쿨타임 중이면 시계 + 남은 시간"). 순수 → 테스트.
    /// </summary>
    public readonly struct GeneratorStatus
    {
        public readonly string GenId;
        public readonly int Remaining;
        public readonly int Capacity;
        public readonly bool IsCoolingDown;

        /// <summary>12-05: 섬 홈 건물을 아직 안 고쳐 잠긴 생산기.</summary>
        public readonly bool IsLocked;

        /// <summary>쿨타임 남은 게임 초 (쿨타임이 아니면 0).</summary>
        public readonly double CooldownRemainingSec;

        public GeneratorStatus(string genId, int remaining, int capacity, bool coolingDown, double cooldownRemainingSec, bool locked = false)
        {
            IsLocked = locked;
            GenId = genId;
            Remaining = remaining;
            Capacity = capacity;
            IsCoolingDown = coolingDown;
            CooldownRemainingSec = coolingDown ? cooldownRemainingSec : 0d;
        }

        /// <summary>시계 아이콘을 보일지 = 쿨타임 중.</summary>
        public bool ShowClock => IsCoolingDown && !IsLocked;

        /// <summary>표시 글자: 쿨타임 중이면 남은 시간(m:ss), 아니면 남은 생산량/최대 (12-05: "5/5").</summary>
        public string Label => IsLocked ? LockedLabel : IsCoolingDown ? HudFormat.Time(CooldownRemainingSec) : $"{Remaining}/{Capacity}";

        public const string LockedLabel = "잠김";

        /// <summary>서비스에서 읽는다 (쿨타임이 끝났으면 다시 찬 값을 읽는다).</summary>
        public static GeneratorStatus From(GeneratorService service, string genId)
        {
            if (service == null || !service.Has(genId)) return new GeneratorStatus(genId, 0, 0, false, 0d);
            bool cooling = service.IsCoolingDown(genId);
            return new GeneratorStatus(genId, service.GetRemaining(genId), service.GetCapacity(genId), cooling,
                cooling ? service.GetCooldownRemainingSec(genId) : 0d, !service.IsUnlocked(genId));
        }
    }
}
