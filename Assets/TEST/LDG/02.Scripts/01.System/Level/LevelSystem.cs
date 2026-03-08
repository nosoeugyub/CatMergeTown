using System;
using UnityEngine;
using static GlobalEnum;
using static Utill_Standard;

[System.Serializable]
[RegisterService(priority: 2)]
public class LevelSystem
{
    [Header("Level Settings")]
    [SerializeField] private int currentLevel = 1;
    [SerializeField] private int maxLevel = 100; // LargeNumber를 쓰므로 최대 레벨을 더 높여도 무방합니다.

    [Header("Experience (LargeNumber)")]
    [SerializeField] private LargeNumber currentExp = new LargeNumber(0);

    [Header("Growth Formula Settings")]
    [SerializeField] private double baseExpValue = 100;    // 레벨 1 기본 경험치 양
    [SerializeField] private float expExponent = 1.5f;   // 성장 지수
    [SerializeField] private double linearStep = 20;     // 선형 보정치

    // 이벤트 (LargeNumber 타입으로 변경)
    public event Action<int> OnLevelChanged;
    public event Action<LargeNumber, LargeNumber> OnExpChanged; // (현재 경험치, 요구 경험치)
    public event Action OnLevelUpSequenceStart;
    public event Action OnLevelUpSequenceEnd;

    public bool CanGetExp { get; private set; } = true;

    // 현재 레벨의 요구 경험치를 LargeNumber로 계산하여 반환
    public LargeNumber RequiredExp => GetRequiredExpForLevel(currentLevel);

    public LargeNumber GetRequiredExpForLevel(int level)
    {
        if (level >= maxLevel) return new LargeNumber(double.MaxValue); // 만렙 시 사실상 무한대

        // 공식: BaseXP * (Level ^ Exponent) + (Level * Step)
        double calculation = baseExpValue * Math.Pow(level, expExponent) + (level * linearStep);
        return new LargeNumber(calculation);
    }

    public void AddExp(LargeNumber amount)
    {
        if (!CanGetExp || currentLevel >= maxLevel) return;

        // LargeNumber의 Add 또는 연산자 오버로딩(+) 사용
        currentExp.Add(amount);

        // LargeNumber 클래스의 비교 연산자(>=) 활용
        while (currentLevel < maxLevel && currentExp >= RequiredExp)
        {
            // 초과 경험치 차감 (연산자 오버로딩 활용)
            currentExp = currentExp - RequiredExp;

            // 레벨업 효과음 및 이벤트
            SFXSoundInvokeEvent sfxEvent = new SFXSoundInvokeEvent(SoundType.Player_LevelUp, vector3zero);
            BattleEventBus.Instance.Publish(sfxEvent);

            LevelUp();
        }

        OnExpChanged?.Invoke(currentExp, RequiredExp);
    }

    // 오버로드: 정수형 경험치를 받았을 때를 위해 추가
    public void AddExp(double amount)
    {
        AddExp(new LargeNumber(amount));
    }

    private void LevelUp()
    {
        currentLevel++;
        OnLevelChanged?.Invoke(currentLevel);
        StartRewardSequence();
    }

    private void StartRewardSequence()
    {
        CanGetExp = false;
        OnLevelUpSequenceStart?.Invoke();
    }

    public void EndRewardSequence()
    {
        CanGetExp = true;
        OnLevelUpSequenceEnd?.Invoke();
    }

    // UI ProgressBar용 (LargeNumber / LargeNumber 연산자 활용)
    public float GetProgress()
    {
        if (currentLevel >= maxLevel) return 1f;
        // LargeNumber 클래스에 정의된 operator / (LargeNumber, LargeNumber) 사용
        return (float)(currentExp / RequiredExp);
    }
}