using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEditor.PlayerSettings;

public class ItemSpawner
{
    private Transform player;
    private GroundChecker groundChecker = new GroundChecker();

    // 현재 스폰된 아이템을 추적하기 위한 변수
    private GameObject activeItem;

    private const float baseSpawnDistance = 15f; // 아이템은 적보다 조금 더 가까운 곳에 설정 (예시)

    public ItemSpawner(Transform player)
    {
        this.player = player;
        // EnemySpawner와 동일하게 Ground 레이어 설정
        groundChecker.SetGroundLayer(LayerMask.NameToLayer("Ground"));
    }

    // 1. 단순 이름만 넘길 때 (플레이어 주변 가중치 기반 소환)
    public void SpawnItem(string itemName)
    {
        // 중복 소환 방지 로직 (특정 아이템 전용일 경우)
        if (activeItem != null && activeItem.activeInHierarchy)
        {
            Debug.Log($"{itemName}이(가) 이미 필드에 존재하여 소환을 취소합니다.");
            return;
        }

        Transform playerTransform = player.transform;
        Vector3 spawnDirection = GetWeightedDirection(playerTransform);
        float spawnDistance = baseSpawnDistance * GetWeightedDistanceMultiplier();
        Vector3 targetPos = playerTransform.position + spawnDirection * spawnDistance;

        // 최종 실행 메서드 호출
        activeItem = CoreSpawnLogic(itemName, targetPos, null);
    }

    // 2. 위치만 넘길 때
    public void SpawnItem(string itemName, Vector3 position)
    {
        activeItem = CoreSpawnLogic(itemName, position, null);
    }

    // 3. 위치와 데이터를 함께 넘길 때
    public void SpawnItem(string itemName, Vector3 position, object data = null)
    {
        activeItem = CoreSpawnLogic(itemName, position, data);
    }

    /// <summary>
    /// 모든 SpawnItem 메서드가 공유하는 핵심 로직 (중복 제거)
    /// </summary>
    private GameObject CoreSpawnLogic(string itemName, Vector3 targetPosition, object data)
    {
        // 1. 바닥 체크
        if (!groundChecker.TryGetGroundPosition(targetPosition, out Vector3 floorPosition))
        {
            Debug.Log($"{itemName}을(를) 소환할 적절한 바닥을 찾지 못했습니다.");
            return null;
        }

        // 2. 풀링 및 위치 설정
        GameObject obj = ObjectPool.Instance.GetObjectFromPool(itemName);
        obj.transform.position = floorPosition;

        // 3. 인터페이스 초기화 (ISpawnableItem)
        if (obj.TryGetComponent(out ISpawnableItem spawnable))
        {
            spawnable.OnSpawn(data);
        }

        // 4. 활성화 및 반환
        obj.SetActive(true);
        Debug.Log($"{itemName} 소환 완료!");

        return obj;
    }

    private Vector3 GetWeightedDirection(Transform player)
    {
        float roll = Random.Range(0f, 100f);
        float angleDeg;

        if (roll < 60f) // 전방 60%
        {
            angleDeg = Random.Range(-45f, 45f);
        }
        else if (roll < 90f) // 측면 30%
        {
            bool left = Random.value < 0.5f;
            angleDeg = left ? Random.Range(45f, 135f) : Random.Range(-135f, -45f);
        }
        else // 후방 10%
        {
            bool left = Random.value < 0.5f;
            angleDeg = left ? Random.Range(135f, 180f) : Random.Range(-180f, -135f);
        }

        Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * player.forward;
        return dir.normalized;
    }

    private float GetWeightedDistanceMultiplier()
    {
        float roll = Random.Range(0f, 100f);

        if (roll < 60f) return Random.Range(1.0f, 1.3f);      // 근거리
        else if (roll < 90f) return Random.Range(1.3f, 1.7f); // 중거리
        else return Random.Range(1.7f, 2.0f);                // 원거리
    }
}