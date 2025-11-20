
using UnityEngine;
using UnityEngine.TextCore.Text;

public class UnArmoredMoveState : IState<Enemy>
{
    private Enemy _enemy;
    private Transform _target;

    public UnArmoredMoveState(Enemy _enemy)
    {
        this._enemy = _enemy;
    }

    public UnArmoredMoveState(Enemy _enemy, Transform target)
    {
        this._enemy = _enemy;
        this._target = target;
    }


    public void Enter(Enemy context)
    {
        Debug.Log("추적 시작");
    }

    public void Excute(Enemy context)
    {

        if (_target == null)
        {
            return;
        }

        float distance = Vector3.Distance(_enemy.transform.position, _target.position);

        if (distance <= _enemy.Status.AttackRange)
        {
            _enemy.StateMachine.ChangeState(new NoneWeaponAttackState(_enemy, _target));
        }
        else
        {
            _enemy.Move();
        }

        //캐릭터가 플레이어가 있는 방향을 향해 바라보도록 설정

    }

    public void Exit(Enemy Context)
    {
        Debug.Log("추적 종료");

        //이동 종료
        _enemy.StopMove();

    }
}