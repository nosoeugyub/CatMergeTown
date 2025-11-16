using UnityEngine;
using static Utill_Eum;

//지속적으로 돈을 차감하고, 얼마를 썼는지 반환하는 액션입니다.
public class SpendMoneyOverTimeAction : SpendMoneyAction
{
    public LargeNumber spendAmount = new LargeNumber(5);
    public float spendInterval = 0.1f;
    private float timer = 0f;

    public override void Execute(GameObject activator)
    {
        // 이 액션은 OnTriggerStay에서 직접 호출되므로 이 메소드는 비워둡니다.
    }

    // ProgressTriggerZone이 호출할 특별한 함수
    public override LargeNumber ExecuteAndGetAmount(GameObject activator, LargeNumber requiredAmount)
    {
        timer += Time.deltaTime;
        if (timer >= spendInterval)
        {
            timer = 0f;
            if (CurrencyManager.Instance.SubtractCurrency(CurrencyType.Money, spendAmount))
            {
                // 돈을 쓰는데 성공했다면, 쓴 금액을 반환
                return spendAmount;
            }
        }
        return new LargeNumber(0); // 돈을 쓰지 못했으면 0 반환
    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }
}