using Cysharp.Threading.Tasks;
using RPGStatSystem;
using System;
using System.Threading;
using UnityEngine;

public class EnemySpawner : BaseSpawner, IDisposable
{
    private const float baseSpawnDistance = 20f;

    //생성 되는 적들에게 진영 정보도 전달하기
    private Faction targetFaction = Faction.Enemy;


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
        for (int i = 0; i < spawnCount; i++)
        {
            // 1. BaseSpawner의 위치 계산 활용
            Vector3 targetPos = GetRandomSpawnPosition(baseSpawnDistance);

            // 2. BaseSpawner의 바닥 체크 및 풀링 로직 활용
            GameObject obj = GetPooledObjectAtPosition(enemyName, targetPos);

            if (obj != null)
            {
                Enemy enemy = obj.GetComponent<Enemy>();
                enemy.SetDefaultTarget(player);


                // 스테이터스 설정 (멀티플라이어 적용)
                float multiplier = ServiceLocator.Instance.Get<BattleProgress>().GetStatMultiplier();
                var modifier = new StatModifier(multiplier - 1f, StatModifierType.PercentMult, enemy);

                enemy.IncreaseCurrentStatus(StatType.MaxHealth, modifier);
                enemy.IncreaseCurrentStatus(StatType.AttackPower, modifier);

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