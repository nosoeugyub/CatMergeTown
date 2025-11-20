
using UnityEngine;

public abstract class BaseWeapon : MonoBehaviour, IWeapon
{
    private WeaponStatus status;

    public void Attack()
    {
       
    }

    public void SetUp(WeaponStatus status)
    {
        this.status = status;
    }

    public void OnTriggerEnter(Collider other)
    {
        IDamagable damagable = other.GetComponent<IDamagable>();

        //damagable.TakeDamage();
    }


}