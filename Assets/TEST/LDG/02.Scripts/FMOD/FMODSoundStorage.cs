

//UI 및 참조하기 힘든 효과음들을 보관하는 용도로 사용하는 클래스입니다.
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Audio/Sound Storage")]
public class FMODSoundStorage : ScriptableObject
{
    public List<SoundData> soundDatas = new List<SoundData>();

    private Dictionary<SoundType, EventReference> _soundDict;

    public void Initialize()
    {
        _soundDict = new Dictionary<SoundType, EventReference>();
        foreach (var data in soundDatas)
        {
            if (!_soundDict.ContainsKey(data.type))
                _soundDict.Add(data.type, data.eventRef);
        }
    }

    public EventReference GetEvent(SoundType type)
    {
        if (_soundDict == null) Initialize();

        if (_soundDict.TryGetValue(type, out EventReference refVal))
            return refVal;

        Debug.LogWarning($"SoundType {type} is not registered in Repository!");
        return new EventReference();
    }
}

public enum SoundType
{
    None = 0,
    UI_Click,
    UI_Confirm,
    Player_LevelUp,
    BGM_Battle_01
}

[System.Serializable]
public struct SoundData
{
    public SoundType type;
    public EventReference eventRef;
}