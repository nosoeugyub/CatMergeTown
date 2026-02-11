using System.Security.Cryptography;
using static GlobalEnum;

public class EnemyRootState : RootState<Enemy>
{
    public EnemyRootState(Enemy context) : base(context)
    {
        // 초기 상태 설정 (예: IDLE)

    }

    public override void Enter()
    {
        // 기본적으로 추적이나 대기 상태로 시작
        ChangeSubState(new EnemyChaseState(context));
        base.Enter();
    }

    public override void Execute()
    {
        // 1.상태 체크 (사망, 스턴 등 현재 적의 상태 확인)
        CheckTransitions();

        // 2. 하위 상태 실행 (HierarchyState의 Execute에서 currentSubState.Execute() 호출됨)
        base.Execute();
    }

    private void CheckTransitions()
    {
        // 사망 체크
        if (context.CurrentCondition.HasFlag(EnemyCondition.Dead))
        {
            // 현재 상태가 이미 DeadState가 아니라면 전환
            if (!(currentSubState is EnemyDeadState))
            {
                ChangeSubState(new EnemyDeadState(context));
            }
            return; // 사망 시 아래 로직 무시
        }

        // 정지(스턴) 체크
        if (context.CurrentCondition.HasFlag(EnemyCondition.Stop))
        {
            //일시 정지의 경우 상태가 변하는 것이 아니라 실제 인게임 상 일시정지 상태에서 적용하기 위해 사용됨
            return;
        }


        if(context.CurrentCondition.HasFlag(EnemyCondition.LockCondition))
        {
            //상태 고정인 경우 다른 상태로 전환하지 않고 무시함
            return;
        }

        //위의 상태는 최상위 상태이기에 넘어가고 아래의 상태 전환 로직에서만 사용
        EnemyCondition ignoreMask = EnemyCondition.None;
        if (currentSubState is EnemyState enemyState)
        {
            ignoreMask = enemyState.GetIgnoreCondition();
        }

        //if (context.CurrentCondition.HasFlag(EnemyCondition.LeaveAttackRange) &&
        //    !ignoreMask.HasFlag(EnemyCondition.LeaveAttackRange))
        //{
        //    ChangeSubState(new EnemyChaseState(context));
        //    return;
        //}

        //if(context.CurrentCondition.HasFlag(EnemyCondition.Chase) &&
        //   !ignoreMask.HasFlag(EnemyCondition.Chase))
        //{
        //    ChangeSubState(new EnemyChaseState(context));
        //    return;
        //}


        if (context.CurrentCondition.HasFlag(EnemyCondition.Attack))
        {
            ChangeSubState(new EnemyAttackState(context));
            return;
        }

        ChangeSubState(new EnemyChaseState(context));

        //현재 변경하려는 상태가 동일한 상태라면 무시
    }


    // 외부(하위 상태)에서 루트에게 상태 변경을 요청할 때 사용할 메서드
    public void SwitchState(BaseState<Enemy> newState)
    {
        ChangeSubState(newState);
    }

    public void SetIgnoreCondition(EnemyCondition condition)
    {
        if (currentSubState is EnemyState enemyState)
        {
            enemyState.SetIgnoreCondition(condition);
        }
    }

}
