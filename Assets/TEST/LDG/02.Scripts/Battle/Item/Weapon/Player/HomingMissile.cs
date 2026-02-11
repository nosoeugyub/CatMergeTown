using System;
using System.Collections.Generic;
using Unity.VisualScripting.Antlr3.Runtime.Misc;
using UnityEngine;
using UnityEngine.ProBuilder;
using static GlobalData;
using static GlobalEnum;

public class HomingMissile : BasePlayerWeapon
{ 
    //투사체 발사 

    //투사체 데미지 + 날리는 투사체 수 + 투사체 날리는 쿨타임

    public override void Attack()
    {
        float damage = CalculateDamage();
        int hitCount = Physics.OverlapSphereNonAlloc(owner.transform.position, weaponData.GetStat(currentLevel).AttackRange, hitColliders, 1 << EnemyLayer);
        int projectileCount = weaponData.GetStat(currentLevel).ProjectileCount;

        distanceComparer.center = owner.transform.position;
        if (hitCount > 0)
        {
            Array.Sort(hitColliders, 0, hitCount, distanceComparer);
        }

        float spreadAngle = 30f; // 적이 없을 때 부채꼴로 퍼질 전체 각도
        float jitterSize = 0.5f; // 적을 때릴 때 목표 지점의 랜덤 오차 범위

        for (int i = 0; i < projectileCount; i++)
        {
            // 투사체 생성 (오브젝트 풀링)
            // projectile은 클래스 멤버 변수이거나 지역 변수로 선언되어야 합니다.
            // 여기서는 지역변수처럼 사용한다고 가정하고 var를 붙이거나 기존 멤버변수를 사용합니다.
            Projectile projectile = ObjectPool.Instance.GetObjectFromPool(weaponData.ProjectileName).GetComponent<Projectile>();
            projectile.gameObject.SetActive(true);

            // 투사체 기본 데이터 셋팅 (시작 위치)
            Vector3 startPos = anchor.GetAnchorPosition(BodyPoint.Center);
            ProjectileData data = new ProjectileData(startPos, weaponData.hitEffectData, damage);

            if (hitCount > 0)
            {
                // [적이 있을 때]
                // 나머지 연산(%)으로 적 인덱스 순환 (균등 분배 + 우선순위 재할당)
                int targetIndex = i % hitCount;
                Collider target = hitColliders[targetIndex];

                if (target != null)
                {
                    Vector3 targetPos;

                    if (target.TryGetComponent(out IGetAnchorPosition targetAnchor))
                    {
                        targetPos = targetAnchor.GetAnchorPosition(BodyPoint.Center);
                    }
                    else
                    {
                        targetPos = target.transform.position;
                    }


                        // 핵심: 같은 적을 여러 번 때릴 때 투사체가 겹치지 않도록 목표 지점에 약간의 랜덤 오차 추가
                        // UnityEngine.Random을 명시적으로 사용
                        targetPos += UnityEngine.Random.insideUnitSphere * jitterSize;

                    data.SetStraightData(targetPos);
                }
                else
                {
                    if (projectileCount > 1)
                    {
                        // 전체 각도를 투사체 사이의 간격으로 나눔
                        float angleStep = spreadAngle / (projectileCount - 1);

                        // 현재 투사체의 각도 계산 (중앙을 기준으로 좌우 대칭)
                        // 예: 3발, 30도 -> -15도, 0도, +15도
                        float currentAngle = -spreadAngle / 2f + (angleStep * i);

                        // 플레이어의 정면(forward) 벡터를 Y축 기준으로 회전
                        Quaternion rotation = Quaternion.Euler(0, currentAngle, 0);
                        Vector3 spreadDir = rotation * owner.transform.forward;

                        data.SetStraightData(spreadDir.normalized);
                    }
                }
            }
            else
            {
                // [적이 없을 때]
                // 투사체가 여러 개라면 부채꼴로 펼쳐서 발사
                if (projectileCount > 1)
                {
                    // 전체 각도를 투사체 사이의 간격으로 나눔
                    float angleStep = spreadAngle / (projectileCount - 1);

                    // 현재 투사체의 각도 계산 (중앙을 기준으로 좌우 대칭)
                    // 예: 3발, 30도 -> -15도, 0도, +15도
                    float currentAngle = -spreadAngle / 2f + (angleStep * i);

                    // 플레이어의 정면(forward) 벡터를 Y축 기준으로 회전
                    Quaternion rotation = Quaternion.Euler(0, currentAngle, 0);
                    Vector3 spreadDir = rotation * owner.transform.forward;

                    data.SetStraightData(spreadDir.normalized);
                }
                else
                {
                    // 투사체가 1개라면 그냥 정면 발사
                    Vector3 targetPos = startPos + (owner.transform.forward.normalized * data.Speed);
                    data.SetStraightData(targetPos);
                }
            }

            projectile.Initialize(data, 1 << EnemyLayer);
        }
    }


}

//거리가 가까운 순으로 타겟팅을 하기 위해 설정한 비교자 클래스
public class DistanceComparer : IComparer<Collider>
{
    public Vector3 center;

    public int Compare(Collider a, Collider b)
    {
        float aDistance = (a.transform.position - center).sqrMagnitude;
        float bDistance = (b.transform.position - center).sqrMagnitude;

        //둘 중 더 값이 적은 것을 택함
        return aDistance.CompareTo(bDistance);
    }
}
