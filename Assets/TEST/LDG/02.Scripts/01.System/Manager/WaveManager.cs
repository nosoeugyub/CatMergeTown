using System.Collections.Generic;
using UnityEngine;

// WaveManager가 이제 직접 상태를 제공합니다.
public class WaveManager : IBattleStatus
{
    private WaveInfo waveInfo;
    private Queue<SpawnInfo> spawnQueue = new Queue<SpawnInfo>();
    private BattleProgress timeProvider;
    private bool isWaveFinished = false;

    public WaveManager(WaveInfo waveInfo, BattleProgress timeProvider)
    {
        this.waveInfo = waveInfo;
        this.timeProvider = timeProvider;

        if (waveInfo.spawnList != null)
        {
            foreach (var info in waveInfo.spawnList)
            {
                spawnQueue.Enqueue(info);
            }
        }
    }

    public void StartWave()
    {
        isWaveFinished = false;
        BattleEventBus.Instance.Publish(new WaveStartedEvent(waveInfo));
    }

    public void UpdateWave()
    {
        if (isWaveFinished) return;

        float currentTime = timeProvider.ElapsedTime;

        // 1. 웨이브 종료 체크
        if (currentTime >= timeProvider.TotalTime_s)
        {
            FinishWave();
            return;
        }

        // 2. 적 스폰 체크
        while (spawnQueue.Count > 0 && spawnQueue.Peek().spawnTime <= currentTime)
        {
            SpawnInfo info = spawnQueue.Dequeue();
            if (info.isDisable) continue;
            BattleEventBus.Instance.Publish(new EnemySpawnRequestEvent(info));
        }
    }

    private void FinishWave()
    {
        isWaveFinished = true;
        BattleEventBus.Instance.Publish(new WaveFinishedEvent());
        Debug.Log("Wave Finished!");
    }

    // IBattleStatus 구현
    public float GetLeftTime() => Mathf.Max(0, timeProvider.TotalTime_s - timeProvider.ElapsedTime);
    public float GetLeftTime_Minutes() => GetLeftTime() / 60f;
}