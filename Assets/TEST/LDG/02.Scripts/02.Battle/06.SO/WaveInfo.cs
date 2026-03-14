using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "WaveInfo")]
public class WaveInfo : ScriptableObject
{
    public int waveLevel;
    public List<SpawnInfo> spawnList;
}

[System.Serializable]
public struct SpawnInfo
{
    public bool isDisable; // 이 스폰 정보가 비활성화되어 있는지 여부

    [Header("스폰될 시간 (Wave 시작 기준 초)")]
    public float spawnTime;

    [Header("스폰할 몬스터 이름")]
    public string monsterName;

    [Header("스폰 수량")]
    public int count;

    [Header("반복 스폰 여부")]
    public bool loopSpawn;

    [Header("루프 스폰 간격 (초)")]
    public float loopInterval;

    [Header("루프 종료 시간 (spawnTime ~ endLoopTime까지 반복)")]
    public float endLoopTime;

    // 생성자 추가 (코드에서 생성할 때 편리함)
    public SpawnInfo(string name, float time, int count = 1)
    {
        this.monsterName = name;
        this.spawnTime = time;
        this.count = count;
        this.isDisable = false;
        this.loopSpawn = false;
        this.loopInterval = 1f;
        this.endLoopTime = time + 10f;
    }
}