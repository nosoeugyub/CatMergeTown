using UnityEngine;

public abstract class Projectile : MonoBehaviour
{
    protected ProjectileData data; // 데이터 보관
    protected float timeElapsed;
    protected bool isInitialized = false;

    protected ExplosionHandler explosionHandler; 


    public void Initialize(ProjectileData projectileData)
    {
        this.data = projectileData;
        this.timeElapsed = 0f;
        this.isInitialized = true;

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
        if (other.TryGetComponent(out IDamagable target))
        {
            //폭발 능력이 있는 경우 폭발 핸들러 발동
            if(explosionHandler != null)
            {
                explosionHandler.Explode(data.ExplosionRange, data.FinalDamage); 
            }
            else
            {
                // 데이터 객체에 있는 최종 데미지 전달
                target.TakeDamage(data.FinalDamage);
            }
            Despawn();
        }
    }

    protected void Despawn()
    {
        isInitialized = false;
        ObjectPool.Instance.ReturnObjectToPool(gameObject);
    }
}