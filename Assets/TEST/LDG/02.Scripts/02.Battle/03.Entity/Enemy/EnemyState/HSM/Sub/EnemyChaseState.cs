
using UnityEngine;
using static GlobalEnum;

public class EnemyChaseState : EnemyState
{
    public EnemyChaseState(Enemy context) : base(context)
    {

    }

    public override void Enter()
    {
        Debug.Log("Enemy Chase State Entered");

        context.GetCondition(EnemyCondition.Chase);
    }

    protected override void OnExecute()
    {
        context.Move(); //상태 전환 조건은 다른 메서드에서 실행중임
    }

    public override void Exit()
    {
        context.StopMove();
        context.LoseCondition(EnemyCondition.Chase);
    }
}