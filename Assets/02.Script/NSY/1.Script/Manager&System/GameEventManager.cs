using System;
using UnityEditor;
using UnityEngine;
using static Utill_Eum; // enum 정의가 있는 곳

public static class GameEventManager
{
    // ========== 기존 비-미션 이벤트들 ==========
    public delegate bool CharacterCanStackObj();
    public static event CharacterCanStackObj CharacterCanStackObj_Event;

    public static bool CharacterCanStackObj_Handler()
    {
        if (CharacterCanStackObj_Event == null) return true;
        foreach (Delegate del in CharacterCanStackObj_Event.GetInvocationList())
        {
            var handler = (CharacterCanStackObj)del;
            if (!handler.Invoke()) 
                return false;
        }
        return true;
    }

    public delegate double Get_JuicePrice(JuiceData data);
    public static event Get_JuicePrice Get_JuicePrice_Event;
    public static double Get_JuicePrice_Handler(JuiceData data)
    {
        return Get_JuicePrice_Event?.Invoke(data) ?? 0f; // 구독자 없으면 0 반환
    }

    public delegate void UpgardeComplete(UpgradeData data);
    public static event UpgardeComplete UpgardeComplete_Event;

    public static void UpgardeComplete_Handler(UpgradeData data)
    {
        UpgardeComplete_Event?.Invoke(data);
    }

    // ========== 미션 시스템 이벤트 ==========

    // --- 미션 진행 통합 방송 채널 ---
    public static event Action<MissionClearConditionType, missionClearCondition_Target, int> OnActionReported;

    /// <summary>
    /// 플레이어가 미션 관련 행동을 했을 때 호출합니다. (횟수/값/해제 통합)
    /// </summary>
    /// <param name="value">횟수 증가량 (예: 1) 또는 현재 총 값 (예: 현재 돈)</param>
    public static void ReportAction(MissionClearConditionType actionType, missionClearCondition_Target targetType, int value)
    {
        OnActionReported?.Invoke(actionType, targetType, value);
    }

    // --- 미션 UI 업데이트용 이벤트 ---
    public static event Action<ActiveMission> OnMissionStarted;
    public static event Action<ActiveMission> OnMissionProgressUpdated;
    public static event Action OnAllMissionsCompleted; 

    // --- 미션 UI 방송용 헬퍼 함수 ---
    public static void BroadcastMissionStarted(ActiveMission mission)
    {
        OnMissionStarted?.Invoke(mission);
    }
    public static void BroadcastMissionProgressUpdated(ActiveMission mission)
    {
        OnMissionProgressUpdated?.Invoke(mission);
    }
    public static void BroadcastAllMissionsCompleted() // <--- 파라미터 제거
    {
        OnAllMissionsCompleted?.Invoke(); // <--- 파라미터 없이 호출
    }

    #region 업그레이드 관련 이벤트
    public delegate int Get_UpgradeLevelPrice(PoolType _pooltype , UpgradeItemType upgradetpye); //해당타입의 업그레이드 벨류알기
    public static event Get_UpgradeLevelPrice Get_UpgradeLevelPrice_Event;

    public static int Get_UpgradeLevelPrice_Event_Handler(PoolType _pooltype, UpgradeItemType upgradetpye)
    {
        if (Get_UpgradeLevelPrice_Event == null)
        {
            return 0; // 아무도 구독하지 않았으면 0 반환
        }

        // 1. ⭐️ 이벤트에 "구독"된 모든 함수(JuiceMaker의 Get_UpgradeValue) 목록을 가져옵니다.
        System.Delegate[] subscribers = Get_UpgradeLevelPrice_Event.GetInvocationList();

        // 2. ⭐️ 모든 구독자에게 "순서대로" 물어봅니다.
        foreach (System.Delegate subscriber in subscribers)
        {
            try
            {
                // 3. 함수를 직접 호출(Invoke)하여 결과를 받습니다.
                int result = ((System.Func<PoolType, UpgradeItemType, int>)subscriber).Invoke(_pooltype, upgradetpye);

                // 4. ⭐️⭐️⭐️ 받은 결과가 -1이 아니라면 (예: "10")
                //    이것이 우리가 찾던 "진짜" 값이므로, 즉시 반환하고 종료합니다.
                if (result != -1)
                {
                    return result; // (예: 10을 반환)
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[GameEventManager] Get_UpgradeLevelPrice_Event_Handler 오류: {ex.Message}");
            }
        }

        // 5. 모든 구독자에게 물어봤지만, 전부 -1만 반환한 경우
        //    (또는 아무도 유효한 값을 주지 않은 경우) 0을 반환합니다.
        return 0;
    }



    #endregion
    #region 캐릭터 관련 이벤트
    //매개변수 캐릭터를 가만히 있게 
    public delegate void CharacterStop(GameObject character);
    public static event CharacterStop CharacterStopEvent;

    public static void CharacterStop_Handler(GameObject character)
    {
        CharacterStopEvent?.Invoke(character);
    }

    //매개변수 캐릭터를 가만히 있게 
    public delegate void CharacterPlay(GameObject character);
    public static event CharacterPlay CharacterPlayEvent;

    public static void CharacterPlay_Handler(GameObject character)
    {
        CharacterPlayEvent?.Invoke(character);
    }

    #endregion

    #region 튜토리얼
    /// <summary>
    /// 튜토리얼 조건이 달성되었을 때 발생하는 이벤트.
    /// TutorialManager가 이 이벤트를 구독(Subscribe)합니다.
    /// </summary>
    public static event Action<TutorialCondition, TutorialAction> OnTutorialConditionMet;

    /// <summary>
    /// [핵심] 외부(예: 트리거)에서 튜토리얼 조건 달성을 알릴 때 호출하는 함수.
    /// (요청하신 'TutorialCoplelte(condition, action)'의 역할을 합니다)
    /// </summary>
    public static void NotifyTutorialConditionMet(TutorialCondition condition, TutorialAction action)
    {
        // 이 이벤트를 구독하는 리스너(TutorialManager)가 있다면 이벤트 호출
        OnTutorialConditionMet?.Invoke(condition, action);
    }

    // ⭐️ [신규] 씨앗 심기 진행도 업데이트 이벤트 (현재 개수, 총 개수)
    public static event Action<int, int> OnSeedProgressUpdated;

    // ⭐️ [신규] 위 이벤트를 방송하는 함수
    public static void NotifySeedProgressUpdated(int current, int total)
    {
        OnSeedProgressUpdated?.Invoke(current, total);
    }
    #endregion
}