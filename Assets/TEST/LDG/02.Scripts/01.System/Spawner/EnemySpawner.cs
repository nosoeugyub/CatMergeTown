using Cysharp.Threading.Tasks;
using RPGStatSystem;
using System;
using System.Threading;
using UnityEngine;

public class EnemySpawner : BaseSpawner, IDisposable, IDependencyInjectable
{
    private const float baseSpawnDistance = 20f;

    ////생성 되는 적들에게 진영 정보도 전달하기
    //private Faction targetFaction = Faction.Enemy;


    private BattleProgress timeProvider;
    private CancellationTokenSource cts = new CancellationTokenSource();

    public EnemySpawner(Transform player, BattleProgress timeProvider) : base(player)
    {
        this.timeProvider = timeProvider;
        // 이벤트 구독
        BattleEventBus.Instance.Subscribe<EnemySpawnRequestEvent>(OnEnemySpawnRequested);
    }

    private void OnEnemySpawnRequested(EnemySpawnRequestEvent e)
    {
        ExecuteSpawn(e.info, cts.Token);
    }

    public void ExecuteSpawn(SpawnInfo spawnInfo, CancellationToken token)
    {
        SpawnRoutineAsync(spawnInfo, token).Forget();
    }

    private async UniTaskVoid SpawnRoutineAsync(SpawnInfo spawnInfo, CancellationToken token)
    {
        bool isInfiniteLoop = spawnInfo.endLoopTime <= 0 && spawnInfo.loopSpawn;

        do
        {
            SpawnEnemy(spawnInfo.monsterName, spawnInfo.count);

            if (!spawnInfo.loopSpawn) break;

            await UniTask.Delay(TimeSpan.FromSeconds(spawnInfo.loopInterval), cancellationToken: token);

        } while (!token.IsCancellationRequested &&
                 (isInfiniteLoop || timeProvider.ElapsedTime < spawnInfo.endLoopTime));
    }

    // [Public] 외부(보스 스킬, 특정 이벤트 등)에서 즉시 생성 시 호출 가능
    public void SpawnEnemy(string enemyName, int spawnCount)
    {
        var progress = _serviceResolver.Get<BattleProgress>();
        float multiplier = progress.GetStatMultiplier();
        var statModifierValue = multiplier - 1f;

        for (int i = 0; i < spawnCount; i++)
        {
            Vector3 targetPos = GetRandomSpawnPosition(baseSpawnDistance);
            GameObject obj = GetPooledObjectAtPosition(enemyName, targetPos);

            if (obj != null)
            {
                // 2. 의존성 주입 (이때 Enemy와 하위 TargetScanner 등에 데이터가 전달됨)
                obj.InjectDependencies(_serviceResolver);

                if (obj.TryGetComponent<Enemy>(out var enemy))
                {
                    // 3. 런타임 데이터 설정 (타겟 및 스탯)
                    enemy.SetDefaultTarget(player);

                    // 스탯 수정자 적용
                    var modifier = new StatModifier(statModifierValue, StatModifierType.PercentMult, enemy);
                    enemy.IncreaseCurrentStatus(StatType.MaxHealth, modifier);
                    enemy.IncreaseCurrentStatus(StatType.AttackPower, modifier);
                }

                // 4. 모든 준비가 끝난 후 활성화 (OnEnable 실행)
                obj.SetActive(true);
            }
        }
    }

    public void Dispose()
    {
        cts?.Cancel();
        cts?.Dispose();
        BattleEventBus.Instance.Unsubscribe<EnemySpawnRequestEvent>(OnEnemySpawnRequested);
    }
}