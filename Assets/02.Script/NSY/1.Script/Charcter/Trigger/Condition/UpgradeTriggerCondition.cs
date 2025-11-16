using UnityEngine;


//업그레이드 트리거 조건 
public class UpgradeTriggerCondition : TriggerCondition
{
    public override bool IsMet(GameObject activator)
    {
        return true;
    }

}
