
using UnityEngine;
using static GlobalData;

public class DummySword : BasePlayerWeapon
{
    //공격할 각도 (-45~45도)
    [SerializeField] private float attackAngle = 90f;

    public override void Attack()
    {
        weaponEffect.PlayEffect();
        float currentDamage = CalculateDamage();

        // 1. 타겟 갱신 (가까운 적부터 때릴 게 아니라면 정렬 false, 필요하면 true)
        UpdateValidTargets(sortTargets: false);

        // 2. validTargets 순회
        foreach (var hit in validTargets)
        {
            Vector3 directionVec = (hit.transform.position - owner.position).normalized;
            float angle = Vector3.Angle(owner.forward, directionVec);

            // 각도 조건 체크
            if (Mathf.Abs(angle) <= attackAngle * 0.5f)
            {
                if (hit.TryGetComponent(out IHitReceiver receiver))
                {
                    HitContext hitContext = new HitContext { damage = currentDamage, effectData = weaponData.hitEffectData, hitPoint = hit.ClosestPoint(owner.position) };
                    receiver.OnHit(hitContext);
                }
            }
        }


    }


}