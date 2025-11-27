using System.Threading.Tasks;
using System.Collections;
using UnityEngine;

public class NoneWeaponAttackState : IState<Enemy>
{
    private float lastAttackTime = 0f;
    //private const float attackDelay = 0.06f;    

    private const float rangeOffset = 1f;

    public void Enter(Enemy context)
    {
        Debug.Log("공격 상태 돌입");
        lastAttackTime = 0f;
    }

    public void Excute(Enemy context)
    {
        //공격 이벤트 작동
        //공격 모션 or 투사체 발사
        //데미지 입히는 건 해당 무기에서 트리거로 작동됨

        if (context.Target == null)
        {
            return;
        }

        float distance = Vector3.Distance(context.transform.position, context.Target.position);

        if (distance > context.Status.AttackRange + rangeOffset)
        {   
            Debug.Log("거리 : " + distance);
            context.StateMachine.ChangeState(new UnArmoredMoveState());
        }
        else
        {
            if(context.Status.AttackCoolTime <= lastAttackTime)
            {
                context.CharacterAnimator.SetTrigger("Attack");

                //현재 애니메이션 에셋들을 임포트 시킬 수가 없어서 단순 호출형식으로 대체
                context.Attack(); 

                lastAttackTime -= context.Status.AttackCoolTime;
            }
            lastAttackTime += Time.deltaTime;
        }


    }

    public void Exit(Enemy Context)
    {
        //Debug.Log("공격 종료");
    }


}
