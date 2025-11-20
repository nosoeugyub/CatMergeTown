using UnityEngine;

public class IdleState : IState<Enemy>
{
    public void Enter(Enemy c)
    {
        Debug.Log("Enter Idle");
        c.PlayAnimation("Idle");
    }

    public void Excute(Enemy c)
    {
        //현재는 생성 즉시 바로 추적 행동을 진행하지만 다른 조건이 생기면 추가예정
    }

    public void Exit(Enemy c)
    {
        Debug.Log("Exit Idle");
    }
}