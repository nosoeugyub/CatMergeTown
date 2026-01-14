using FMODUnity;
using System;
using System.Diagnostics.Tracing;
using UnityEngine;
using static GlobalEnum;
public interface IBattleEvent { }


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

public struct RewardSelectStartEvent : IBattleEvent { }
public struct RewardSelectEndEvent : IBattleEvent { }
