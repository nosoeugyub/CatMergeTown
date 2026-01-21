using UnityEngine;
using static GlobalEnum;



/// <summary>
/// [Logic Base] 실제 패턴 실행 로직을 담당하는 추상 클래스
/// 런타임 변수(타이머, 타겟 위치 등)는 모두 이곳에서 관리합니다.
/// </summary>
public abstract class BossPatternState
{
    protected Enemy context; // 보스 본체
    public bool IsFinished { get; protected set; } // 패턴 종료 여부

    protected EnemyCondition ignoreConditons;
    public EnemyCondition IgnoreConditons => ignoreConditons;

    public BossPatternState(Enemy context, EnemyCondition ignoreConditons)
    {
        this.context = context;
        IsFinished = false;
        this.ignoreConditons = ignoreConditons;
    }

    public abstract void Enter();
    public abstract void Execute();
    public abstract void Exit();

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
public abstract class BossAttackPatternSO : ScriptableObject
{
    [Header("Pattern Meta")]
    public string patternName;

    [field: SerializeField]
    public int PatternPriority { get; private set; }

    [Header("Timing")]
    public PatternTimingData timingData;

    [Header("Telegraph")]
    public TelegraphData telegraphData;

    [Header("Attack")]
    public AttackData attackData;

    [Header("Effect")]
    public AttackEffectData effectData;

    [field : SerializeField] public HitEffectData hitEffectData { get; private set; }

    [Header("State Control")]
    [Tooltip("이 패턴 실행 중에 무시할 보스 상태")]
    public EnemyCondition ignoreConditons = EnemyCondition.None;

    // 실행 조건
    public abstract bool CanExecute(Enemy context);

    // 상태 무시 여부
    public virtual bool ShouldIgnoreState()
    {
        return ignoreConditons != EnemyCondition.None;
    }

    /// <summary>
    /// 이 패턴의 실행 State 생성
    /// </summary>
    public abstract BossPatternState CreateState(Enemy context);
}


[System.Serializable]
public class AttackData
{
    public int damage;
    public LayerMask targetLayer;

    //public AttackData()
    //{
    //    damage = 5;
    //    targetLayer = 1 << LayerMask.NameToLayer("Enemy");
    //}

}

[System.Serializable]
public class AttackEffectData
{
    [Tooltip("패턴 시작 후 이펙트가 생성될 시간")]
    public float spawnTime = 0f;

    public string effectPrefabName;
}

[System.Serializable]
public class PatternTimingData
{
    [Tooltip("패턴 전체 지속 시간")]
    public float duration = 3f;
}