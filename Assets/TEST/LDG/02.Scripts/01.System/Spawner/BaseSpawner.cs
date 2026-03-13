
using UnityEngine;

public abstract class BaseSpawner : IDependencyInjectable
{
    protected IServiceResolver _serviceResolver;

    protected Transform player;
    protected GroundChecker groundChecker = new GroundChecker();

    public BaseSpawner(Transform player)
    {
        this.player = player;
        groundChecker.SetGroundLayer(LayerMask.NameToLayer("Ground"));
    }

    // 공통: 가중치가 적용된 스폰 위치 계산
    protected Vector3 GetRandomSpawnPosition(float baseDistance)
    {
        Vector3 spawnDirection = GetWeightedDirection(player);
        float spawnDistance = baseDistance * GetWeightedDistanceMultiplier();
        return player.position + spawnDirection * spawnDistance;
    }

    // 공통: 바닥 위치 확인 및 객체 풀링 기본 로직
    protected GameObject GetPooledObjectAtPosition(string objectName, Vector3 targetPosition)
    {
        if (groundChecker.TryGetGroundPosition(targetPosition, out Vector3 floorPosition))
        {
            GameObject obj = ObjectPool.Instance.GetObjectFromPool(objectName);
            obj.transform.position = floorPosition;
            return obj;
        }

        Debug.Log($"{objectName}을(를) 소환할 적절한 바닥을 찾지 못했습니다.");
        return null;
    }

    private Vector3 GetWeightedDirection(Transform player)
    {
        float roll = Random.Range(0f, 100f);
        float angleDeg;

        if (roll < 60f) angleDeg = Random.Range(-45f, 45f); // 전방
        else if (roll < 90f)
        {
            bool left = Random.value < 0.5f;
            angleDeg = left ? Random.Range(45f, 135f) : Random.Range(-135f, -45f); // 측면
        }
        else
        {
            bool left = Random.value < 0.5f;
            angleDeg = left ? Random.Range(135f, 180f) : Random.Range(-180f, -135f); // 후방
        }

        return (Quaternion.Euler(0f, angleDeg, 0f) * player.forward).normalized;
    }

    private float GetWeightedDistanceMultiplier()
    {
        float roll = Random.Range(0f, 100f);
        if (roll < 60f) return Random.Range(1.0f, 1.3f);
        else if (roll < 90f) return Random.Range(1.3f, 1.7f);
        return Random.Range(1.7f, 2.0f);
    }

    public virtual void InjectDependencies(IServiceResolver resolver)
    {
        _serviceResolver = resolver;
    }
}