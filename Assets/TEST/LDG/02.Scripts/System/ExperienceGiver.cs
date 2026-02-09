
using System;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;
using static GlobalEnum;

public class ExperienceGiver
{
    private BattleManager battleManager;

    [Header("Base Scaling (Double)")]
    [SerializeField] private double baseExp = 10.0;
    [SerializeField] private double expGrowthPerMinute = 2.5;

    [Header("Tier Multipliers")]
    [SerializeField] private double eliteMultiplier = 5.0;
    [SerializeField] private double bossMultiplier = 30.0;

    private float time = 0;//현재 진행된 시간에 따라 배율 증가시킴

    public event Action<Vector3, double> OnExpGiven;

    public void Init(BattleManager battleManager)
    {
        this.battleManager = battleManager;

        BattleEventBus.Instance.Subscribe<GiveExpEvent>(GetCalculatedExp);
    }

    private void GetCalculatedExp(GiveExpEvent giveExpEvent)
    {
        float currentMinute = battleManager.GetLeftTime() / 60f;
        double timeScaledExp = baseExp + (currentMinute * expGrowthPerMinute);

        double finalMultiplier = 1f;

        // 적 등급에 따른 배율 결정
        switch (giveExpEvent.type)
        {
            case EnemyType.Elite:
                finalMultiplier = eliteMultiplier;
                break;
            case EnemyType.Boss:
                finalMultiplier = bossMultiplier;
                break;
            case EnemyType.Normal:
            default:
                finalMultiplier = 1f;
                break;
        }

        double finalExp = timeScaledExp * finalMultiplier;

        //exporb 출력
        OnExpGiven?.Invoke(giveExpEvent.context.Position, finalExp);
    }

}