
using UnityEngine;

public class MeleeWeapon : MonoBehaviour, IEnemyWeapon
{
    private WeaponDataSO weapondata;

    private float currentAtkCoolTime = 0;
    private bool isAtkCoolTime = false;

    private LayerMask targetLayer;


    protected virtual void Awake()
    {
    }

    
    public virtual void Attack()
    {
        //히트박스 활성화
    }
    public virtual void SetUp(WeaponDataSO status)
    {
        this.weapondata = status;
    }

    public WeaponStat GetStatus()
    {
        return weapondata.GetStat();
    }

    public bool IsRangedWeapon()
    {
        return false;
    }

    public void SetFireData(IFireData fireData)
    {
        //근접무기는 필요없음..
    }

    public void SetTargetLayer(LayerMask targetLayer)
    {
        this.targetLayer = targetLayer;
    }
}
