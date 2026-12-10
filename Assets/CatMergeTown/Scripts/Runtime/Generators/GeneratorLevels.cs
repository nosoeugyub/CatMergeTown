namespace CatMergeTown.Generators
{
    /// <summary>
    /// 생산기 머지 업그레이드 (4차, 12-08 확정). 같은 생산기 사본 = 공통 생산기 조각(재료 보관함)으로 레벨을 올린다.
    /// - 레벨 1~5. 다음 레벨에 필요한 조각 = 그 레벨 사본 값 (1→2: 1개, 2→3: 2개, 3→4: 4개, 4→5: 8개).
    /// - 효과: 충전 +2/레벨 (10·12·14·16·18), Lv3 부터 10% 확률로 2단계, Lv4 부터 쿨타임 -10%, Lv5(왕관) 20% 확률로 2단계.
    /// - 쿨타임 감소·확률 출력은 증강과 합쳐 GameConfig 상한(cap_cooldown_down·cap_bonus_output)에서 자른다.
    /// 레벨은 게임 전체 생산기 상태에 저장돼 하우징으로 이사해도, 앞 체인을 다시 쓰는 마을에서도 그대로 이어진다.
    /// </summary>
    public static class GeneratorLevels
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 5;

        /// <summary>재료 보관함의 공통 생산기 조각 ID.</summary>
        public const string PieceMaterialId = "gen_piece";

        /// <summary>레벨 1 오를 때마다 늘어나는 충전량.</summary>
        public const int CapacityPerLevel = 2;

        /// <summary>저장값 0(레벨이 없던 옛 저장본)은 1 로 본다.</summary>
        public static int Clamp(int level) => level < MinLevel ? MinLevel : level > MaxLevel ? MaxLevel : level;

        public static bool IsMax(int level) => Clamp(level) >= MaxLevel;

        /// <summary>다음 레벨에 필요한 조각 수. 최고 레벨이면 0.</summary>
        public static int PiecesToNext(int level) => IsMax(level) ? 0 : 1 << (Clamp(level) - 1);

        /// <summary>레벨 1 → level 까지 쓴 조각 합 (1·3·7·15).</summary>
        public static int TotalPiecesTo(int level) => (1 << (Clamp(level) - 1)) - 1;

        /// <summary>
        /// 12-11 남은 작업 4-2 측정용 (D2 "업그레이드 확률형"): 켜면 레벨이 충전량을 늘리지 않고 2단계 확률만 올린다
        /// (Lv2 10% · Lv3 20% · Lv4 30% · Lv5 40%, 쿨타임 감소는 그대로). 게임은 늘 꺼져 있다 — 측정 테스트만 켠다.
        /// </summary>
        public static bool ProbabilityUpgradeForMeasure { get; set; }

        public static int CapacityBonus(int level) => ProbabilityUpgradeForMeasure ? 0 : CapacityPerLevel * (Clamp(level) - 1);

        public static float CooldownDownPct(int level) => Clamp(level) >= 4 ? 10f : 0f;

        public static float BonusOutputPct(int level) => ProbabilityUpgradeForMeasure ? 10f * (Clamp(level) - 1) : Clamp(level) >= 5 ? 20f : Clamp(level) >= 3 ? 10f : 0f;

        /// <summary>팝업 한 줄 설명 (예: "충전 14 · 2단계 10%").</summary>
        public static string Describe(int level, int baseCapacity)
        {
            int l = Clamp(level);
            string s = $"충전 {baseCapacity + CapacityBonus(l)}";
            if (CooldownDownPct(l) > 0f) s += $" · 쿨타임 -{CooldownDownPct(l):0}%";
            if (BonusOutputPct(l) > 0f) s += $" · 2단계 {BonusOutputPct(l):0}%";
            return s;
        }
    }
}
