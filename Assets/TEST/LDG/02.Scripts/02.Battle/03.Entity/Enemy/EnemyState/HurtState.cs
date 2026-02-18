using UnityEngine;
using RPGStatSystem;
using static GlobalEnum;



//공격 받았을 경우 잠시동안 실행 될 상태입니다.
//이동을 할 때 navmesh 사용을 잠시 제한하기 위해 사용
public class HurtState : IState<Enemy>
{
    private float currentInvicibleTime = 0f;

    public void Enter(Enemy context)
    {
        //Debug.Log("피격 상태 돌입");
        //시간 초기화
        currentInvicibleTime = 0;
    }

    public void Excute(Enemy context)
    {
        if (context.Stats.GetStatValue(StatType.InvicibleTime) <= currentInvicibleTime)
        {
            currentInvicibleTime = 0;
            context.LoseCondition(EnemyCondition.Hit);//추적 상태로 전환
        }

        currentInvicibleTime += Time.deltaTime;

    }

    public void Exit(Enemy Context)
    {
        //Debug.Log("피격 상태 해제");
        //Context.ReturnNormalState();
    }
}