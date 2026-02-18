using UnityEngine;

public class EnemyRangedWeapon : MonoBehaviour, IEnemyWeapon
{
    [SerializeField]private WeaponDataSO weaponData; //무기정보(공격력, 사거리, 공격쿨타임)
    private Animator animator;

    private IFireData fireData; //발사 위치 발사 정보를 담고 있는 인터페이스

    private LayerMask targetLayer;

    private Projectile projectile;


    protected virtual void Awake()
    {
        animator = GetComponent<Animator>();
    }

    public void SetFireData(IFireData fireData)
    {
        this.fireData = fireData;
    }

    public void SetTargetLayer(LayerMask targetLayer)
    {
        this.targetLayer = targetLayer;
    }

    public virtual void SetUp(WeaponDataSO status)
    {
        this.weaponData = status;
    }
    public WeaponStat GetStatus()
    {
        return weaponData.GetStat();
    }

    public bool IsRangedWeapon()
    {
        return true;
    }

    //원거리 공격 투사체 발사
    public virtual void Attack()
    {
        //발사 관련 데이터 셋팅
        fireData.GetAimingData(out Vector3 firePoint, out Vector3 direction);
        fireData.GetCurveData(out Vector3 startPoint, out Vector3 endPoint, out Vector3 middlePoint);

        //투사체 생성
        projectile = ObjectPool.Instance.GetObjectFromPool(weaponData.ProjectileName).GetComponent<Projectile>();
        projectile.gameObject.SetActive(true);

        //투사체 셋팅
        ProjectileData data = new ProjectileData(firePoint, weaponData.hitEffectData, weaponData.GetStat().Attack);
        data.SetCurveData(endPoint, middlePoint);

        projectile.Initialize(data, targetLayer);
    }

    
}
