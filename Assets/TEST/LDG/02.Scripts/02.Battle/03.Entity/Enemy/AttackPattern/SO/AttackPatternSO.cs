using UnityEngine;
using static GlobalEnum;

public abstract class AttackPatternSO : ScriptableObject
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