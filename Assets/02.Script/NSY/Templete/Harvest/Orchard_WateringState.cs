// Orchard_WateringState.cs
using ALBUSDEV.Sound;
using System.Collections;
using UnityEngine;
using static Utill_Eum;

public class Orchard_WateringState : ZoneState
{
    public Orchard_WateringState(HarvestableZone zone) : base(zone) { }

    // ⭐️ 새로 추가: 실행 중인 코루틴의 참조를 저장할 변수
    private Coroutine _stateTransitionCoroutine;

    public override void Enter()
    {
        Debug.Log("OrchardZone: 물 주기 상태 진입");
        // 1. 진행 상황 초기화
        zone.currentProgress = 0;
        // (WateringSpot이 IZoneInteractable을 구현하고 zoneInteractables 리스트에 들어있다고 가정)
        zone.requiredProgress = zone.zoneInteractables.Count;


        foreach (var interactable in zone.zoneInteractables)
        {
            interactable.GetComponent<IZoneInteractable>()?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.Watering);
            //물주기 트리거 활성화
            interactable.GetComponent<FruitTree>().WateringTrigger.gameObject.SetActive(true);
        }
       
    }

    public override void Execute()
    {
    }

    public override void Exit()
    {
        foreach (var interactable in zone.zoneInteractables)
        {
            //물주기 트리거 비활성화
            interactable.GetComponent<FruitTree>().WateringTrigger.gameObject.SetActive(false);
        }
    }

    public override void OnProgressReport(Utill_Eum.ZoneStateEvent eventType, GameObject reporter)
    {
    }

    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        // 5. 플레이어 진입 시 물뿌리개 장착
        if (isEnter)
        {
            // 물뿌리개 장착
            
        }
        else
        {
            // 영역을 벗어나면 물뿌리개 해제
            character.UnequipTool();
        }
    }
}