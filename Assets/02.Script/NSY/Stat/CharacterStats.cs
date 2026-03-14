using System;
using System.Collections.Generic;
using UnityEngine;

namespace RPGStatSystem
{
    /// <summary>
    /// 캐릭터의 모든 스탯을 관리하는 메인 클래스
    /// </summary>
    public class CharacterStats : MonoBehaviour
    {
        // 스탯 딕셔너리
        private Dictionary<StatType, Stat> stats = new Dictionary<StatType, Stat>();

        // 이벤트
        public event Action<StatType, float, float> OnStatChanged; // StatType, OldValue, NewValue
        public event Action OnDeath;
        public event Action<float> OnHealthChanged;
        public event Action<float> OnManaChanged;

        // 캐릭터 정보
        [Header("캐릭터 정보")]
        public string characterName = "캐릭터";
        public bool isEnemy = false;

        // 기본 스탯 설정
        [Header("기본 능력치")]
        [SerializeField] private float baseMaxHealth = 100f;
        [SerializeField] private float baseMaxMana = 50f;
        [SerializeField] private float baseAttackPower = 10f;
        [SerializeField] private float baseDefense = 5f;
        [SerializeField] private float baseMoveSpeed = 5f;

        //추가 스텟
        [SerializeField] private float baseAttackCoolDown = 2f;
        [SerializeField] private float baseAttackRange = 3f;

        [SerializeField] private float baseDeathDuration = 3f; // 사망 처리까지의 걸리는 시간(예: 사망 애니메이션 재생 시간)

        private bool isDead = false;
        public bool IsDead => isDead;

        private void Awake()
        {
            InitializeStats();
        }

        /// <summary>
        /// 스탯 초기화
        /// </summary>
        private void InitializeStats()
        {
            // 모든 스탯 타입에 대해 Stat 객체 생성
            foreach (StatType statType in Enum.GetValues(typeof(StatType)))
            {
                stats[statType] = new Stat(GetBaseStatValue(statType));
            }

            // 현재 체력/마나를 최대치로 설정
            SetCurrentHealth(GetStatValue(StatType.MaxHealth));
            SetCurrentMana(GetStatValue(StatType.MaxMana));
        }

        /// <summary>
        /// 기본 스탯 값 반환
        /// </summary>
        private float GetBaseStatValue(StatType statType)
        {
            switch (statType)
            {
                case StatType.MaxHealth: return baseMaxHealth;
                case StatType.MaxMana: return baseMaxMana;
                case StatType.MaxStamina: return 100f;
                case StatType.AttackPower: return baseAttackPower;
                case StatType.Defense: return baseDefense;
                case StatType.MoveSpeed: return baseMoveSpeed;
                case StatType.CriticalRate: return 0.05f; // 5%
                case StatType.CriticalDamage: return 0.5f; // 150%
                case StatType.AttackSpeed: return 1f;
                case StatType.Level: return 1f;
                case StatType.AttackCoolDown: return baseAttackCoolDown;
                case StatType.AttackRange: return baseAttackRange;
                case StatType.DeathDuration: return baseDeathDuration;

                default: return 0f;
            }
        }

        /// <summary>
        /// 스탯 값 가져오기
        /// </summary>
        public float GetStatValue(StatType statType)
        {
            if (stats.TryGetValue(statType, out Stat stat))
            {
                return stat.Value;
            }
            return 0f;
        }

        /// <summary>
        /// 베이스 스탯 값 설정
        /// </summary>
        public void SetBaseStatValue(StatType statType, float value)
        {
            if (stats.TryGetValue(statType, out Stat stat))
            {
                float oldValue = stat.Value;
                stat.BaseValue = value;
                float newValue = stat.Value;

                if (oldValue != newValue)
                {
                    OnStatChanged?.Invoke(statType, oldValue, newValue);
                }
            }
        }

        /// <summary>
        /// 스탯 수정자 추가
        /// </summary>
        public void AddStatModifier(StatType statType, StatModifier modifier)
        {
            if (stats.TryGetValue(statType, out Stat stat))
            {
                float oldValue = stat.Value;
                stat.AddModifier(modifier);
                float newValue = stat.Value;

                if (oldValue != newValue)
                {
                    OnStatChanged?.Invoke(statType, oldValue, newValue);
                }
            }
        }

        /// <summary>
        /// 특정 출처의 모든 스탯 수정자 제거
        /// </summary>
        public void RemoveAllModifiersFromSource(object source)
        {
            foreach (var kvp in stats)
            {
                float oldValue = kvp.Value.Value;
                if (kvp.Value.RemoveAllModifiersFromSource(source))
                {
                    float newValue = kvp.Value.Value;
                    if (oldValue != newValue)
                    {
                        OnStatChanged?.Invoke(kvp.Key, oldValue, newValue);
                    }
                }
            }
        }

        /// <summary>
        /// 모든 스탯 수정자 초기화
        /// </summary>
        public void ClearAllModifiers()
        {
            foreach (var kvp in stats)
            {
                float oldValue = kvp.Value.Value;
                kvp.Value.ClearModifiers();
                float newValue = kvp.Value.Value;

                if (oldValue != newValue)
                {
                    OnStatChanged?.Invoke(kvp.Key, oldValue, newValue);
                }
            }
        }

        /// <summary>
        /// 현재 체력 설정
        /// </summary>
        public void SetCurrentHealth(float value)
        {
            float maxHealth = GetStatValue(StatType.MaxHealth);
            float clampedValue = Mathf.Clamp(value, 0, maxHealth);

            SetBaseStatValue(StatType.Health, clampedValue);
            OnHealthChanged?.Invoke(clampedValue);

            if (clampedValue <= 0 && !isDead)
            {
                Die();
            }
        }

        /// <summary>
        /// 현재 마나 설정
        /// </summary>
        public void SetCurrentMana(float value)
        {
            float maxMana = GetStatValue(StatType.MaxMana);
            float clampedValue = Mathf.Clamp(value, 0, maxMana);

            SetBaseStatValue(StatType.Mana, clampedValue);
            OnManaChanged?.Invoke(clampedValue);
        }

        /// <summary>
        /// 데미지 받기
        /// </summary>
        public void TakeDamage(float damage)
        {
            if (isDead) return;

            float defense = GetStatValue(StatType.Defense);
            float actualDamage = Mathf.Max(damage - defense, 1); // 최소 1 데미지

            float currentHealth = GetStatValue(StatType.Health);
            SetCurrentHealth(currentHealth - actualDamage);

            Debug.Log($"{characterName}이(가) {actualDamage} 데미지를 받았습니다. (남은 체력: {GetStatValue(StatType.Health)})");
        }

        /// <summary>
        /// 힐 받기
        /// </summary>
        public void Heal(float amount)
        {
            if (isDead) return;

            float currentHealth = GetStatValue(StatType.Health);
            SetCurrentHealth(currentHealth + amount);

            Debug.Log($"{characterName}이(가) {amount} 체력을 회복했습니다. (현재 체력: {GetStatValue(StatType.Health)})");
        }

        /// <summary>
        /// 마나 소비
        /// </summary>
        public bool UseMana(float amount)
        {
            float currentMana = GetStatValue(StatType.Mana);

            if (currentMana >= amount)
            {
                SetCurrentMana(currentMana - amount);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 마나 회복
        /// </summary>
        public void RestoreMana(float amount)
        {
            float currentMana = GetStatValue(StatType.Mana);
            SetCurrentMana(currentMana + amount);
        }

        /// <summary>
        /// 사망 처리
        /// </summary>
        private void Die()
        {
            isDead = true;
            OnDeath?.Invoke();
            Debug.Log($"{characterName}이(가) 사망했습니다!");
        }

        /// <summary>
        /// 부활
        /// </summary>
        public void Revive(float healthPercent = 0.5f)
        {
            isDead = false;
            float maxHealth = GetStatValue(StatType.MaxHealth);
            SetCurrentHealth(maxHealth * healthPercent);
            Debug.Log($"{characterName}이(가) 부활했습니다!");
        }

        /// <summary>
        /// 레벨업
        /// </summary>
        public void LevelUp()
        {
            SetBaseStatValue(StatType.Level, GetStatValue(StatType.Level) + 1);

            // 레벨업 시 스탯 증가
            SetBaseStatValue(StatType.MaxHealth, GetStatValue(StatType.MaxHealth) + 20);
            SetBaseStatValue(StatType.MaxMana, GetStatValue(StatType.MaxMana) + 10);
            SetBaseStatValue(StatType.AttackPower, GetStatValue(StatType.AttackPower) + 2);
            SetBaseStatValue(StatType.Defense, GetStatValue(StatType.Defense) + 1);

            // 체력/마나 완전 회복
            SetCurrentHealth(GetStatValue(StatType.MaxHealth));
            SetCurrentMana(GetStatValue(StatType.MaxMana));

            Debug.Log($"{characterName}이(가) 레벨 {GetStatValue(StatType.Level)}로 레벨업했습니다!");
        }

        /// <summary>
        /// 디버그용 스탯 출력
        /// </summary>
        public void PrintStats()
        {
            Debug.Log($"===== {characterName}의 스탯 =====");
            Debug.Log($"레벨: {GetStatValue(StatType.Level)}");
            Debug.Log($"체력: {GetStatValue(StatType.Health)}/{GetStatValue(StatType.MaxHealth)}");
            Debug.Log($"마나: {GetStatValue(StatType.Mana)}/{GetStatValue(StatType.MaxMana)}");
            Debug.Log($"공격력: {GetStatValue(StatType.AttackPower)}");
            Debug.Log($"방어력: {GetStatValue(StatType.Defense)}");
            Debug.Log($"치명타율: {GetStatValue(StatType.CriticalRate) * 100}%");
            Debug.Log($"이동속도: {GetStatValue(StatType.MoveSpeed)}");

            Debug.Log($"공격 쿨다운: {GetStatValue(StatType.AttackCoolDown):F1}s");
            Debug.Log($"공격 사거리: {GetStatValue(StatType.AttackRange):F1}m");

            Debug.Log("========================");
        }
    }
}