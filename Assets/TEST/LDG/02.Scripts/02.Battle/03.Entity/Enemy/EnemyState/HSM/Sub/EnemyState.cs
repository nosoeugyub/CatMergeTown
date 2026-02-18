
// [Implementation] 적의 구체적인 행동 상태들의 공통 부모 (이동, 공격, 대기 등)
// 기존 EnemyState의 역할을 수행합니다.
using UnityEngine;
using static GlobalEnum;

public abstract class EnemyState : BaseState<Enemy>
{
    // 이 상태에서 무시해야 할 조건들 (옵션)
    protected EnemyCondition ignoreCondition;

    protected EnemyState(Enemy context) : base(context) { }

    public virtual EnemyCondition GetIgnoreCondition()
    {
        return EnemyCondition.None;
    }

    // 외부에서 이 상태가 무시해야 할 조건을 설정(주입)하는 메서드
    public void SetIgnoreCondition(EnemyCondition condition)
    {
        ignoreCondition = condition;
    }

    public override void Execute()
    {
        // 모든 적 상태가 공통으로 매 프레임 체크해야 할 로직 (거리 계산 및 조건 갱신)
        UpdateDistanceConditions();

        // 각 상태별 고유 행동 실행
        OnExecute();
    }

    // 자식 클래스들이 구현해야 할 추상 메서드들
    protected abstract void OnExecute(); // 실제 행동 로직

    // [이름 변경] CheckTargetDistance -> UpdateDistanceConditions
    // 단순히 거리만 확인하는 것이 아니라, 조건(Flag)을 실제로 갱신하므로 Update가 더 적절함
    protected virtual void UpdateDistanceConditions()
    {
        if (context.Target == null) return;

        // 공격 범위 확인
        float targetDistance = Vector3.Distance(context.transform.position, context.Target.position);
        bool isOutOfRange = context.CurrentAttackRange < targetDistance;

        // 조건 플래그 갱신 (ApplyCondition 사용)
        ApplyCondition(EnemyCondition.LeaveAttackRange, isOutOfRange);
        ApplyCondition(EnemyCondition.Attack, !isOutOfRange);
    }

    // [이름 변경] SetCondition -> ApplyCondition
    // 무시(ignore) 조건을 체크한 후 선별적으로 적용하므로 Apply가 더 적절함
    protected void ApplyCondition(EnemyCondition condition, bool enable)
    {
        // 설정된 무시 조건에 포함된다면 상태를 변경하지 않고 리턴
        if (ignoreCondition.HasFlag(condition)) return;

        if (enable) context.GetCondition(condition); // Note: GetCondition이 'Add' 역할을 한다고 가정
        else context.LoseCondition(condition);
    }

    // 루트 상태(Root)에 접근하기 위한 헬퍼 프로퍼티
    // (Enemy 클래스에 StateMachine이 RootState라고 가정)
    //protected EnemyRootState RootStateMachine => context.StateMachine as EnemyRootState;
}