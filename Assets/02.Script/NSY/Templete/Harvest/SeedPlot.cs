// SeedPlot.cs
using System;
using UnityEngine;
using static Utill_Eum;

public class SeedPlot : MonoBehaviour, IInteractable, IZoneInteractable
{
    private HarvestableZone parentZone;
    private bool isPlanted = false;

    public int Priority => 1; // IInteractable

    public void SetParentZone(HarvestableZone zone)
    {
        parentZone = zone;
    }

    public void OnZoneStateChanged(ZoneStateEvent stateName)
    {
        // Zone이 "씨앗 심기" 상태가 되면 활성화
        if (stateName == ZoneStateEvent.Seeding)
        {
            gameObject.SetActive(true);
            isPlanted = false;
            // (씨앗 심기 전의 흙바닥 비주얼로 변경)
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    // 플레이어가 상호작용을 시도
    public InteractionAction GetAction()
    {
        if (!isPlanted)
        {
            return new PlantSeedAction(this); // (PlantSeedAction은 새로 만들어야 함)
        }
        return null;
    }

    // PlantSeedAction이 성공적으로 완료되면 호출
    public void Plant()
    {
        if (isPlanted) return;

        isPlanted = true;
        // (씨앗이 심어진 비주얼로 변경)

        // ** 핵심: 부모 Zone에게 "씨앗 1개 심기 완료"라고 보고
        

        // 자신은 비활성화
        gameObject.SetActive(false);
    }

    public bool Interact(GameObject actor) => false; // GetAction 기반이므로 false

    public void OnZoneStateChanged(ZoneStateEvent stateName, Action onComplete = null)
    {
        throw new NotImplementedException();
    }
}