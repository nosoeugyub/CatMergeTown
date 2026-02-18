using UnityEngine;
using static GlobalData;

public class ExplosionHandler : MonoBehaviour
{
    private Collider[] hitColliders;
    [SerializeField] private int maxHitTargets = 20;

    protected virtual void Awake()
    {
        // 인스펙터에 입력된 값으로 배열 생성
        hitColliders = new Collider[maxHitTargets];
    }
    //폭발 시 영향을 줄 범위를 매개변수로 받아서 해당 범위 내의 개체(적)들에게 피해를 줌
    public void Explode(float range, int explosionDamage)
    {
        // 범위 내 적 감지
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, range, hitColliders, 1 << EnemyLayer);

        for (int i = 0; i < hitCount; i++)
        {
            if (hitColliders[i].TryGetComponent(out IDamageable target))
            {
                target.TakeDamage(explosionDamage);
            }
        }
    }
}