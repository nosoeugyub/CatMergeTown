
public static class GlobalEnum
{
    #region 효과음 Enum
    public enum SoundState
    {
        None = 0,

        //수확 관련 사운드
        //Crop, Seed, Water

        //전투 관련 사운드

        //공격
        Sword_Slash = 30,
        Fire_Ball = 31,
        Damaging_Field = 32,
        //asdf

        //피격
        Hit = 40,


        Heal = 50,
        Death = 51,
        Boss_Appear = 100,
        Boss_Attack = 110,

        //기타 사운드(UI)
        Btn_Clicked = 200,

        Stage_Clear = 300,
        Stage_Fail = 301,


    }

    public enum SoundType
    {
        None = 0,
        UI_Click,
        UI_Confirm,
        Player_LevelUp,
        BGM_Battle_01
    }



    #endregion

    #region 기타 전투 관련 Enum
    public enum WeaponType
    {
        None = 0,
        Melee = 1,
        Ranged = 2,
        AoE = 3,
        Buff = 4,
    }

    public enum HitEffectPriority
    {
        Low = 0,
        Normal = 10,
        High = 20,
        Critical = 30,
        Fatal = 40
    }

    [System.Flags]
    public enum BossState
    {
        None = 0,
        LeaveAttackRange = 1 << 0,  // 공격 범위 이탈
        Hit = 1 << 1,               // 피격
        ChaseFail = 1 << 2,         // 추적 실패
        PhaseChange = 1 << 3,       // 페이즈 전환 요청
        CrowdControl = 1 << 4,      // CC기(기절 등)
        Dead = 1 << 5,              // 사망
        All = ~0
    }

    public enum HitAnchorType
    {
        Head,
        Center,
        Feet
    }
    #endregion
}