using ALBUSDEV;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks; // UniTask 네임스페이스 추가
using System.Threading;
using System;

/// <summary>
/// 전투 시 웨이브 관리(몬스터 생성 및 웨이브 관리) 
/// </summary>
[System.Serializable]
public class WaveManager
{
    // 웨이브 종료 시 호출될 이벤트
    public event Action OnWaveFinished;
    private bool isWaveFinished = false; // 웨이브 종료 상태 플래그

    private WaveInfo waveInfo;
    private Queue<SpawnInfo> spawnQueue = new Queue<SpawnInfo>();
    private SpawnInfo currenSpawnInfo;

    private EnemySpawner enemySpawner;
    private MonoBehaviour monoBehaviour;

    private float surviveTime; //생존해야 하는 시간
    private float currentTime = 0f; //현재 경과 시간

    public WaveManager(WaveInfo waveInfo, Transform player, MonoBehaviour monoBehaviour)
    {
        this.waveInfo = waveInfo;
        surviveTime = waveInfo.waveLimitTime;

        this.monoBehaviour = monoBehaviour;

        enemySpawner = new EnemySpawner(player);

        foreach (var spawnInfo in waveInfo.spawnList)
        {
            spawnQueue.Enqueue(spawnInfo);
        }

        Debug.Log(spawnQueue.Count);
    }

    // 유니태스크 실행 함수
    public void ActivateSpawnTask(SpawnInfo spawnInfo)
    {
        // coroutineRunner(보통 매니저 스크립트)가 파괴되면 작업도 중단되도록 토큰 연결
        CancellationToken token = monoBehaviour.GetCancellationTokenOnDestroy();

        // Fire and Forget 방식으로 실행
        SpawnEnemyAsync(spawnInfo, token).Forget();
    }

    public void UpdateWave(float deltaTime)
    {
        // 이미 웨이브가 종료되었다면 업데이트 중단
        if (isWaveFinished) return;

        currentTime += deltaTime;

        // 1. 시간 종료 체크 (웨이브 클리어)
        if (currentTime >= surviveTime)
        {
            currentTime = surviveTime; // 시간 보정
            isWaveFinished = true;
            OnWaveFinished?.Invoke(); // 외부로 종료 알림
            return;
        }

        while (spawnQueue.Count > 0 && spawnQueue.Peek().spawnTime <= currentTime)
        {
            SpawnInfo infoToSpawn = spawnQueue.Dequeue();

            // 꺼낸 데이터로 태스크 실행
            ActivateSpawnTask(infoToSpawn);
        }
    }

    // IEnumerator -> async UniTaskVoid 변환
    public async UniTaskVoid SpawnEnemyAsync(SpawnInfo spawnInfo, CancellationToken token)
    {
        bool isInfiniteLoop = spawnInfo.endLoopTime == 0 && spawnInfo.loopSpawn;

        do
        {
            // 스폰 로직 실행
            enemySpawner.SpawnEnemy(spawnInfo.monsterName, spawnInfo.count);

            // loopInterval 만큼 대기 (UniTask.Delay 사용)
            // 토큰을 전달하여 대기 중 오브젝트가 파괴되면 즉시 취소되도록 처리
            await UniTask.Delay(TimeSpan.FromSeconds(spawnInfo.loopInterval), cancellationToken: token);

        }
        // 토큰 취소 여부 확인 및 루프 조건 체크
        while (!token.IsCancellationRequested && (isInfiniteLoop || currentTime < spawnInfo.endLoopTime));
    }

    public float GetLeftTime()
    {
        return surviveTime - currentTime;
    }

}