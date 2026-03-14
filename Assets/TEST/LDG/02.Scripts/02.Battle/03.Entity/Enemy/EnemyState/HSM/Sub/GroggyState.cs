
using UnityEngine;
using static GlobalEnum;

public class GroggyState : EnemyState
{
    public GroggyState(Enemy context) : base(context)
    {
    }
    public override void Enter()
    {
        Debug.Log("Enemy Groggy State Entered");
        context.GetCondition(EnemyCondition.Groggy);
    }
    protected override void OnExecute()
    {
        //일정 시간 동안 기절 상태 유지

        //그로기 상태가 끝나면 추적 상태 또는 공격 상태로 전환
        //그로기 중 플레이어가 공격을 가하면 그로기 상태가 연장될 수 있음(최대 시간 제한)



    }
    public override void Exit()
    {
        throw new System.NotImplementedException();
    }

    
}