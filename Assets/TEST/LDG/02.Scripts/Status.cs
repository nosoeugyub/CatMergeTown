
public class CharacterStatus
{
    //이름
    private string name;

    //체력, 데미지, 공격 사거리
    private int hp; public int Hp => hp;
    private float speed; public float Speed => speed;
    private int attack; public int Attack => attack;
    private float attackRange; public float AttackRange => attackRange;

    private float attackCoolTime; public float AttackCoolTime => attackCoolTime;

    /// <summary>
    /// 캐릭터 능력치를 설정
    /// 이름, 체력, 공격력, 사거리, 공격 쿨타임을 초기화합니다.
    /// </summary>
    /// <param name="name">캐릭터 이름</param>
    /// <param name="hp">체력</param>
    /// <param name="attack">공격력</param>
    /// <param name="attackRange">사거리</param>
    /// <param name="attackCoolTime">공격 쿨타임</param>
    public CharacterStatus(string name = "NPC_01", int hp = 30, int attack = 5, float attackRange = 1f, float attackCoolTime = 1f)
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


