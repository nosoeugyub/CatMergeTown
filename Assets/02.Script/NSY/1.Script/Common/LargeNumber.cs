using Newtonsoft.Json;
using System;
using UnityEngine;

[Serializable]
public class LargeNumber : IComparable<LargeNumber>
{
    public event Action<LargeNumber> OnValueChanged;

    // private 설정 예정
    [SerializeField] public double _value;
    [SerializeField] public int _unitIndex;
    public double Value => _value;
    public int UnitIndex => _unitIndex;

    private static readonly string[] Units = {
        "", "K", "M", "B", "T", "aa", "ab", "ac", "ad", "ae", "af", "ag",
        "ah", "ai", "aj", "ak", "al", "am", "an", "ao", "ap", "aq", "ar",
        "as", "at", "au", "av", "aw", "ax", "ay", "az"
    };

    #region Constructors
    public LargeNumber(double value)
    {
        _value = value;
        _unitIndex = 0;
        Normalize();
    }

    public LargeNumber(LargeNumber value)
    {
        _value = value.Value;
        _unitIndex = value.UnitIndex;
        Normalize();
    }

    [JsonConstructor]
    public LargeNumber(double value, int index)
    {
        _value = value;
        _unitIndex = index;
        Normalize();
    }
    #endregion

    #region Core Operations
    private void AddOrSubtract(LargeNumber other, bool isAddition)
    {
        if (UnitIndex == other.UnitIndex)
        {
            _value = isAddition ? Value + other.Value : Value - other.Value;
        }
        else if (UnitIndex > other.UnitIndex)
        {
            double adjusted = other.Value / Math.Pow(1000, UnitIndex - other.UnitIndex);
            _value = isAddition ? Value + adjusted : Value - adjusted;
        }
        else
        {
            double adjusted = Value / Math.Pow(1000, other.UnitIndex - UnitIndex);
            _value = isAddition ? adjusted + other.Value : adjusted - other.Value;
            _unitIndex = other.UnitIndex;
        }
        Normalize();
    }
    #endregion

    #region Public API
    public void Add(LargeNumber other) => AddOrSubtract(other, true);
    public void Multiply(double factor) { _value *= factor; Normalize(); }
    public bool IsZero() => Value == 0 && UnitIndex == 0;
    public double ToRawValue() => Value * Math.Pow(1000, UnitIndex);

    public void Clean() { _value = 0; _unitIndex = 0; }
    public void EventExcute() => OnValueChanged?.Invoke(this);
    #endregion

    #region Normalization
    private void Normalize()
    {
        while (Value >= 1000) { _value /= 1000; _unitIndex++; }
        while (Value < 1 && UnitIndex > 0) { _value *= 1000; _unitIndex--; }

        // 👇 부동소수점 오차 제거용
        if (UnitIndex == 0)
        {
            _value = Math.Round(_value, 6, MidpointRounding.AwayFromZero);
        }

        EventExcute();
    }
    #endregion

    #region Operator Overloads
    public static LargeNumber operator +(LargeNumber n1, LargeNumber n2)
    {
        var result = new LargeNumber(n1.Value, n1.UnitIndex);
        result.AddOrSubtract(n2, true);
        return result;
    }

    public static LargeNumber operator -(LargeNumber n1, LargeNumber n2)
    {
        var result = new LargeNumber(n1.Value, n1.UnitIndex);
        result.AddOrSubtract(n2, false);
        return result;
    }

    public static LargeNumber operator *(LargeNumber n1, double factor)
    {
        var result = new LargeNumber(n1.Value, n1.UnitIndex);
        result.Multiply(factor);
        return result;
    }

    public static LargeNumber operator /(LargeNumber n1, double divisor)
    {
        if (Math.Abs(divisor) < 1e-9)
            throw new DivideByZeroException();
        var result = new LargeNumber(n1.Value / divisor, n1.UnitIndex);
        result.Normalize();
        return result;
    }

    /// <summary>두 LargeNumber를 비교하여 비율(double)을 반환 (예: 0.5f, 1.0f, 2.0f)</summary>
    public static double operator /(LargeNumber n1, LargeNumber n2)
    {
        if (n2.IsZero())
            throw new DivideByZeroException();
        double raw1 = n1.ToRawValue();
        double raw2 = n2.ToRawValue();
        return raw1 / raw2;
    }

    public static bool operator >(LargeNumber n1, LargeNumber n2)
    {
        if (n1.UnitIndex != n2.UnitIndex)
            return n1.UnitIndex > n2.UnitIndex;
        return n1.Value > n2.Value;
    }

    public static bool operator <(LargeNumber n1, LargeNumber n2)
    {
        if (n1.UnitIndex != n2.UnitIndex)
            return n1.UnitIndex < n2.UnitIndex;
        return n1.Value < n2.Value;
    }

    public static bool operator >=(LargeNumber n1, LargeNumber n2)
        => !(n1 < n2);

    public static bool operator <=(LargeNumber n1, LargeNumber n2)
        => !(n1 > n2);
    #endregion

    #region Helpers
    public int CompareTo(LargeNumber other)
    {
        if (other == null) return 1;
        if (this > other) return 1;
        if (this < other) return -1;
        return 0;
    }

    public static LargeNumber Min(LargeNumber a, LargeNumber b) => a <= b ? a : b;
    public static LargeNumber Max(LargeNumber a, LargeNumber b) => a >= b ? a : b;

    public string ToShortString()
    {
        string unit = UnitIndex < Units.Length ? Units[UnitIndex] : $"e{UnitIndex * 3}";
        if (Value >= 100) return $"{(int)Value}{unit}";
        if (Value >= 10) return $"{Math.Round(Value, 1)}{unit}";
        return $"{Math.Round(Value, 2)}{unit}";
    }

    public override string ToString() => ToShortString();
    #endregion
}
