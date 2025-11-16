using UnityEngine;

public class BuildTriggerImageSetter : TriggerImageSetter
{
    [SerializeField] private Facility _facility;
    protected override string GetKey()
    {
        string key = "";
        switch (_facility.Type.facilityKey)
        {
            case Utill_Eum.FacilityKey.JuiceMaker: key = "MakerPlace"; break;
            case Utill_Eum.FacilityKey.DisplayStand: key = "JuicePlace"; break;
            case Utill_Eum.FacilityKey.SalesCounter: key = "Shop"; break;
            case Utill_Eum.FacilityKey.FruitZone: key = "Seed"; break;
            default: return null;
        }

        return key;
    }
}
