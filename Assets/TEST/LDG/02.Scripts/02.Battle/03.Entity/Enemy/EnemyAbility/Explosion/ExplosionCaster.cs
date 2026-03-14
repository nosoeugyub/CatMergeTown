using UnityEngine;

// 역할: 오직 '폭발 판정'과 '데미지 전달'만 담당 (가장 핵심 로직)
public class ExplosionCaster : MonoBehaviour
{
    [Header("Explosion Settings")]
    public float radius = 5.0f;
    public float damage = 10;
    public LayerMask targetLayer;

    // 타격 이펙트 데이터 (필요 시 SO나 구조체로 관리)
    public HitEffectData hitEffectData;

    // 폭발 실행 (외부에서 호출)
    public void CastExplosion(Vector3 centerPosition)
    {
        // 1. 범위 감지
        Collider[] hitColliders = Physics.OverlapSphere(centerPosition, radius, targetLayer);

        foreach (Collider hit in hitColliders)
        {
            // 2. 데미지 인터페이스 확인 및 전달
            if (hit.TryGetComponent<IHitReceiver>(out var hitReceiver))
            {
                // HitContext는 기존 프로젝트 구조에 맞춰 생성
                HitContext hitContext = new HitContext
                {
                    damage = this.damage,
                    effectData = this.hitEffectData,
                    hitPoint = hit.transform.position,
                };

                hitReceiver.OnHit(hitContext);
                Debug.Log($"[Explosion] {hit.name}에게 {damage} 데미지 부여");
            }
        }
    }

    public void SetDamage(float damage)
    {
        this.damage = damage;
    }



    // 에디터에서 범위 확인용
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}