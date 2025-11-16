using UnityEngine;

public class FacilityBuildAction : TriggerAction
{
    [SerializeField] private Facility _facility;

    public override void Execute(GameObject activator)
    {
        FacilityManager.Instance.FacilityData[_facility.Type.ToString()].IsBuild();
        
    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }
}
