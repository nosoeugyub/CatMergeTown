using UnityEngine;

[System.Serializable] // 리스트 등에서 보이게 하려면 필수
public class WeaponStat
{
    [field: Header("기본 무기 스텟")]
    [field: SerializeField] public float Attack { get; private set; }
    [field: SerializeField] public float AttackRange { get; private set; }
    [field: SerializeField] public float AttackCoolTime { get; private set; }
    [field: SerializeField] public int ProjectileCount { get; private set; } = 0;
    [field: SerializeField] public float HitInterval { get; private set; } //공격 시 간격(틱)
    [field: SerializeField] public float AttackDuration { get; private set; } //공격 유지 시간
}

//투사체 데이터
[System.Serializable] // 이 줄을 추가해야 인스펙터나 다른 클래스에서 보입니다.
public class ProjectileData
{
    // 공통 필수 데이터
    [field: SerializeField] public Vector3 FirePoint { get; private set; } // 시작 위치
    [field: SerializeField] public float FinalDamage { get; private set; }   // 최종 데미지 (배율 계산 끝난 값)
    [field: SerializeField] public float LifeTime { get; private set; }    // 수명 (곡선의 경우 도달 시간)

    // 직선 이동용 옵션
    [field: SerializeField] public Vector3 Direction { get; private set; } // 발사 방향
    [field: SerializeField] public float Speed { get; private set; }       // 속도

    // 곡선 이동용 옵션
    [field: SerializeField] public Vector3 TargetPoint { get; private set; }
    [field: SerializeField] public Vector3 MiddlePoint { get; private set; }

    //폭발 시 범위
    [field: SerializeField] public float ExplosionRange { get; private set; }

    //공격 시 피격 효과 데이터
    [field: SerializeField] public HitEffectData hitEffectData { get; private set; }


    // 생성자 (필수 데이터 + 직선용 데이터 기본 세팅)
    public ProjectileData(Vector3 firePoint, HitEffectData effectData, float finalDamage, float explosionRange = 2f, float lifeTime = 2f)
    {
        FirePoint = firePoint;
        FinalDamage = finalDamage;
        LifeTime = lifeTime;
        ExplosionRange = explosionRange;
        hitEffectData = effectData;

        // 기본값 초기화
        Direction = Vector3.forward;
        Speed = 10f;
    }

    // 직선 데이터 세팅
    public void SetStraightData(Vector3 direction, float speed = 10f)
    {
        Direction = direction;
        Speed = speed;
    }

    // 곡선 데이터 세팅
    public void SetCurveData(Vector3 targetPoint, Vector3 middlePoint)
    {
        TargetPoint = targetPoint;
        MiddlePoint = middlePoint;
    }


    //폭발 범위 설정
    public void SetExplosionData(float explosionRange)
    {
        ExplosionRange = explosionRange;
    }

}
