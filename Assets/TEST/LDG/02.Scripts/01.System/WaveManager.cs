using ALBUSDEV;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;

/// <summary>
/// 전투 시 웨이브 관리 (TimeScaleProvider의 시간을 참조하여 동작)
/// </summary>
[System.Serializable]
public class WaveManager
{
    public event Action OnWaveFinished;
    private bool isWaveFinished = false;

    private WaveInfo waveInfo;
    private Queue<SpawnInfo> spawnQueue = new Queue<SpawnInfo>();

    private EnemySpawner enemySpawner;
    private MonoBehaviour monoBehaviour;
    private TimeScaleProvider timeProvider; // 시간을 가져올 참조처

    private float totalTime; // 이 웨이브가 종료되어야 하는 절대 시간 (또는 상대 시간)
    private float waveStartTime; // 웨이브가 시작된 시점의 기록

    public WaveManager(WaveInfo waveInfo, Transform player, TimeScaleProvider timeProvider, MonoBehaviour monoBehaviour)
    {
        this.waveInfo = waveInfo;
        this.timeProvider = timeProvider;
        this.monoBehaviour = monoBehaviour;

        // 웨이브의 총 지속 시간 설정
        totalTime = timeProvider.TotalTime_s;
        // 웨이브가 시작된 현재의 '전체 시간'을 기록
        waveStartTime = timeProvider.ElapsedTime;

        enemySpawner = new EnemySpawner(player);

        foreach (var spawnInfo in waveInfo.spawnList)
        {
            spawnQueue.Enqueue(spawnInfo);
        }
    }

    // 현재 웨이브가 시작된 후 흐른 '상대적 시간'을 계산
    private float GetCurrentWaveTime()
    {
        return timeProvider.ElapsedTime;
    }

    public void UpdateWave()
    {
        if (isWaveFinished) return;

        float currentWaveTime = GetCurrentWaveTime();

        // 1. 웨이브 종료 체크
        if (currentWaveTime >= totalTime)
        {
            isWaveFinished = true;
            OnWaveFinished?.Invoke();
            return;
        }

        // 2. 스폰 큐 체크 (스폰 정보의 spawnTime이 웨이브 시작 기준 상대 시간일 경우)
        while (spawnQueue.Count > 0 && spawnQueue.Peek().spawnTime <= currentWaveTime)
        {
            SpawnInfo infoToSpawn = spawnQueue.Dequeue();

            if (infoToSpawn.isDisable) continue;

            ActivateSpawnTask(infoToSpawn);
        }
    }

    public void ActivateSpawnTask(SpawnInfo spawnInfo)
    {
        CancellationToken token = monoBehaviour.GetCancellationTokenOnDestroy();
        SpawnEnemyAsync(spawnInfo, token).Forget();
    }

    public async UniTaskVoid SpawnEnemyAsync(SpawnInfo spawnInfo, CancellationToken token)
    {
        bool isInfiniteLoop = spawnInfo.endLoopTime == 0 && spawnInfo.loopSpawn;

        do
        {
            // 적 스폰
            enemySpawner.SpawnEnemy(spawnInfo.monsterName, spawnInfo.count);

            // 대기
            await UniTask.Delay(TimeSpan.FromSeconds(spawnInfo.loopInterval), cancellationToken: token);

            // 루프 조건 체크: 현재 웨이브 시간이 끝나는 시간보다 작아야 함
        } while (!token.IsCancellationRequested &&
                 (isInfiniteLoop || GetCurrentWaveTime() < spawnInfo.endLoopTime));
    }

    public float GetLeftTime()
    {
        return Mathf.Max(0, totalTime - GetCurrentWaveTime());
    }
}