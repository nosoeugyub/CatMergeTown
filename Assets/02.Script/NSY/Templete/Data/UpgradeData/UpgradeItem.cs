using DB;
using UnityEngine;
using static Utill_Eum;

[System.Serializable]
public class UpgradeItem
{
    [Tooltip("업그레이드 항목의 고유 키 (예: 'Price', 'Speed', 'Capacity')")]
    public UpgradeItemType Key; // 업그레이드 항목의 종류

    [Header("업그레이드 목록 이미지")]
    public Sprite Upgradelist_img;

    [Tooltip("현재 레벨에서 제공하는 값 (예: 가격 1.5, 속도 2.0)")]
    [SerializeField] private double _CurrentValue;
    public double CurrentValue
    {
        get { return _CurrentValue; }
        private set { _CurrentValue = value; } // 외부에서 값을 직접 수정하지 못하도록 private set으로 변경
    }

    [Tooltip("현재 업그레이드 레벨")]
    public int Level = 1; // 1레벨에서 시작하도록 기본값 설정

    [Header("다음 레벨로 업그레이드하는 데 필요한 재화 값")]
    [SerializeField] private LargeNumber _Cost;
    public LargeNumber Cost
    {
        get { return _Cost; }
        private set { _Cost = value; } // 외부에서 값을 직접 수정하지 못하도록 private set으로 변경
    }

    //업그레이드 목록 이름
    public string title;

    [HideInInspector] public string dataKey;

    [Header("레벨에 따라 값(가격 , 쿨타임) 이 증가하는 비율")]
    public float ValueGrowthRate = 1.1f; // 기본값 예시
    [Header("레벨에 따라 업그레이드 비용이 증가하는 비율")]
    public float CostGrowthRate = 1.2f; // 기본값 예시
    [Header("기본 값 (1레벨 기준 가격 , 쿨타임)")]
    public float BaseValue;
    [Header("업그레이드 기본 값 (1레벨 기준 )")]
    public int BaseCost;

    [Header("최대 레벨")]
    public int MaxLevel = 100; // 최대 레벨 기본값 예시


    /// <summary>
    /// 이 객체의 얕은 복사본을 생성합니다.
    /// </summary>
    public UpgradeItem Clone()
    {
        return (UpgradeItem)this.MemberwiseClone();
    }

    /// <summary>
    /// 저장된 Level을 기반으로 현재 값과 다음 업그레이드 비용을 모두 계산합니다.
    /// (init과 LevelUp에서 공통으로 사용)
    /// </summary>
    public void CalculateStats()
    {
        // --- 1. CurrentValue 계산 ---
        if (Key == Utill_Eum.UpgradeItemType.ProductPrice)
        {
            // (1) 획득 재화량 (Price) 로직
            float baseValue = BaseValue;
            //float incomeMultiplier = Mathf.Pow(
            //    Utill_Math.INCOME_BOOST_MULTIPLIER,
            //    Level / Utill_Math.INCOME_BOOST_INTERVAL
            //);
            float exponents = Level / Utill_Math.INCOME_BOOST_INTERVAL;
            float multiplier = Mathf.Pow(Utill_Math.INCOME_BOOST_MULTIPLIER, exponents);
            //Debug.Log($":::: Level{Level} | multiplier{multiplier}");

            // 기존 로직: (baseValue * Level) * ValueGrowthRate (선형 증가)
            // 이 로직이 의도한 것이라면 그대로 사용합니다.
            if (Level == 1)
            {
                Level = 1;
            }
            double nextBaseValue = (baseValue * (1 + (Level - 1) * ValueGrowthRate)) * multiplier;
            if (CurrentValue == 0)
            {
                CurrentValue = baseValue;
            }

            CurrentValue = Mathf.Ceil((float)nextBaseValue);
        }
        else if (Key == Utill_Eum.UpgradeItemType.ProductSpeed)
        {
            // (2) 생산 속도 (Speed) 로직
            const float MIN_SPEED = 1.0f;
            if (Level == 1)
            {
                Level = 1;
            }
            CurrentValue = BaseValue - (Level * ValueGrowthRate); // (레벨당 1씩 감소)
            CurrentValue = BaseValue - ( Level -1 ) * ValueGrowthRate; // (레벨당 1씩 감소)
            CurrentValue = Mathf.Max((float)CurrentValue, MIN_SPEED);
        }
        else
        {
            // (3) 기타 업그레이드 (기존 로직은 LevelUp 시에만 의미가 있었습니다)
            // 표준적인 지수 증가 공식 (Base * Rate^(Level-1))
            // 예: Lvl 1: Base * Rate^0 = Base
            // 예: Lvl 2: Base * Rate^1 = Base * Rate
            CurrentValue = BaseValue * Mathf.Pow(ValueGrowthRate, Level - 1);
        }

        // --- 2. Cost (다음 레벨 비용) 계산 [이것이 누락된 핵심 로직입니다] ---
        if (Level >= MaxLevel)
        {
            Cost = new LargeNumber(0); // 최대 레벨에 도달했음을 알림 (UI에서 "MAX"로 표시)
        }
        else
        {
            // 표준적인 지수 증가 공식 (Base * Rate^(Level-1))
            // 예: Lvl 1 (->2) 비용: BaseCost * Rate^0 = BaseCost
            // 예: Lvl 2 (->3) 비용: BaseCost * Rate^1 = BaseCost * Rate
            double tempcost = (BaseCost * Mathf.Pow(CostGrowthRate, Level - 1));
           
            Cost = new LargeNumber(Mathf.Ceil((float)tempcost)); //Level-1
        }
    }

    /// <summary>
    /// (게임 시작 시) 저장된 Level을 로드한 후 이 함수를 호출하여
    /// 현재 값과 비용을 초기화합니다.
    /// </summary>
    public void init()
    {
        // 현재 레벨(저장된 값)을 기준으로 값과 비용을 모두 계산
        CalculateStats();
    }

    /// <summary>
    /// 아이템을 1 레벨업 시킵니다.
    /// </summary>
    public void LevelUp(bool save)
    {
        if (Level >= MaxLevel)
        {
            Debug.LogWarning("이미 최대 레벨입니다.");
            return;
        }

        // 1. 레벨 업
        Level += 1;
        if (save)
        {
            DataManager.StageMission.ChangeLevel(dataKey, Level);
        }
        // 2. 새 레벨에 맞춰 현재 값과 '다음' 비용을 다시 계산
        CalculateStats();
    }
}