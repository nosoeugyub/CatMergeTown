using UnityEngine;
using static Utill_Eum;


public class HarvestableZoneData 
{
    [Header("존 타입 및 필요 장비")]
    public ZoneTypeFruit zoneType;
    public EquipmentType requiredEquipment; // 이 존에 진입 시 플레이어가 장착할 장비

}