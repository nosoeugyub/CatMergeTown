
using UnityEngine;

public class AttackState : IState<Enemy>
{

    private Enemy _enemy;
    private Transform _target;

    private float attackCooldown = 1.0f;
    private float lastAttackTime = 0f;

    public AttackState(Enemy _enemy, Transform target)
    {
        this._enemy = _enemy;
        this._target = target;

        attackCooldown = _enemy.Status.AttackCoolTime;
    }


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

        if (_target == null)
        {
            return;
        }

        float distance = Vector3.Distance(_enemy.transform.position, _target.position);

        if (distance > _enemy.Status.AttackRange)
        {
            _enemy.StateMachine.ChangeState(new MoveState(_enemy, _target));
        }
        else
        {
            if(attackCooldown <= lastAttackTime)
            {
                _enemy.CharacterAnimator.SetTrigger("Attack");
                lastAttackTime -= attackCooldown;
            }
            lastAttackTime += Time.deltaTime;
        }


    }

    public void Exit(Enemy Context)
    {
        Debug.Log("공격 종료");
    }
}
