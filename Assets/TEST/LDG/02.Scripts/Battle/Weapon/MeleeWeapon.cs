
using UnityEngine;

public class MeleeWeapon : MonoBehaviour, IWeapon
{
    private WeaponData status;

    private float currentAtkCoolTime = 0;
    private bool isAtkCoolTime = false;

    protected virtual void Awake()
    {
        status = new WeaponData("meleemelee", 2, 2.5f, 1.5f);
    }

    
    public virtual void Attack()
    {
        //히트박스 활성화
    }
    public virtual void SetUp(WeaponData status)
    {
        this.status = status;
    }

    public WeaponData GetStatus()
    {
        return status;
    }

    public bool IsRangedWeapon()
    {
        return false;
    }

    public void SetFireData(IFireData fireData)
    {
        //근접무기는 필요없음..
    }
}
