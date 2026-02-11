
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

        int enemyLayerMask = 1 << LayerMask.NameToLayer("Enemy");

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, weaponData.GetStat(currentLevel).AttackRange, hitColliders, 1 << EnemyLayer);

        Debug.Log(hitCount);

        for (int i = 0; i < hitCount; i++)
        {

            Collider hit = hitColliders[i];

            Vector3 colliderPos = hit.transform.position;
            Vector3 ownerPos = owner.position;

            //방향벡터구하기
            Vector3 directionVec = (colliderPos - ownerPos).normalized;

            //각도구하기
            float angle = Vector3.Angle(owner.forward, directionVec);

            if (Mathf.Abs(angle) <= attackAngle * 0.5f)
            {
                if (hit.TryGetComponent(out IHitReceiver receiver))
                {
                    HitContext hitContext = new HitContext { damage = currentDamage, effectData = weaponData.hitEffectData};
                    receiver.OnHit(hitContext);
                }
            }
        }


    }


}