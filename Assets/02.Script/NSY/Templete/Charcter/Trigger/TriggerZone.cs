// Scripts/Triggers/TriggerZone.cs
using UnityEngine;
using System.Collections.Generic;
using System.Linq; // .All() 메소드를 사용하기 위해 필요

[RequireComponent(typeof(Collider))] // 트리거는 반드시 콜라이더가 있어야 함
public class TriggerZone : MonoBehaviour
{
    [Header("트리거 조건 (모두 만족해야 함)")]
    [Tooltip("여기에 이 트리거가 발동되기 위한 '조건' 컴포넌트들을 연결하세요.")]
    public List<TriggerCondition> conditions;

    [Header("트리거 액션 (순서대로 실행)")]
    [Tooltip("조건이 만족되었을 때 실행될 '액션' 컴포넌트들을 연결하세요.")]
    public List<TriggerAction> actions;

    private List<Character> lastEnteredPlayer = new();

    private void OnTriggerEnter(Collider other)
    {
        Character player = other.GetComponent<Character>();
        if (player != null)
        {
            lastEnteredPlayer.Add(player);
            // 플레이어가 들어오는 '순간'에 한 번 체크
            CheckConditionsAndExecute(player.gameObject);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Character player = other.GetComponent<Character>();
        if (player != null && lastEnteredPlayer.Contains(player))
        {
            lastEnteredPlayer.Remove(player);
            CheckConditionsAndStop(other.gameObject);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // 플레이어가 영역 '안에 머무르는 동안' 계속 체크
        if (lastEnteredPlayer != null)
        {
            int count = lastEnteredPlayer.Count;
            for(int i = 0; i<count; i++)
            {
                if (lastEnteredPlayer.Count <= i) break;
                CheckConditionsAndExecute(lastEnteredPlayer[i].gameObject);
            }
        }
    }

    private void CheckConditionsAndExecute(GameObject activator)
    {
        // conditions 리스트가 비어있거나, 리스트의 모든 조건이 IsMet()에서 true를 반환하는지 확인
        bool allConditionsMet = (conditions == null || conditions.Count == 0 || conditions.All(c => c.IsMet(activator)));

        if (allConditionsMet)
        {
            // 모든 조건이 만족되었으면, 모든 액션을 순서대로 실행
            foreach (var action in actions)
            {
                if (action != null)
                {
                    action.Execute(activator);
                }
            }
        }
    }

    private void CheckConditionsAndStop(GameObject activator)
    {
        // 모든 조건이 만족되었으면, 모든 액션을 순서대로 실행
        foreach (var action in actions)
        {
            if (action != null)
            {
                action.Stop(activator);
            }
        }
    }
}