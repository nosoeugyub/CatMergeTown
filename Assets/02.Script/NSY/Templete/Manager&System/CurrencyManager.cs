using System;
using System.Collections.Generic;
using ALBUSDEV;
using DB;
using UnityEngine;
using static Utill_Eum; // CurrencyType이 여기 있다고 가정

public class CurrencyManager : Singleton<CurrencyManager>
{
    
    /// <summary>
    /// 재화 수량이 변경될 때마다 호출됩니다. (타입, 새 수량)
    /// </summary>
    public event Action<CurrencyType, LargeNumber> OnCurrencyChanged;

    public Dictionary<CurrencyType, CurrencyData> CurrencyDatas { get; private set; }
        = new Dictionary<CurrencyType, CurrencyData>();

    protected override void Awake()
    {
        base.Awake();
       // InitializeCurrencies();
    }

    private void InitializeCurrencies()
    {
        foreach (CurrencyType type in Enum.GetValues(typeof(CurrencyType)))
        {
            if (!CurrencyDatas.ContainsKey(type))
            {
                if (type == CurrencyType.Money)
                {
                    CurrencyDatas.Add(type, new CurrencyData(DataManager.User.MoneyValue, DataManager.User.MoneyIndex));
                }
                else
                {
                    CurrencyDatas.Add(type, new CurrencyData());
                }
            }
        }
    }

    public CurrencyData GetCurrencyData(CurrencyType type)
    {
        if (CurrencyDatas.TryGetValue(type, out CurrencyData data))
        {
            return data;
        }

        Debug.LogWarning($"CurrencyManager에 {type} 재화가 존재하지 않습니다.");
        return null;
    }

    public bool AddCurrency(CurrencyType type, LargeNumber amount)
    {
        CurrencyData data = GetCurrencyData(type);
        if (data == null) return false;

        if (data.AddCurrency(amount))
        {
            if (type == CurrencyType.Money)
            {
                DataManager.User.SetMoney(data.Amount.Value, data.Amount.UnitIndex);
            }
            // 재화 변경 성공 시 글로벌 이벤트 호출
            OnCurrencyChanged?.Invoke(type, data.Amount);
            return true;
        }
        return false;
    }

    public bool SubtractCurrency(CurrencyType type, LargeNumber amount)
    {
        CurrencyData data = GetCurrencyData(type);
        if (data == null)
        {
            return false;
        }

      
        if (data.SubstractCurrency(amount))
        {
           
            if (type == CurrencyType.Money)
            {
                DataManager.User.SetMoney(data.Amount.Value, data.Amount.UnitIndex);
            }
            // 재화 변경 성공 시 글로벌 이벤트 호출
            OnCurrencyChanged?.Invoke(type, data.Amount);
            return true;
        }
        return false;
    }

    public LargeNumber GetAmount(CurrencyType type)
    {
        CurrencyData data = GetCurrencyData(type);
        return data != null ? data.Amount : new LargeNumber(0);
    }

    /// <summary>
    /// Money를 제외한 모든 재화의 총합을 반환합니다.
    /// </summary>
    public LargeNumber GetTotalNonMoneyCurrencyAmount()
    {
        LargeNumber total = new LargeNumber(0);

        foreach (var kvp in CurrencyDatas)
        {
            CurrencyType type = kvp.Key;
            CurrencyData data = kvp.Value;

            // Money 제외
            if (type == CurrencyType.Money)
                continue;

            // null 방어
            if (data == null)
                continue;

            total += data.Amount;
        }

        return total;
    }
}