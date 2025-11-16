// Lumber_SeedingState.cs
using UnityEngine;

public class Lumber_SeedingState : ZoneState
{
    public Lumber_SeedingState(HarvestableZone zone) : base(zone) { }

    public override void Enter()
    {
        Debug.Log("LumberZone: 씨앗 심기 상태 진입");
        // 1. 진행 상황 초기화
        zone.currentProgress = 0;
        zone.requiredProgress = zone.zoneInteractables.Count; // Zone에 배치된 SeedPlot 개수

        // 2. 모든 SeedPlot 활성화
        foreach (var interactable in zone.zoneInteractables)
        {
            var plot = interactable.GetComponent<IZoneInteractable>();
            plot?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.Seeding);
        }
    }

    public override void Execute()
    {
        // 플레이어의 상호작용(ReportProgress)을 기다림
    }

    public override void Exit()
    {
        // 이 상태를 떠날 때 SeedPlot들을 비활성화할 수 있음
        foreach (var interactable in zone.zoneInteractables)
        {
            var plot = interactable.GetComponent<IZoneInteractable>();
            plot?.OnZoneStateChanged(Utill_Eum.ZoneStateEvent.Disable); // (OnZoneStateChanged에서 "Disable" 처리 로직 필요)
        }
    }

    public override void OnProgressReport(Utill_Eum.ZoneStateEvent eventType, GameObject reporter)
    {
  
    }

    public override void OnPlayerTrigger(Character character, bool isEnter)
    {
        // 5. 플레이어 진입 시 씨앗 가방 장착
        if (isEnter)
        {
            character.EquipTool(zone.equipmentTooltpye);
        }
        else
        {
            character.UnequipTool();
        }
    }
}