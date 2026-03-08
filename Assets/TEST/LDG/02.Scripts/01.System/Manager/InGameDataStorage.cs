
using System.Collections.Generic;
using UnityEngine;

[RegisterService(priority: 3)]
public class InGameDataStorage
{
    //관련 기능들을 담은 딕셔너리
    //미리 제작이 아닌 사용처에서 등록
    private Dictionary<string, object> _inGameDatas = new Dictionary<string, object>();

    // 데이터 등록/갱신
    public void SetData<T>(string key, T value)
    {
        if (_inGameDatas.ContainsKey(key))
            _inGameDatas[key] = value;
        else
            _inGameDatas.Add(key, value);
    }

    // 데이터 가져오기
    public T GetData<T>(string key, T defaultValue = default)
    {
        if (_inGameDatas.TryGetValue(key, out object value))
        {
            return (T)value;
        }
        Debug.LogWarning($"[DataRepository] {key}가 없어 기본값 {defaultValue}로 등록합니다.");
        SetData(key, defaultValue);
        return defaultValue;
    }

    public void AddData(string key, int amount)
    {
        // 내부에서 Get -> 더하기 -> Set을 한 번에 처리
        int current = GetData<int>(key);
        SetData(key, current + amount);
    }

}

public static class InGameDataKeys
{
    public const string TotalKills = "TotalKills";
    public const string GoldEarned = "GoldEarned";
    public const string StageScores = "StageScores";
    
}