
using UnityEngine;

public class DummySword : BasePlayerWeapon
{

    //공격할 각도 (-45~45도)
    [SerializeField] private float attackAngle = 90f;
    private const int maxHitTargets = 20;
    private const int enemyLayer = 8;

    private Collider[] hitColliders = new Collider[maxHitTargets];
    [SerializeField] private Color gizmoColor = Color.red;
    public override void Attack()
    {
        int currentDamage = CaculateDamage();

        int enemyLayerMask = 1 << LayerMask.NameToLayer("Enemy");

        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, weaponData.GetStat(currentLevel).AttackRange, hitColliders, enemyLayerMask);

        Debug.Log(hitCount);

        for (int i = 0; i < hitCount; i++)
        {

            Collider collider = hitColliders[i];

            Vector3 colliderPos = collider.transform.position;
            Vector3 ownerPos = owner.position;

            //방향벡터구하기
            Vector3 directionVec = (colliderPos - ownerPos).normalized;

            //각도구하기
            float angle = Vector3.Angle(owner.forward, directionVec);

            if (Mathf.Abs(angle) <= attackAngle * 0.5f)
            {
                if (collider.TryGetComponent(out IDamagable target))
                {
                    target.TakeDamage(currentDamage);
                }
            }
        }


    }

    //입힐 데미지
    public int CaculateDamage()
    {
        return weaponData.GetStat(currentLevel).Attack;
    }
    private void OnDrawGizmosSelected()
    {
        // 1. 필요한 데이터 유효성 검사
        if (weaponData == null)
        {
            // 아직 SO 데이터가 연결되지 않았다면 기본값으로 그립니다.
            Gizmos.color = Color.gray;
            Gizmos.DrawWireSphere(transform.position, 1f);
            return;
        }

        // 2. 현재 레벨의 공격 사거리를 가져옵니다.
        // (디버깅 목적이므로 편의상 레벨 0의 스탯을 사용하거나, 현재 레벨 스탯을 사용합니다.)
        // 여기서는 가장 보수적인 레벨 0의 스탯을 가져오는 것을 추천합니다.
        float currentRange = weaponData.GetStat(0).AttackRange;

        // 3. 기즈모 색상 설정
        Gizmos.color = gizmoColor;

        // 4. OverlapSphere의 감지 범위와 동일한 '와이어 구(Wire Sphere)'를 그립니다.
        //    (transform.position은 무기를 휘두르는 객체(Owner)의 위치입니다.)
        Gizmos.DrawWireSphere(transform.position, currentRange);

        // 5. 부채꼴 공격이라면 (이전에 추가했던 각도 제한 기능)
        // 공격 각도(attackAngle) 변수가 있다고 가정하고 부채꼴도 그릴 수 있습니다.
        // float halfAngle = attackAngle * 0.5f;
        // Vector3 forward = transform.forward * currentRange;
        // Quaternion leftRot = Quaternion.AngleAxis(-halfAngle, Vector3.up);
        // Quaternion rightRot = Quaternion.AngleAxis(halfAngle, Vector3.up);
        // Gizmos.DrawRay(transform.position, leftRot * forward);
        // Gizmos.DrawRay(transform.position, rightRot * forward);
    }

}