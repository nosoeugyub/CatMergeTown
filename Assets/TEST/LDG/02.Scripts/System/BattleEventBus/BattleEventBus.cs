

//전투에 관련한 이벤트를 관리 및 전달하는 정적클래스
using ALBUSDEV;
using System;
using System.Collections.Generic;
using FMODUnity;
using FMOD.Studio;

public class BattleEventBus : Singleton<BattleEventBus>
{
    private static class EventHolder<T> where T : IBattleEvent
    {
        public static Action<T> OnEvent;
    }

    public void Subscribe<T>(Action<T> listener) where T : IBattleEvent
    {
        EventHolder<T>.OnEvent += listener;
    }

    public void Unsubscribe<T>(Action<T> listener) where T : IBattleEvent
    {
        EventHolder<T>.OnEvent -= listener;
    }

    public void Publish<T>(T eventData) where T : IBattleEvent
    {
        // 딕셔너리 조회 없이 바로 정적 필드에 접근하여 호출 (가장 빠름)
        EventHolder<T>.OnEvent?.Invoke(eventData);
    }

    public void ClearListeners()
    {
        //eventListeners.Clear();
    }

}