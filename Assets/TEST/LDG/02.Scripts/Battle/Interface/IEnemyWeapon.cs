
public interface IEnemyWeapon
{
    // 무기의 능력치를 설정하는 메서드
    abstract void SetUp(WeaponDataSO status);

    // 공격을 수행하는 메서드
    abstract void Attack();
    abstract void SetFireData(IFireData fireData);

    abstract WeaponStat GetStatus();
    abstract bool IsRangedWeapon();


}

//// 재장전이 가능한 무기를 위한 인터페이스
//public interface IReloadable
//{
//    // 재장전 로직을 수행하는 메서드
//    void Reload();

//    // 현재 탄약 수를 반환하는 프로퍼티
//    int CurrentAmmo { get; }

//    // 최대 탄약 수를 반환하는 프로퍼티
//    int MaxAmmo { get; }
//}

