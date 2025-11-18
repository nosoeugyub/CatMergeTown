using ALBUSDEV;
using UnityEngine;

/// <summary>
/// 전투 시 웨이브 관리(몬스터 생성 및 웨이브 관리) 
/// </summary>
public class WaveManager
{
    private WaveInfo waveInfo;

    private float surviveTimeLeft; //생존해야 하는 시간

    private EnemySpawner enemySpawner;

    public WaveManager(WaveInfo waveInfo, Transform player)
    {
        this.waveInfo = waveInfo;
        surviveTimeLeft = waveInfo.waveLimitTime;
        
        enemySpawner = new EnemySpawner(player);
    }

    public void Callevent()
    {
        enemySpawner.SpawnEnemy();
    }



}