using System;
using UnityEngine; // [Serializable]을 사용하기 위해 필요할 수 있습니다.

/// <summary>
/// 단일 재화의 데이터를 관리하는 클래스
/// </summary>
[Serializable] // 인스펙터 노출이나 직렬화를 위해 붙여두는 것이 좋습니다.
public class CurrencyData
{
    // [SerializeField] // 디버깅 시 인스펙터에서 보려면 추가
    private LargeNumber _amount;
    public LargeNumber Amount => _amount;

    // 값이 변경될 때마다 호출되는 이벤트
    private Action<LargeNumber> OnValueChanged;

    public CurrencyData()
    {
        _amount = new LargeNumber(0);
    }

    public CurrencyData(double value, int index)
    {
        _amount = new LargeNumber(value, index);
    }

    public CurrencyData(LargeNumber largeNumber)
    {
        _amount = largeNumber;
    }

    /// <summary>
    /// 재화 변경 이벤트를 구독합니다.
    /// </summary>
    public void RegisterValueChangedEvent(Action<LargeNumber> action)
    {
        OnValueChanged += action;
    }

    /// <summary>
    /// 재화 변경 이벤트를 구독 해제합니다.
    /// </summary>
    public void UnregisterValueChangedEvent(Action<LargeNumber> action)
    {
        OnValueChanged -= action;
    }

    /// <summary>
    /// 재화를 수량만큼 증가시킵니다.
    /// </summary>
    public bool AddCurrency(LargeNumber amount)
    {
        if (amount <= new LargeNumber(0)) return false; // 0 이하의 값은 무시

        _amount.Add(amount);
        OnValueChanged?.Invoke(_amount); // 이벤트 호출
        return true;
    }

    /// <summary>
    /// 재화를 수량만큼 차감합니다. (수량이 충분해야 함)
    /// </summary>
    public bool SubstractCurrency(LargeNumber amount)
    {
        if (amount <= new LargeNumber(0)) return false; // 0 이하의 값은 무시

        // 가진 돈보다 많이 빼려고 하면 실패
        if (_amount < amount)
        {
            return false;
        }

        _amount -= amount;
        OnValueChanged?.Invoke(_amount); // 이벤트 호출
        return true;
    }
}