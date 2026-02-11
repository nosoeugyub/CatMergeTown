using UnityEngine;
using RPGStatSystem;
using static GlobalEnum;

public class MoveState : IState<Enemy>
{
    private Transform _target;

    // 무기 유무에 따라 결정될 공격 감지 범위
    private float _currentDetectRange;

    public void Enter(Enemy context)
    {
        // 타겟 초기화
        _target = context.Target;
        if (_target == null) return;

        // [핵심 로직] 무기를 들고 있냐 없냐에 따라 '감지 범위'만 다르게 설정
        if (context.CurrentWeapon != null)
        {
            // 무기 사거리 사용
            _currentDetectRange = context.CurrentWeapon.GetStatus().AttackRange;
        }
        else
        {
            // 기본 스탯 사거리 사용
            _currentDetectRange = context.Stats.GetStatValue(StatType.AttackRange);
        }
    }

    public void Excute(Enemy context)
    {
        if (_target == null) return;

        // 1. 거리 계산
        float distance = Vector3.Distance(context.transform.position, _target.position);

        // 2. 사거리 진입 체크
        // 설정된 _currentDetectRange보다 가까워지면 공격 상태로 전환
        if (distance <= _currentDetectRange)
        {
            // 사거리 벗어남 조건 해제
            Debug.Log("공격 범위 들어감");
            context.LoseCondition(EnemyCondition.LeaveAttackRange);

            // 통합된 AttackState로 전환 (앞서 만든 클래스)
            //context.StateMachine.ChangeState(new AttackState());
        }
        else
        {
            // 사거리가 안 닿으면 계속 이동
            context.Move();
        }

        // (선택 사항) 이동 중에도 타겟을 바라보는 로직이 필요하다면 추가
        // context.transform.LookAt(_target); 
    }

    public void Exit(Enemy context)
    {
        // 이동 멈춤
        context.StopMove();
    }
}