using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RPGStatSystem
{
    /// <summary>
    /// 개별 스탯 (HP, 공격력 등)
    /// </summary>
    [Serializable]
    public class Stat
    {
        public float BaseValue;

        private bool isDirty = true;
        private float lastBaseValue = float.MinValue;
        private float _value;

        private readonly List<StatModifier> statModifiers;
        public readonly ReadOnlyCollection<StatModifier> StatModifiers;

        public Stat()
        {
            statModifiers = new List<StatModifier>();
            StatModifiers = statModifiers.AsReadOnly();
        }

        public Stat(float baseValue) : this()
        {
            BaseValue = baseValue;
        }

        /// <summary>
        /// 최종 계산된 스탯 값
        /// </summary>
        public virtual float Value
        {
            get
            {
                if (isDirty || lastBaseValue != BaseValue)
                {
                    lastBaseValue = BaseValue;
                    _value = CalculateFinalValue();
                    isDirty = false;
                }
                return _value;
            }
        }

        /// <summary>
        /// 스탯 수정자 추가
        /// </summary>
        public virtual void AddModifier(StatModifier mod)
        {
            isDirty = true;
            statModifiers.Add(mod);
            statModifiers.Sort(CompareModifierOrder);
        }

        /// <summary>
        /// 특정 출처의 모든 수정자 제거
        /// </summary>
        public virtual bool RemoveAllModifiersFromSource(object source)
        {
            bool didRemove = false;

            for (int i = statModifiers.Count - 1; i >= 0; i--)
            {
                if (statModifiers[i].Source == source)
                {
                    isDirty = true;
                    didRemove = true;
                    statModifiers.RemoveAt(i);
                }
            }

            return didRemove;
        }

        /// <summary>
        /// 특정 수정자 제거
        /// </summary>
        public virtual bool RemoveModifier(StatModifier mod)
        {
            if (statModifiers.Remove(mod))
            {
                isDirty = true;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 모든 수정자 제거
        /// </summary>
        public virtual void ClearModifiers()
        {
            if (statModifiers.Count > 0)
            {
                isDirty = true;
                statModifiers.Clear();
            }
        }

        /// <summary>
        /// 최종 스탯 값 계산
        /// </summary>
        protected virtual float CalculateFinalValue()
        {
            float finalValue = BaseValue;
            float sumPercentAdd = 0;

            for (int i = 0; i < statModifiers.Count; i++)
            {
                StatModifier mod = statModifiers[i];

                if (mod.Type == StatModifierType.Flat)
                {
                    finalValue += mod.Value;
                }
                else if (mod.Type == StatModifierType.PercentAdd)
                {
                    sumPercentAdd += mod.Value;

                    // 다음 수정자가 PercentAdd가 아니거나 마지막이면 적용
                    if (i + 1 >= statModifiers.Count || statModifiers[i + 1].Type != StatModifierType.PercentAdd)
                    {
                        finalValue *= 1 + sumPercentAdd;
                        sumPercentAdd = 0;
                    }
                }
                else if (mod.Type == StatModifierType.PercentMult)
                {
                    finalValue *= 1 + mod.Value;
                }
            }

            return (float)Math.Round(finalValue, 4);
        }

        /// <summary>
        /// 수정자 정렬용 비교 함수
        /// </summary>
        protected virtual int CompareModifierOrder(StatModifier a, StatModifier b)
        {
            if (a.Order < b.Order)
                return -1;
            else if (a.Order > b.Order)
                return 1;
            return 0; // a.Order == b.Order
        }
    }
}