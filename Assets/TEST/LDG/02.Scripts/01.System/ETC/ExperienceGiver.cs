using System;
using UnityEngine;
using static GlobalEnum;

public class ExperienceGiver
{
    private IServiceResolver _resolver;
    private BattleProgress _timeScaleProvider;
    private ItemSpawner _itemSpawner;

    [Header("Tier Multipliers")]
    [SerializeField] private double eliteMultiplier = 5.0;
    [SerializeField] private double bossMultiplier = 30.0;

    public event Action<Vector3, double> OnExpGiven;

    public void Init(IServiceResolver serviceResolver)
    {
        _resolver = serviceResolver;

        // 즉시 사용 가능한 서비스만 먼저 캐싱
        _timeScaleProvider = _resolver.Get<BattleProgress>();

        BattleEventBus.Instance.Subscribe<GiveExpEvent>(OnEnemyKilled);
    }

    private void OnEnemyKilled(GiveExpEvent giveExpEvent)
    {
        // 지연 참조: 실제 사용 시점에 스포너가 캐싱되어 있지 않다면 그때 가져옴
        if (_itemSpawner == null)
        {
            _itemSpawner = _resolver.Get<ItemSpawner>();
        }

        double timeScaledExp = _timeScaleProvider.GetCurrentBaseExp();
        double finalMultiplier = GetTierMultiplier(giveExpEvent.type);
        double finalExp = timeScaledExp * finalMultiplier;

        _itemSpawner.SpawnItem("EXP_ITEM", giveExpEvent.context.Position, finalExp);

        OnExpGiven?.Invoke(giveExpEvent.context.Position, finalExp);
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