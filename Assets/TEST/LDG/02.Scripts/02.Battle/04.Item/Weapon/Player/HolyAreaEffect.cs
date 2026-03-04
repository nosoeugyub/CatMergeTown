using UnityEngine;
using static GlobalData;

public class HolyAreaEffect : BasePlayerWeapon
{

    float tickTimer = 0;


    protected override void Start()
    {
        base.Start();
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
        weaponEffect.PlayEffect();

        // 2. 켜지자마자 즉시 데미지 한 번 주고 시작 (선택 사항)
        //DealDamage();
        isActiveDuration = true;

        tickTimer = 0f; // 타이머 초기화
    }

    // 공격 종료 (부모가 Duration 끝나면 호출함)
    public override void EndAttackDuration()
    {
        base.EndAttackDuration();

        weaponEffect.StopEffect();
    }

    // 실제 데미지 주는 로직 (Attack 메서드가 아니라 별도로 분리)
    private void DealDamage()
    {
        float damage = CalculateDamage();

        UpdateValidTargets(sortTargets: false);

        // 2. validTargets 순회
        foreach (var target in validTargets)
        {
            // 이미 살아있는지 확인했으므로 바로 HitReceiver만 가져오면 됨
            if (target.TryGetComponent(out IHitReceiver receiver))
            {
                HitContext hitContext = new HitContext { damage = damage, effectData = weaponData.hitEffectData, hitPoint = target.ClosestPoint(owner.position) };
                receiver.OnHit(hitContext);
            }
        }
    }

}