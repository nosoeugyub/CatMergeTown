using UnityEngine;

public class ArmoredMoveState : IState<Enemy>
{
    private WeaponData WeaponData;
    private Transform _target;

    public ArmoredMoveState(Enemy _enemy)
    {
        WeaponData = _enemy.CurrentWeapon.GetStatus();
    }

    public ArmoredMoveState(Enemy _enemy, Transform target)
    {
        this._target = target;
        WeaponData = _enemy.CurrentWeapon.GetStatus();
    }

    public void Enter(Enemy context)
    {
        Debug.Log("추적 시작");
    }

    public void Excute(Enemy context)
    {
        if(_target == null)
        {
            return;
        }

        float distance = Vector3.Distance(context.transform.position, _target.position);

        if(distance <= WeaponData.AttackRange)
        {
            context.StateMachine.ChangeState(new WeaponAttackState(context, _target));
        }
        else
        {
            context.Move();
        }

        //캐릭터가 플레이어가 있는 방향을 향해 바라보도록 설정

    }

    public void Exit(Enemy Context)
    {
        Debug.Log("추적 종료");

        //이동 종료
        Context.StopMove();

    }
}