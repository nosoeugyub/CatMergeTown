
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

    #region 전투 관련 Enum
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
        None = 0,
        Low = 10,
        Normal = 20,
        High = 30,
        Critical = 40,
        Fatal = 50
    }

    [System.Flags] // 여러 개를 중복 선택할 수 있게 해주는 속성
    public enum HitParticleType
    {
        None = 0,           // 0000 0000
        Default = 1 << 0,      // 0000 0001 (1)
        Slash = 1 << 1,      // 0000 0010 (2)
        Blunt = 1 << 2,      // 0000 0100 (4)
        Fire = 1 << 3,      // 0000 1000 (8)
        Electric = 1 << 4,      // 0001 0000 (16)
        Critical = 1 << 5,      // 0010 0000 (32)
        Projectile = 1 << 6       // 0100 0000 (64)
    }

    public enum EnemyType
    {
        Normal =0,
        Elite =1,
        Boss=2,


    }

    [System.Flags]
    public enum EnemyCondition
    {
        None = 0,
        Attack = 1 << 0, //공격
        LeaveAttackRange = 1 << 1,   // 공격 범위 이탈         
        Hit = 1 << 2,      // 피격      
        Chase = 1 << 3,  // 추적
        PhaseChange = 1 << 4,   // 페이즈 전환 요청    
        CrowdControl = 1 << 5, // CC기(기절 등)

        Dead = 1 << 6,    // 사망

        LockCondition = 1 << 7, //상태 고정

        Groggy = 1 << 8, // 그로기 (일정 시간 동안 행동 불능 상태)(예: 체력이 일정 이하로 떨어졌을 때, 패턴을 일정횟수 실행한 후)




        Stop = 1 << 10, //정지(일시 정지 상태)

        All = ~0
    }


    #endregion

    #region Telegraph

    public enum TelegraphPositionMode
    {
        Owner,      // 시전자 위치
        Target,     // 타겟 위치
        Midpoint,   // 시전자와 타겟 사이
        Fixed       // 고정된 특정 위치 (Enter에서 계산한 위치)
    }

    #endregion

    #region 앵커
    /// <summary>
    /// 앵커로 설정할 위치
    /// </summary>
    public enum BodyPoint
    {
        Center = 0,     // 몸통 중앙 (피격 기본)

        Head,       // 머리 (헤드샷, 스턴 효과)

        LeftHand,   // 무기 발사 위치 등
        RightHand,

        Feet = 4,       // 발 밑 (오라, 장판 스킬)
    }
    #endregion


    #region 카메라쉐이크 우선도
    public enum ShakePriority
    {
        None = 0, //카메라 쉐이크 효과 없음
        Low, //플레이어 공격시 연출(짧고 미세하게) 
        Medium, //일반적인 피격이나 작은 폭발(예: 적의 일반 공격) 
        High, //강력한 공격이나 큰 폭발(예: 보스의 강력한 스킬)
        Environmental, //지진이나 대규모 폭발 등 환경적 요인(반드시 다른 효과보다 우선적으로 적용되며 중첩될 수 없음)
    }

    #endregion

}