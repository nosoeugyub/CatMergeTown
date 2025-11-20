using UnityEngine;

public class RangedWeapon : MonoBehaviour, IWeapon
{
    private WeaponData status; //무기정보(공격력, 사거리, 공격쿨타임)
    private Animator animator;

    private IFireData fireData; //발사 위치 발사 정보를 담고 있는 인터페이스

    private const string projectile_Obj_Name = "Projectile_01";
    private Projectile projectile;


    protected virtual void Awake()
    {
        animator = GetComponent<Animator>();
        status = new WeaponData("rangerange", 2, 10, 3f);
    }

    //원거리 공격 투사체 발사
    public virtual void Attack()
    {
        //발사 관련 데이터 셋팅
        fireData.GetAimingData(out Vector3 firePoint, out Vector3 direction);
        fireData.GetCurveData(out Vector3 startPoint, out Vector3 endPoint, out Vector3 middlePoint);

        //투사체 생성
        projectile = ObjectPool.Instance.GetObjectFromPool(projectile_Obj_Name).GetComponent<Projectile>();
        projectile.gameObject.SetActive(true);

        //투사체 셋팅
        projectile.Setup(new ProjectileData(firePoint, direction));
        projectile.SetCurveData(startPoint, endPoint, middlePoint);
    }

    public void SetFireData(IFireData fireData)
    {
        this.fireData = fireData;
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
        return true;
    }
}
