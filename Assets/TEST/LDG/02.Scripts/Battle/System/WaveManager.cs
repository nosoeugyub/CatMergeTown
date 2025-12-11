using ALBUSDEV;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 전투 시 웨이브 관리(몬스터 생성 및 웨이브 관리) 
/// </summary>
[System.Serializable]
public class WaveManager
{
    private WaveInfo waveInfo;

    private Queue<SpawnInfo> spawnQueue = new Queue<SpawnInfo>();
    private SpawnInfo currenSpawnInfo;

    private EnemySpawner enemySpawner;

    private MonoBehaviour coroutineRunner; //코루틴 실행을 위한 MonoBehaviour

    private float surviveTime; //생존해야 하는 시간
    private float currentTime = 0f; //현재 경과 시간

    public WaveManager(WaveInfo waveInfo, Transform player, MonoBehaviour coroutineRunner)
    {
        this.waveInfo = waveInfo;
        surviveTime = waveInfo.waveLimitTime;

        this.coroutineRunner = coroutineRunner;

        enemySpawner = new EnemySpawner(player);

        foreach (var spawnInfo in waveInfo.spawnList)
        {
            spawnQueue.Enqueue(spawnInfo);
        }
        
        Debug.Log(spawnQueue.Count);

    }

    public void ActivateCoroutine(SpawnInfo spawnInfo)
    {
        coroutineRunner.StartCoroutine(SpawnEnemy(spawnInfo));
    }

    public void CheckCurrentTime(float time)
    {
        currentTime += time;

        while (spawnQueue.Count > 0 && spawnQueue.Peek().spawnTime <= currentTime)
        {
            SpawnInfo infoToSpawn = spawnQueue.Dequeue();

            // 꺼낸 데이터로 코루틴을 실행한다.
            ActivateCoroutine(infoToSpawn);
        }
    }

    public IEnumerator SpawnEnemy(SpawnInfo spawnInfo)
    {
        bool isInfiniteLoop = spawnInfo.endLoopTime == 0 && spawnInfo.loopSpawn;

        do
        {
            // 스폰 로직 실행
            enemySpawner.SpawnEnemy(spawnInfo.monsterName, spawnInfo.count);

            // loopInterval 만큼 대기
            yield return new WaitForSeconds(spawnInfo.loopInterval);

        }
        while (isInfiniteLoop || currentTime < spawnInfo.endLoopTime);
    }

    public float GetLeftTime()
    {
        return surviveTime - currentTime;
    }
    
}