using UnityEngine;

public abstract class Projectile : MonoBehaviour
{
    protected ProjectileData data; // 데이터 보관
    protected float timeElapsed;
    protected bool isInitialized = false;

    protected ExplosionHandler explosionHandler;

    protected LayerMask targetLayer;

    public void Initialize(ProjectileData projectileData, LayerMask layer)
    {
        this.data = projectileData;
        this.timeElapsed = 0f;
        this.isInitialized = true;
        this.targetLayer = layer;

        // 시작 위치는 공통이므로 여기서 적용
        transform.position = data.FirePoint;

        explosionHandler = GetComponent<ExplosionHandler>();

        OnInitialized();
    }

    protected virtual void Update()
    {
        if (!isInitialized) return;

        timeElapsed += Time.deltaTime;

        // LifeTime 체크
        if (timeElapsed >= data.LifeTime)
        {
            Despawn();
            return;
        }

        // 진행률(0~1) 계산 (곡선 이동 등에 사용)
        float t = timeElapsed / data.LifeTime;

        Move(t);
    }

    protected abstract void Move(float t);
    protected virtual void OnInitialized() { }

    protected virtual void OnTriggerEnter(Collider other)
    {
        if ((targetLayer.value & (1 << other.gameObject.layer)) == 0)
        {
            // 타겟 레이어가 아니므로 무시 (데미지 로직 실행 X)

            // [주의] 만약 벽(Wall)이나 땅(Ground)에 닿았을 때도 투사체가 사라져야 한다면
            // 여기 else 문 등을 추가하여 별도로 Despawn() 처리를 해주어야 합니다.
            // 예: if (IsWall(other)) Despawn();

            return;
        }

        // 데미지 + 피격 효과 처리
        if (other.TryGetComponent<IHitReceiver>(out var hitReceiver))
        {
            HitContext hitContext = new HitContext { damage = data.FinalDamage, effectData = data.hitEffectData, hitPoint = other.ClosestPoint(transform.position)};
            hitReceiver.OnHit(hitContext);

            Despawn();
        }
    }

    protected void Despawn()
    {
        isInitialized = false;
        ObjectPool.Instance.ReturnObjectToPool(gameObject);
    }
}