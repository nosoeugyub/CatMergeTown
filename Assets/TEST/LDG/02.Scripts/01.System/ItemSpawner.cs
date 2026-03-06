using UnityEngine;

public class ItemSpawner : BaseSpawner
{
    private GameObject uniqueItem;
    private const float baseSpawnDistance = 15f;

    public ItemSpawner(Transform player) : base(player) { }

    public void SpawnItem(string itemName, Vector3? position = null, object data = null, bool isUnique = false)
    {
        if (isUnique && uniqueItem != null && uniqueItem.activeInHierarchy)
        {
            Debug.Log($"{itemName}은 유니크 아이템이며 이미 필드에 존재합니다.");
            return;
        }
        // 2. 위치 결정
        Vector3 targetPos = position ?? GetRandomSpawnPosition(baseSpawnDistance);

        // 3. 소환 실행
        GameObject spawnedObj = CoreSpawnLogic(itemName, targetPos, data);

        // 4. 유니크 설정 시 변수에 저장
        if (isUnique)
        {
            uniqueItem = spawnedObj;
        }
    }

    private GameObject CoreSpawnLogic(string itemName, Vector3 targetPosition, object data)
    {

        Vector3 offsetPos = targetPosition + Vector3.up* 0.5f; // 아이템이 땅에서 약간 떠 있도록

        GameObject obj = GetPooledObjectAtPosition(itemName, offsetPos);
        if (obj == null) return null;

        if (obj.TryGetComponent(out ISpawnableItem spawnable))
        {
            spawnable.OnSpawn(data);
        }

        obj.SetActive(true);
        return obj;
    }
}