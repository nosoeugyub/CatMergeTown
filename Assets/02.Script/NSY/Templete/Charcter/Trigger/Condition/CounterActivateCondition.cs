// Scripts/Triggers/Conditions/CustomerAtCounterCondition.cs
using UnityEngine;

public class CounterActivateCondition : TriggerCondition
{
    public override bool IsMet(GameObject activator)
    {
        if (activator.layer == LayerMask.NameToLayer("Player"))
        {
            return true;
        }
        else if (activator.layer == LayerMask.NameToLayer("Worker"))
        {
            if (activator.TryGetComponent(out Worker worker) == false) return false;
            if (worker.CurrentWorkType != WorkType.Sales) return false;
            return true;
        }

        return false;
    }
}