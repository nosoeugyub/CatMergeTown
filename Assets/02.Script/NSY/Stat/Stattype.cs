using System;

namespace RPGStatSystem
{
    /// <summary>
    /// 캐릭터가 가질 수 있는 모든 스탯 타입 정의
    /// </summary>
    public enum StatType
    {
        // 기본 능력치
        Health,           // 체력
        MaxHealth,        // 최대 체력
        Mana,            // 마나
        MaxMana,         // 최대 마나
        Stamina,         // 스태미나
        MaxStamina,      // 최대 스태미나

        // 공격 능력치
        AttackPower,     // 공격력
        MagicPower,      // 마법력
        CriticalRate,    // 치명타 확률
        CriticalDamage,  // 치명타 데미지
        AttackSpeed,     // 공격 속도

        // 방어 능력치
        Defense,         // 방어력
        MagicResistance, // 마법 저항력
        Evasion,         // 회피율

        // 이동 능력치
        MoveSpeed,       // 이동 속도

        // 기타
        Luck,            // 행운
        Experience,      // 경험치
        Level,           // 레벨

        // 추가 타입(쿨타임, 범위)
        AttackCoolDown,  //공격 쿨타임
        InvicibleTime,   //무적 시간(피격 시 적용)

        AttackRange,     //공격 범위

        DeathDuration,  //죽는 모션 지속 시간

    }

    /// <summary>
    /// 스탯 수정자의 타입 (계산 순서 중요)
    /// </summary>
    public enum StatModifierType
    {
        Flat = 100,           // 고정값 (+50)
        PercentAdd = 200,     // 퍼센트 가산 (+20%)
        PercentMult = 300     // 퍼센트 곱연산 (x1.2)
    }
}