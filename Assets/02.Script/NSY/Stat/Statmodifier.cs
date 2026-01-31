using System;

namespace RPGStatSystem
{
    /// <summary>
    /// 스탯을 수정하는 효과 (장비, 버프, 디버프 등)
    /// </summary>
    public class StatModifier
    {
        public readonly float Value;
        public readonly StatModifierType Type;
        public readonly int Order;
        public readonly object Source; // 수정자의 출처 (장비, 스킬 등)

        public StatModifier(float value, StatModifierType type, int order, object source)
        {
            Value = value;
            Type = type;
            Order = order;
            Source = source;
        }

        // Order가 없는 간단한 생성자
        public StatModifier(float value, StatModifierType type) : this(value, type, (int)type, null) { }

        public StatModifier(float value, StatModifierType type, object source) : this(value, type, (int)type, source) { }
    }
}