
using System;
using System.Collections.Generic;
using UnityEngine;

[AutoRegister(priority: 6)]
public class StageClearInvoker
{
    [SerializeField] private List<string> exportKeys;
    //지금 현재는 단순 스테이지 클리어 정보만 담고 있지만 추후 플레이어 관련 정보나 점수도 전달 할 수 있는 여지 주기
    public event Action<ClearData> OnStageCleared;

    public void TriggerClear()
    {
        ClearData clearData = new ClearData();
        var storage = ServiceLocator.Instance.Get<InGameDataStorage>();

        foreach (var key in exportKeys)
        {
            // 저장소에서 현재 값을 가져옴 (없으면 무시하거나 0 처리)
            object value = storage.GetData<object>(key);
            clearData.Add(key, value);
        }

        OnStageCleared?.Invoke(clearData);
    }

    
}

public class ClearData
{
    public Dictionary<string, object> Data { get; private set; }

    public ClearData()
    {
        Data = new Dictionary<string, object>();
    }

    // 데이터 추가 함수
    public void Add(string key, object value)
    {
        Data[key] = value;
    }

    // 데이터 꺼내기 편하게 헬퍼 함수
    public T Get<T>(string key)
    {
        if (Data.TryGetValue(key, out object value))
            return (T)value;
        return default;
    }
}
