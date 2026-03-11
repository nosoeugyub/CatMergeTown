using System;
using UnityEngine;
using UnityEngine.UIElements;
using static GlobalEnum;

public class ExperienceGiver
{
    private BattleProgress timeScaleProvider;
    private ItemSpawner itemSpawner;

    [Header("Tier Multipliers")]
    [SerializeField] private double eliteMultiplier = 5.0;
    [SerializeField] private double bossMultiplier = 30.0;

    // 경험치 구슬 생성 등을 위한 이벤트
    public event Action<Vector3, double> OnExpGiven;

    public void Init(IServiceResolver serviceResolver)
    {
        timeScaleProvider = serviceResolver.Get<BattleProgress>();
        itemSpawner = serviceResolver.Get<ItemSpawner>();

        // 이벤트 버스 구독
        BattleEventBus.Instance.Subscribe<GiveExpEvent>(OnEnemyKilled);
    }

    private void OnEnemyKilled(GiveExpEvent giveExpEvent)
    {
        // 1. TimeScaleProvider로부터 시간 보정된 베이스 경험치를 가져옴
        double timeScaledExp = timeScaleProvider.GetCurrentBaseExp();

        // 2. 적 등급에 따른 최종 배율 결정
        double finalMultiplier = GetTierMultiplier(giveExpEvent.type);

        // 3. 최종 경험치 산출
        double finalExp = timeScaledExp * finalMultiplier;

        // 4. 경험치 지급 이벤트 발생 (구슬 스폰 등)
        itemSpawner.SpawnItem("EXP_ITEM", giveExpEvent.context.Position, finalExp);

        //아니면 아이템 생성 이벤트로도 가능
    }

    private double GetTierMultiplier(EnemyType type)
    {
        return type switch
        {
            EnemyType.Elite => eliteMultiplier,
            EnemyType.Boss => bossMultiplier,
            _ => 1.0
        };
    }
}