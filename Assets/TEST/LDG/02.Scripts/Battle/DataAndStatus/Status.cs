
using UnityEngine;

[System.Serializable]
public class CharacterStats
{
    [field: Header("캐릭터 정보")]
    //이름
    [field: SerializeField] public string Name { get; private set; }

    //체력, 데미지, 공격 사거리
    [field: SerializeField] public int Hp { get; private set; }
    [field: SerializeField] public float Speed { get; private set; }

    //하위 세개의 스텟들은 무기를 착용하지 않은 상태일 경우에만 적용됨
    [field: SerializeField] public int Attack { get; private set; }
    [field: SerializeField] public float AttackRange { get; private set; }
    [field: SerializeField] public float AttackCoolTime { get; private set; }

    //피격받았을 때에 대한 대기(무적)시간(뱀서류에 없지만 넉백 및 무적을 적용하기 위해 필요)
    [field: SerializeField] public float InvicibleTime { get; private set; }

}

[System.Serializable] // 리스트 등에서 보이게 하려면 필수
public class WeaponStat
{
    [field: Header("기본 무기 스텟")]
    [field: SerializeField] public int Attack { get; private set; }
    [field: SerializeField] public float AttackRange { get; private set; }
    [field: SerializeField] public float AttackCoolTime { get; private set; }
    [field: SerializeField] public int ProjectileCount { get; private set; } = 0;
    [field: SerializeField] public float HitInterval { get; private set; } //공격 시 간격(틱)
    [field: SerializeField] public float AttackDuration { get; private set; } //공격 유지 시간
}

//투사체 데이터
public class ProjectileData
{
    //투사체 발사(생성)위치, 발사시킬 방향
    [field: SerializeField] public Vector3 FirePoint { get; private set; }
    [field: SerializeField] public Vector3 Direction { get; private set; }

    // 옵션 데이터 (기본값 있음)
    [field: SerializeField] public float Speed { get; private set; }
    [field: SerializeField] public float DamageMultiples { get; private set; }
    [field: SerializeField] public float LifeTime { get; private set; }

    // 베지어 커브용 데이터 (Setter를 private으로 닫고 별도 메서드로 설정)
    [field: SerializeField] public Vector3 TargetPoint { get; private set; }
    [field: SerializeField] public Vector3 MiddlePoint { get; private set; }



    /// <summary>
    /// 투사체에 대한 기본 정보를 설정합니다.(방향하고 발사위치는필수)
    /// </summary>
    public ProjectileData(Vector3 firePoint, Vector3 direction, float speed = 5f, float damageMultiples = 1f, float lifeTime = 2f)
    {
        FirePoint = firePoint;
        Direction = direction;
        Speed = speed;
        DamageMultiples = damageMultiples;
        LifeTime = lifeTime;
    }

    // 커브 데이터 설정 메서드
    public void SetCurveData(Vector3 targetPoint, Vector3 middlePoint)
    {
        TargetPoint = targetPoint;
        MiddlePoint = middlePoint;
    }

}
