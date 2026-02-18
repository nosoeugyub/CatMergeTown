
using UnityEngine;
using static GlobalEnum;


//현재 보스의 경우 공격을 끝내고 다시 공격을 선언하는 메서드가 존재하지 않아서 그부분은 추가해줘야 함
public class EnemyAttackState : EnemyState
{
    private IAttackStrategy attackStrategy; //공격 전략 인터페이스(일반 적, 보스 차별화)

    public EnemyAttackState(Enemy context) : base(context)
    {
        //공격 전략 주입
        attackStrategy = context.AttackStrategy;
    }
    public override void Enter()
    {
        Debug.Log("Enemy Attack State Entered");

        attackStrategy.OnAttackStart(context);
    }
    protected override void OnExecute()
    {
        if (attackStrategy.IsFinished)
        {
            float targetDistance = Vector3.Distance(context.transform.position, context.Target.position);

            // 공격 범위 안이면 공격을 다시 시작 (딜레이 처리는 Strategy 내부의 WaitTime 활용)
            if (targetDistance <= context.CurrentAttackRange)
            {
                attackStrategy.OnAttackStart(context);
            }
        }
        else
        {
            //공격 로직은 따로 구현
            attackStrategy.OnAttackUpdate(context);
        }
    }
    public override void Exit()
    {
        attackStrategy.OnAttackEnd(context);
    }

    public override EnemyCondition GetIgnoreCondition()
    {
        // 전략이 아직 끝나지 않았다면(공격 중이거나 후딜레이 중), 전략이 요구하는 무시 조건을 반환
        if (attackStrategy != null && !attackStrategy.IsFinished)
        {
            return attackStrategy.IgnoreCondition;
        }

        // 전략이 끝났다면(IsFinished == true), 아무것도 무시하지 않음
        // -> 이 순간 RootState는 LeaveAttackRange 등을 체크하여 추적 상태로 전환시킴
        return EnemyCondition.None;
    }

    protected override void UpdateDistanceConditions()
    {
        if (context.Target == null) return;

        if(attackStrategy.IsFinished == false)
        {
            //공격 전략이 LeaveAttackRange 조건을 무시하도록 요구하는 경우, 해당 조건을 강제로 false로 설정
            ApplyCondition(EnemyCondition.LeaveAttackRange, false);
            ApplyCondition(EnemyCondition.Attack, true);
            return;
        }

        // 공격 범위 확인
        float targetDistance = Vector3.Distance(context.transform.position, context.Target.position);
        bool isOutOfRange = context.CurrentAttackRange <= targetDistance;

        // 조건 플래그 갱신 (ApplyCondition 사용)
        ApplyCondition(EnemyCondition.LeaveAttackRange, isOutOfRange);
        ApplyCondition(EnemyCondition.Attack, !isOutOfRange);
    }


}