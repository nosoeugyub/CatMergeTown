using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using UnityEngine;

public class ItemSpawner : BaseSpawner, IDisposable, IDependencyInjectable
{
    private GameObject uniqueItem;
    private const float baseSpawnDistance = 15f;

    private float currentSpawnChance; //아이템시트에서 확률을 가져와야 함
    private CancellationTokenSource loopCts;

    public ItemSpawner(Transform player) : base(player)
    {
        // 이벤트 구독
        BattleEventBus.Instance.Subscribe<WaveStartedEvent>(OnWaveStarted);
        BattleEventBus.Instance.Subscribe<WaveFinishedEvent>(OnWaveFinished);
    }

    private void OnWaveStarted(WaveStartedEvent e)
    {
        //this.currentSpawnChance
        StartAutoSpawnLoop();
    }

    private void OnWaveFinished(WaveFinishedEvent e)
    {
        StopAutoSpawnLoop();
    }

    private void StartAutoSpawnLoop()
    {
        StopAutoSpawnLoop();
        loopCts = new CancellationTokenSource();
        RunSpawnLoop(loopCts.Token).Forget();
    }

    private void StopAutoSpawnLoop()
    {
        loopCts?.Cancel();
        loopCts?.Dispose();
        loopCts = null;
    }

    private async UniTaskVoid RunSpawnLoop(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                // 1초마다 확률 체크
                await UniTask.Delay(TimeSpan.FromSeconds(1.0f), cancellationToken: token);

                if (UnityEngine.Random.value <= currentSpawnChance)
                {
                    // BaseSpawner의 랜덤 위치 계산 활용
                    SpawnItem("RandomDropItem", isUnique: false);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    // [Public] 외부(적 사망, 상자 개봉 등)에서 직접 호출 가능
    public void SpawnItem(string itemName, Vector3? position = null, object data = null, bool isUnique = false)
    {
        if (isUnique && uniqueItem != null && uniqueItem.activeInHierarchy)
        {
            Debug.Log($"{itemName}은 유니크하며 이미 존재합니다.");
            return;
        }

        // 1. BaseSpawner의 위치 계산 로직 사용
        Vector3 targetPos = position ?? GetRandomSpawnPosition(baseSpawnDistance);

        // 2. BaseSpawner의 풀링 및 바닥 체크 로직 사용
        GameObject spawnedObj = GetPooledObjectAtPosition(itemName, targetPos);

        if (spawnedObj != null)
        {
            // 아이템 특화 설정 (약간 띄우기)
            spawnedObj.transform.position += Vector3.up * 0.5f;

            if (spawnedObj.TryGetComponent(out ISpawnableItem spawnable))
            {
                spawnable.OnSpawn(data);
            }

            spawnedObj.SetActive(true);
            if (isUnique) uniqueItem = spawnedObj;
        }
    }

    public void Dispose()
    {
        StopAutoSpawnLoop();
        BattleEventBus.Instance.Unsubscribe<WaveStartedEvent>(OnWaveStarted);
        BattleEventBus.Instance.Unsubscribe<WaveFinishedEvent>(OnWaveFinished);
    }
}