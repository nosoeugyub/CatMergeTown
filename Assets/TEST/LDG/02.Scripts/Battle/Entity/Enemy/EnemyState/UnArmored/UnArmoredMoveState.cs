
using UnityEngine;
using UnityEngine.TextCore.Text;

public class UnArmoredMoveState : IState<Enemy>
{
    private Transform _target;

    public UnArmoredMoveState()
    {

    }

    public UnArmoredMoveState(Transform _target)
    {
        this._target = _target;
    }


    public void Enter(Enemy context)
    {
        //Debug.Log("추적 상태 돌입");

        if (_target == null)
        {
            _target = context.Target;
        }

    }

    public void Excute(Enemy context)
    {

        if (_target == null)
        {
            return;
        }

        float distance = Vector3.Distance(context.transform.position, _target.position);

        if (distance <= context.Status.AttackRange)
        {
            context.StateMachine.ChangeState(new NoneWeaponAttackState());
        }
        else
        {
           context.Move();
        }

        //캐릭터가 플레이어가 있는 방향을 향해 바라보도록 설정

    }

    public void Exit(Enemy Context)
    {
        //Debug.Log("추적 종료");

        //이동 종료
        Context.StopMove();

    }
}