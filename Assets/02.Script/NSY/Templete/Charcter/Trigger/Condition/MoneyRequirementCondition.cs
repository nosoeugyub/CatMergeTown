using UnityEngine;

public class MoneyRequirementCondition : TriggerCondition
{
    [Tooltip("필요한 돈의 양")]
    public int requiredAmount;

    public override bool IsMet(GameObject activator)
    {
        // 유저 돈 관리) 싱글톤이 있다고 가정
        return false;
    }
}
