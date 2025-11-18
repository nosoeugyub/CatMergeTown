
public class CharacterStatus
{
    //이름
    private string name;

    //체력, 데미지, 공격 사거리
    private int hp; public int Hp => hp;
    private float speed; public float Speed => speed;
    private int attack; public int Attack => attack;
    private float attackRange; public float AttackRange => attackRange;

    public CharacterStatus(string name = "NPC_01", int hp = 30, int attack = 5, float attackRange = 1f)
    {
        this.name = name;
        this.hp = hp;
        this.attack = attack;
        this.attackRange = attackRange;
    }

    public void TakeDamage(int damage)
    {
        hp -= damage;
    }

}


