using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "WaveInfo")]
public class WaveInfo : ScriptableObject
{
    public float waveLimitTime;
    public int waveLevel;
    public List<SpawnInfo> spawnList;
}

[System.Serializable]
public class SpawnInfo
{
    [Header("스폰될 시간 (Wave 시작 기준 초)")]
    public float spawnTime;


    [Header("스폰할 몬스터 프리팹")]
    public GameObject enemyPrefab;


    [Header("스폰 위치")]
    public Vector3 spawnPosition;


    [Header("스폰 수량")]
    public int count = 1;


    [Header("반복 스폰 여부 (예: 0~30초 동안 3초마다 1마리)")]
    public bool loopSpawn;


    [Header("루프 스폰 간격 (초)")]
    public float loopInterval = 1f;


    [Header("루프 종료 시간 (spawnTime~endLoopTime까지 반복)")]
    public float endLoopTime = 10f;
}