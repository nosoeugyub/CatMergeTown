using ALBUSDEV.Sound;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using System;
using System.Threading;
using UnityEngine;
using static Utill_Eum;

public class SpendMoneyLimitTimeAction : SpendMoneyAction
{
    // 최대 소진 시간 (초)
    public float maxDuration = 1f;


    private CancellationTokenSource _cts;
    public CancellationTokenSource CTS => _cts;

    private LargeNumber _zero;

    private void Awake()
    {
        _zero = new LargeNumber(0);
    }

    public override void Execute(GameObject activator)
    {
        // OnTriggerStay에서 직접 호출되므로 비워둠
    }

    /// <summary>
    /// 프레임마다 소진할 금액 계산
    /// </summary>
    public override LargeNumber ExecuteAndGetAmount(GameObject activator, LargeNumber requiredAmount)
    {
        // 수정 1: CurrencyManager에서 돈(Money)의 현재 수량을 가져옵니다.
        LargeNumber playerGold = CurrencyManager.Instance.GetAmount(CurrencyType.Money);

        // 이번 프레임 최대 소진량 계산
        LargeNumber tempAmount = requiredAmount / maxDuration;
        tempAmount = tempAmount * Time.deltaTime;
        LargeNumber maxSpendThisFrame = tempAmount;

        // 실제 소진 가능한 금액: 플레이어가 가진 돈과 maxSpendThisFrame, 남은 requiredAmount 중 최소
        LargeNumber spendAmount = LargeNumber.Min(LargeNumber.Min(playerGold, maxSpendThisFrame), requiredAmount);

        // 수정 2: CurrencyManager를 통해 돈(Money)을 차감합니다.
        if (spendAmount > _zero && CurrencyManager.Instance.SubtractCurrency(CurrencyType.Money, spendAmount))
        {
            if (_cts == null)
            {
                _cts = new();
                _ = SoundManager.Instance.PlaySFXLoop(SFX.SE_SpendMoney_v2, _cts);
            }
            Utill_Extension.Production(this.transform, GamePlayData.Player.transform, Vector3.up * 1.5f, Utill_Standard.vector3one * 1.5f).Forget();

            //TestPlayer.Instance.TrySpendGold(spendAmount);
            Debug.Log($":::: spendMoney");
            return spendAmount;
        }

        return new LargeNumber(0);
    }

    public override void Stop(GameObject activator)
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts = null;
        }
        //throw new NotImplementedException();
    }
}
