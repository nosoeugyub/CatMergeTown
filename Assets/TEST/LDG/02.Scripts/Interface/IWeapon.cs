
public interface IWeapon
{
    // 무기의 능력치를 설정하는 메서드
    void SetUp(WeaponStatus stats);

    // 공격을 수행하는 메서드
    void Attack();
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

