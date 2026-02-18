using UnityEngine;

public class IdleState : IState<Enemy>
{
    //적들이 다른 적들에 막혀 제대로 추적하지 못하는 경우에 해당 상태로 돌입
    //감지 방식을 단순히 플레이어와의 위치로 체크하지 않고 
    public void Enter(Enemy c)
    {
        Debug.Log("Enter Idle");
        c.PlayAnimation("Idle05");
    }

    public void Excute(Enemy c)
    {
        //현재는 생성 즉시 바로 추적 행동을 진행하지만 다른 조건이 생기면 추가예정
    }

    public void Exit(Enemy c)
    {
       //Debug.Log("Exit Idle");
    }
}