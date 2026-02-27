
using static GlobalEnum;

/// <summary>
/// [Logic Base] 실제 패턴 실행 로직을 담당하는 추상 클래스
/// 런타임 변수(타이머, 타겟 위치 등)는 모두 이곳에서 관리합니다.
/// </summary>
public abstract class BossPatternState
{
    protected Enemy context; // 보스 본체
    protected AttackPatternSO data; // 패턴 설정값
    public bool IsFinished { get; protected set; } // 패턴 종료 여부

    protected EnemyCondition ignoreConditons;
    public EnemyCondition IgnoreConditons => ignoreConditons;

    public BossPatternState(Enemy context, AttackPatternSO data)
    {
        this.context = context;
        IsFinished = false;
        this.data = data; // 데이터 할당
        this.ignoreConditons = data.ignoreConditons; // SO의 설정을 그대로 가져옴
    }

    public abstract void Enter();
    public virtual void Execute()
    {
        context.CharacterAnimator.CrossFade(data.patternName, 0.2f);
    }
    public virtual void Exit()
    {
        context.CharacterAnimator.CrossFade("Movement", 0.2f, 0);
    }

    protected abstract void SpawnEffect();
    protected abstract void PerformAttack();

    public virtual bool ShouldStop(EnemyCondition currentEnemyCondition)
    {
        // 현재 상태 중, 무시 설정(ignoreSettings)에 없는 상태가 하나라도 켜져 있다면 중단
        // 예: 현재(Hit), 무시(None) -> 중단 O
        // 예: 현재(Hit), 무시(Hit) -> 중단 X
        EnemyCondition interruptingStates = currentEnemyCondition & ~ignoreConditons;
        return interruptingStates != EnemyCondition.None;
    }

}

/// <summary>
/// [Data Base] 패턴의 설정 정보(데미지, 쿨타임, 프리팹)를 담는 SO
/// </summary>
