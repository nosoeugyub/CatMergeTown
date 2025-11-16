using UnityEngine;

public abstract class SpendMoneyAction : TriggerAction
{
    public abstract LargeNumber ExecuteAndGetAmount(GameObject activator, LargeNumber requiredAmount);

}