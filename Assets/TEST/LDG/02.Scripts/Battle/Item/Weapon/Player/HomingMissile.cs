using System;
using System.Collections.Generic;
using UnityEngine;
using static GlobalData;

public class HomingMissile : BasePlayerWeapon
{
    Projectile projectile;
    //투사체 발사 

    //투사체 데미지 + 날리는 투사체 수 + 투사체 날리는 쿨타임

    public override void Attack()
    {
        int damage = CalculateDamage();
        int hitCount = Physics.OverlapSphereNonAlloc(owner.transform.position, weaponData.GetStat(currentLevel).AttackRange, hitColliders, 1 << EnemyLayer);
        int checkCount = Mathf.Min(hitCount, weaponData.GetStat(currentLevel).ProjectileCount);
        // 디버깅용 로그 (나중엔 주석 처리)
        Debug.Log($"공격 위치: {owner.transform.position}, 감지 수: {hitCount}");
        distanceComparer.center = owner.transform.position;


        Array.Sort(hitColliders, 0, hitCount, distanceComparer);

        for (int i = 0; i < checkCount; i++)
        {
            //투사체 생성
            projectile = ObjectPool.Instance.GetObjectFromPool(weaponData.ProjectileName).GetComponent<Projectile>();
            projectile.gameObject.SetActive(true);

            //투사체 셋팅
            ProjectileData data = new ProjectileData(owner.transform.position,weaponData.hitContext, weaponData.GetStat().Attack);

            if (hitColliders[i] != null)
            {
                data.SetStraightData(hitColliders[i].transform.position);
            }
            else
            {
                //주위에 적이 없음(랜덤 방향으로 발사)
                data.SetStraightData(Utill_Standard.vector3zero);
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
