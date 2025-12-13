

//전투에 관련한 이벤트를 관리 및 전달하는 정적클래스
using ALBUSDEV;
using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;

public class BattleEventBus : Singleton<BattleEventBus>
{
    private Dictionary<Type, List<Delegate>> eventListeners =new Dictionary<Type, List<Delegate>>();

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

        if (eventListeners.ContainsKey(eventType))
        {
            foreach (var listener in eventListeners[eventType])
            {
                (listener as Action<T>)?.Invoke(eventData);
            }
        }
    }

    public void ClearListeners()
    {
        eventListeners.Clear();
    }

}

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