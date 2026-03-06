using System.Collections.Generic;
using UnityEngine;

public class WaveManager
{
    private WaveInfo waveInfo;
    private Queue<SpawnInfo> spawnQueue = new Queue<SpawnInfo>();
    private BattleProgress timeProvider;
    private bool isWaveFinished = false;

    public WaveManager(WaveInfo waveInfo, BattleProgress timeProvider)
    {
        this.waveInfo = waveInfo;
        this.timeProvider = timeProvider;

        // 스폰 리스트를 큐에 담아 순차적으로 처리 준비
        if (waveInfo.spawnList != null)
        {
            foreach (var info in waveInfo.spawnList)
            {
                spawnQueue.Enqueue(info);
            }
        }
    }

    /// <summary>
    /// 웨이브 시작 시 호출 (아이템 스포너 등에게 시작을 알림)
    /// </summary>
    public void StartWave()
    {
        isWaveFinished = false;
        BattleEventBus.Instance.Publish(new WaveStartedEvent(waveInfo));
    }

    /// <summary>
    /// 외부 Update 루프에서 호출되어 시간을 체크하고 이벤트를 발행함
    /// </summary>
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

        // 2. 적 스폰 스케줄 체크 및 이벤트 발행
        while (spawnQueue.Count > 0 && spawnQueue.Peek().spawnTime <= currentTime)
        {
            SpawnInfo info = spawnQueue.Dequeue();

            if (info.isDisable) continue;

            // 이벤트 버스를 통해 생성을 요청함 (구조체 복사 전달)
            BattleEventBus.Instance.Publish(new EnemySpawnRequestEvent(info));
        }
    }

    private void FinishWave()
    {
        isWaveFinished = true;
        BattleEventBus.Instance.Publish(new WaveFinishedEvent());
        Debug.Log("Wave Finished!");
    }

    public float GetLeftTime() => Mathf.Max(0, timeProvider.TotalTime_s - timeProvider.ElapsedTime);
}