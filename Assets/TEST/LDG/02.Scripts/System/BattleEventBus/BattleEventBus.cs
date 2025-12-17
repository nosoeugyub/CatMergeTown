

//전투에 관련한 이벤트를 관리 및 전달하는 정적클래스
using ALBUSDEV;
using System;
using System.Collections.Generic;
using FMODUnity;
using FMOD.Studio;

public class BattleEventBus : Singleton<BattleEventBus>
{
    private Dictionary<Type, List<Delegate>> eventListeners = new Dictionary<Type, List<Delegate>>();

    public void Subscribe<T>(Action<T> listener) where T : IBattleEvent
    {
        Type eventType = typeof(T);

        if (!eventListeners.ContainsKey(eventType))
            eventListeners[eventType] = new List<Delegate>();

        eventListeners[eventType].Add(listener);
    }

    public void Unsubscribe<T>(Action<T> listener) where T : IBattleEvent
    {
        Type eventType = typeof(T);

        if (eventListeners.ContainsKey(eventType))
        {
            eventListeners[eventType].Remove(listener);

            if (eventListeners[eventType].Count == 0)
                eventListeners.Remove(eventType);
        }
    }

    public void Publish<T>(T eventData) where T : IBattleEvent
    {
        Type eventType = typeof(T);

        //인보크 하기 전 미리 복사를 하여 삭제된 리스너를 호출하지 않도록 방지
        var listeners = new List<Delegate>(eventListeners[eventType]);

        foreach (var listener in listeners)
        {
            (listener as Action<T>)?.Invoke(eventData);
        }
    }

    public void ClearListeners()
    {
        eventListeners.Clear();
    }

}