using UnityEngine;

public class AlwaysTrueCondition : TriggerCondition
{
    public override bool IsMet(GameObject activator)
    {
        return true;
    }
}
