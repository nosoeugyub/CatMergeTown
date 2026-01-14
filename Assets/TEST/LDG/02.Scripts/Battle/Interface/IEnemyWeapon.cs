
using UnityEngine;

public interface IEnemyWeapon
{
    // 무기의 능력치를 설정하는 메서드
    void SetUp(WeaponDataSO status);
    void SetTargetLayer(LayerMask targetLayer);
    // 공격을 수행하는 메서드
    void Attack();
    void SetFireData(IFireData fireData);

    WeaponStat GetStatus();
    bool IsRangedWeapon();


}
