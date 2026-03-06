using FMODUnity;
using System;
using System.Diagnostics.Tracing;
using System.Drawing;
using UnityEngine;
using static GlobalEnum;
public interface IBattleEvent { }

#region 아이템
public struct ItemGetEvent : IBattleEvent
{
    public int battleItemID;
    public int itemLevel; //획득할 아이템에 대한 레벨

    public ItemGetEvent(int battleItemID, int itemLevel)
    {
        this.battleItemID = battleItemID;
        this.itemLevel = itemLevel;
    }

}

#endregion

#region 효과음
public struct SFXSoundInvokeEvent : IBattleEvent
{
    //어떤 (사운드)이벤트를 호출할지 + (어디에서)
    public EventReference eventReference;
    public Vector3 position;

    //하위 데이터들은 상황마다 필요여부가 달라짐
    public SoundType soundType;

    public string parameterName;
    public float parameterValue;
    public string parameterLabel;


    public SFXSoundInvokeEvent(SoundType sType, Vector3 pos)
    {
        eventReference = new EventReference();
        position = pos;
        soundType = sType;
        parameterName = null;
        parameterValue = 0f;
        parameterLabel = null;
    }

    public SFXSoundInvokeEvent(EventReference refEvent, Vector3 pos)
    {
        eventReference = refEvent;
        position = pos;
        soundType = SoundType.None;
        parameterName = null;
        parameterValue = 0f;
        parameterLabel = null;
    }

    // 파라미터 (float) 사용하는 경우
    public SFXSoundInvokeEvent(EventReference refEvent, Vector3 pos, string pName, float pValue)
    {
        eventReference = refEvent;
        position = pos;
        soundType = SoundType.None;
        parameterName = pName;
        parameterValue = pValue;
        parameterLabel = null;
    }

    // 파라미터 (Label) 사용하는 경우
    public SFXSoundInvokeEvent(EventReference refEvent, Vector3 pos, string pName, string pLabel)
    {
        eventReference = refEvent;
        position = pos;
        soundType = SoundType.None;
        parameterName = pName;
        parameterValue = 0f;
        parameterLabel = pLabel;
    }

}

#endregion

#region 보상
public struct RewardSelectStartEvent : IBattleEvent { }
public struct RewardSelectEndEvent : IBattleEvent { }
#endregion

#region 웨이브

public struct WaveStartedEvent : IBattleEvent
{
    public WaveInfo waveInfo;
    public WaveStartedEvent(WaveInfo waveInfo) => this.waveInfo = waveInfo;
}

public struct WaveFinishedEvent : IBattleEvent { }

#endregion

#region 적 관련 이벤트
//적 등장
public struct EnemySpawnRequestEvent : IBattleEvent
{
    public SpawnInfo info;
    public EnemySpawnRequestEvent(SpawnInfo info) => this.info = info;
}


//보스 등장 (초기화 + ID 등록)
public struct BossSpawnEvent : IBattleEvent
{
    public int instanceId; // [중요] 누가 나타났는가?
    public string enemyName;
    public float maxHealth;

    public BossSpawnEvent(int id, string name, float maxHp)
    {
        this.instanceId = id;
        this.enemyName = name;
        this.maxHealth = maxHp;
    }
}

// 2. 체력 변경 (해당 ID의 UI 갱신)
public struct BossHealthEvent : IBattleEvent
{
    public int instanceId; // [중요] 누구의 체력인가?
    public float currentHealth;

    public BossHealthEvent(int id, float current)
    {
        this.instanceId = id;
        this.currentHealth = current;
    }
}

// 3. 보스 사망 (해당 ID의 UI 제거)
public struct BossDefeatEvent : IBattleEvent
{
    public int instanceId; // [중요] 누가 죽었는가?

    public BossDefeatEvent(int id)
    {
        this.instanceId = id;
    }
}

//적 사망
public struct EnemySlayedEvent : IBattleEvent
{
    public EnemyType type;
    public IDamageable context;

    public EnemySlayedEvent(EnemyType type, IDamageable context)
    {
        this.type = type;
        this.context = context;
    }

}

//적 피격시 효과(이펙트, 위치 전달)
public struct HitEffectEvent : IBattleEvent
{
    public HitParticleType particleType;
    public Vector3 position;

    public HitEffectEvent(HitParticleType particleType, Vector3 position)
    {
        this.particleType = particleType;
        this.position = position;
    }
}


public struct GiveExpEvent : IBattleEvent
{
    public EnemyType type;
    public IDamageable context;

    public GiveExpEvent(EnemyType type, IDamageable context)
    {
        this.type = type;
        this.context = context;
    }
}

public struct EnemyMergeEvent : IBattleEvent
{
    public EnemyType type;

    public int mergeCount;
    
    public Enemy enemyBase;

    public EnemyMergeEvent(Enemy enemyBase, EnemyType type, int mergeCount)
    {
        this.type = type;
        this.mergeCount = mergeCount;
        this.enemyBase = enemyBase;
    }
}



#endregion

#region 스테이지 클리어

//public struct StageClearEvent : IBattleEvent
//{
//    double score; //점수
//    double killCount; //처리 횟수
//}
#endregion

#region 카메라 이벤트

//카메라 쉐이킹
public struct CameraShakeEvent : IBattleEvent
{
    public Vector3 senderPos; //이벤트 발행자의 위치정보(너무 멀 경우 쉐이킹 X)
    
    public ShakePriority priority; //흔들림 우선도
    public float intensity; //흔들림 강도
    public float duration; //흔들림 지속 시간

    public CameraShakeEvent(Vector3 senderPos, ShakePriority priority, float intensity, float duration)
    {
        this.senderPos = senderPos;

        this.priority = priority;
        this.intensity = intensity;
        this.duration = duration;
    }
}
#endregion