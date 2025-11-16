using UnityEngine;
using static Utill_Eum;

//돈'을 가지고 있는지 확인하는 새로운 '조건' 스크립트


public class PlayerHasMoneyCondition : TriggerCondition
{
    private LargeNumber minimumAmount;
    private SpendMoneyLimitTimeAction _spendMoneyActioln;
    private void Awake()
    {
        minimumAmount = new LargeNumber(1);

        if (TryGetComponent(out _spendMoneyActioln) == false)
        {
            return;
        }
    }

    public override bool IsMet(GameObject activator)
    {
        // Raccoon 싱글톤 인스턴스에서 현재 골드를 확인합니다.
        if (TestPlayer.Instance != null)
        {
            LargeNumber currentgold = CurrencyManager.Instance.GetAmount(CurrencyType.Money);

            if (currentgold.Value == 0 && currentgold.UnitIndex == 0)
            {
                if (_spendMoneyActioln != null && _spendMoneyActioln.CTS != null)
                {
                    _spendMoneyActioln.Stop(activator);
                }
            }
            return currentgold >= minimumAmount;
        }
        return false;
    }
}