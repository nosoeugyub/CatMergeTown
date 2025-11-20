
using UnityEngine;

public class CharacterStats
{
    //이름
    private string name;

    //체력, 데미지, 공격 사거리
    private int hp; public int Hp => hp;
    private float speed; public float Speed => speed;

    //하위 세개의 스텟들은 무기를 착용하지 않은 상태일 경우에만 적용됨
    private int attack; public int Attack => attack;
    private float attackRange; public float AttackRange => attackRange;
    private float attackCoolTime; public float AttackCoolTime => attackCoolTime;


    /// <summary>
    /// 캐릭터 능력치를 설정
    /// 이름, 체력, 공격력, 사거리, 공격 쿨타임을 초기화합니다. 속도 추가해야함..
    /// </summary>
    /// <param name="name">캐릭터 이름</param>
    /// <param name="hp">체력</param>
    /// <param name="attack">공격력</param>
    /// <param name="attackRange">사거리</param>
    /// <param name="attackCoolTime">공격 쿨타임</param>
    public CharacterStats(string name = "NPC_01", int hp = 30, int attack = 5, float attackRange = 3f, float attackCoolTime = 2f)
    {
        this.name = name;
        this.hp = hp;
        this.attack = attack;
        this.attackRange = attackRange;
        this.attackCoolTime = attackCoolTime;
    }

    public void TakeDamage(int damage)
    {
        hp -= damage;
    }

}

//캐릭터 스텟과 추가로 무기의 스텟을 합쳐 최종 스텟으로 캐릭터 적용
public class WeaponData
{
    //이름
    private string name;

    //데미지, 공격 사거리
    private int attack; public int Attack => attack;
    private float attackRange; public float AttackRange => attackRange;
    private float attackCoolTime; public float AttackCoolTime => attackCoolTime;

    /// <summary>
    /// 캐릭터 능력치를 설정
    /// 이름, 체력, 공격력, 사거리, 공격 쿨타임을 초기화합니다.
    /// </summary>
    /// <param name="name">무기 이름</param>
    /// <param name="attack">공격력</param>
    /// <param name="attackRange">사거리</param>
    /// <param name="attackCoolTime">공격 쿨타임</param>
    public WeaponData(string name = "Weapon_01", int attack = 5, float attackRange = 3f, float attackCoolTime = 2f)
    {
        this.name = name;
        this.attack = attack;
        this.attackRange = attackRange;
        this.attackCoolTime = attackCoolTime;
    }
}

public class ProjectileData
{
    private Vector3 firePoint; //투사체 발사 위치
    private Vector3 direction; //투사체 날아가는 방향

    private float speed; //투사체 속도
    private float damageMultiples; //데미지 배율
    private float lifeTime; //투사체 생존 시간

    public float Speed => speed;
    public float DamageMultiples => damageMultiples;
    public float LifeTime => lifeTime;

    public Vector3 FirePoint => firePoint;
    public Vector3 Direction => direction;

    public Vector3 TargetPoint { get; private set; }
    public Vector3 MiddlePoint { get; private set; }



    /// <summary>
    /// 투사체에 대한 기본 정보를 설정합니다.(방향하고 발사위치는필수)
    /// </summary>
    public ProjectileData(Vector3 firePoint, Vector3 direction, float speed = 5f, float damageMultiples = 1f, float lifeTime = 2f)
    {
        this.firePoint = firePoint;
        this.direction = direction; //방향이 제일 중요함
        this.speed = speed;
        this.damageMultiples = damageMultiples;
        this.lifeTime = lifeTime;
    }

    public void SetCurveData(Vector3 targetPoint, Vector3 middlePoint)
    {
        //베지어 커브 관련 데이터 설정
        TargetPoint = targetPoint;
        MiddlePoint = middlePoint;
    }

}

