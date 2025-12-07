
using UnityEngine;

public class HolyAreaEffect : BasePlayerWeapon
{
    [SerializeField] private GameObject effectVisual;
    private ParticleSystem currentParticle;

    float tickTimer = 0;


    protected override void Start()
    {
        base.Start();
        currentParticle = Instantiate(effectVisual, owner).GetComponent<ParticleSystem>();
        currentParticle.Stop();
    }


    // 부모의 Update(시간 관리)를 실행하면서, 내 로직(틱 데미지)을 추가
    protected override void Update()
    {
        base.Update(); // [중요] 부모가 쿨타임과 지속시간을 계산하도록 함

        // 지속 시간 중이라면 (isActiveDuration은 부모가 관리해줌)
        if (isActiveDuration)
        {
            tickTimer += Time.deltaTime;

            // 정해진 간격마다 데미지 처리
            if (tickTimer >= weaponData.GetStat(currentLevel).HitInterval)
            {
                DealDamage();
                tickTimer = 0f;
            }
        }
    }

    // 공격 시작 (부모가 쿨타임 끝나면 호출함)
    public override void Attack()
    {
        // 1. 시각 효과 켜기
        currentParticle.Play();

        // 2. 켜지자마자 즉시 데미지 한 번 주고 시작 (선택 사항)
        DealDamage();
        tickTimer = 0f; // 타이머 초기화
    }

    // 공격 종료 (부모가 Duration 끝나면 호출함)
    public override void EndAttackDuration()
    {
        base.EndAttackDuration();

        currentParticle.Stop();
    }

    // 실제 데미지 주는 로직 (Attack 메서드가 아니라 별도로 분리)
    private void DealDamage()
    {
        // 범위 스탯 가져오기
        float range = weaponData.GetStat(currentLevel).AttackRange > 0 ? weaponData.GetStat(currentLevel).AttackRange : 3f;
        int damage = CalculateDamage();

        // 범위 내 적 감지 (NonAlloc으로 가비지 최소화)
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, range, hitColliders, 1 << enemyLayer);

        for (int i = 0; i < hitCount; i++)
        {
            if (hitColliders[i].TryGetComponent(out IDamagable target))
            {
                target.TakeDamage(damage);
            }
        }
    }

}