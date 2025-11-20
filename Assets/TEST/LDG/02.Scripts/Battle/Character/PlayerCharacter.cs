
using UnityEngine;

public class PlayerCharacter : Combatant
{
    private ContextContainer context;

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void Start()
    {
        base.Start();
    }

    protected override void Update()
    {
        base.Update();

        Vector2 vec = context.MoveVec;

    }

    


    public override void Attack()
    {
        //공격 애니메이션 출력
    }

    public override void Die()
    {
        //사망 애니메이션 출력
        
        //게임 오버 이벤트
    }

    public override void Move()
    {
        //이동 로직
    }
}