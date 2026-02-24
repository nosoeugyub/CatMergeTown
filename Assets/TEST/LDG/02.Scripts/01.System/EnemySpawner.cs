using UnityEngine;
using RPGStatSystem;


public class EnemySpawner
{
    private GameObject enemy;

    private Transform player;

    private GroundChecker groundChecker = new GroundChecker();

    private const float baseSpawnDistance = 20f;
    
    public EnemySpawner(Transform player)
    {
        this.player = player;
        groundChecker.SetGroundLayer(LayerMask.NameToLayer("Ground"));
    }


    //매개변수로 웨이브 내에서 나올 적들의 정보 값을 받아와야 함
    //string값?
    public void SpawnEnemy(string enemyName, int spawnCount)
    {
        Vector3 spawnPosition;
        Vector3 spawnDirection;
        Vector3 floorPosition;// 바닥 체크로 얻은 위치값을 저장받을 변수
        Transform playerTransform = player.transform;

        for (int i = 0; i < spawnCount; i++)
        {
            spawnDirection = GetWeightedDirection(playerTransform);

            float spawnDistance = baseSpawnDistance * GetWeightedDistanceMultiplier();

            spawnPosition = player.transform.position + spawnDirection * spawnDistance;

            //매번 새로운 임의의 위치에 대해 바닥 체크를 수행합니다.
            if (groundChecker.TryGetGroundPosition(spawnPosition, out floorPosition))
            {
                //바닥 체크에 성공한 위치에 적 한 마리를 스폰합니다.
                GameObject obj = ObjectPool.Instance.GetObjectFromPool(enemyName);
                Enemy spawnEnemy = obj.GetComponent<Enemy>();

                spawnEnemy.transform.position = floorPosition;

                spawnEnemy.gameObject.SetActive(true);

                spawnEnemy.SetTartget(player.transform);

                //스테이터스 증가
                float multiplier = BattleManager.Instance.timeScaleProvider.GetStatMultiplier();

                // modifier에 (multiplier - 1f)를 해서 전달하세요!
                spawnEnemy.IncreaseCurrentStatus(StatType.MaxHealth,
                    new StatModifier(multiplier - 1f, StatModifierType.PercentMult, spawnEnemy));

                spawnEnemy.IncreaseCurrentStatus(StatType.AttackPower,
                    new StatModifier(multiplier - 1f, StatModifierType.PercentMult, spawnEnemy));
            }
            else
            {
                // 해당 위치에 바닥이 없어서 생성 X. 

                Debug.Log("바닥이 아님");

            }
        }
    }

    //스폰시킬 범위를 앞, 뒤, 옆으로 나눠 랜덤 확률로 해당 범위 내에서 스폰되도록 설정
    private Vector3 GetWeightedDirection(Transform player)
    {
        float roll = Random.Range(0f, 100f);
        float angleDeg;

        if (roll < 60f)
        {
            // 전방 60%
            angleDeg = Random.Range(-45f, 45f);
        }
        else if (roll < 90f)
        {
            // 측면 30%
            bool left = Random.value < 0.5f;

            angleDeg = left
                ? Random.Range(45f, 135f)     // 좌
                : Random.Range(-135f, -45f); // 우
        }
        else
        {
            // 후방 10%
            bool left = Random.value < 0.5f;

            angleDeg = left
                ? Random.Range(135f, 180f)
                : Random.Range(-180f, -135f);
        }

        Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * player.forward;
        return dir.normalized;
    }

    private float GetWeightedDistanceMultiplier()
    {
        float roll = Random.Range(0f, 100f);

        if (roll < 60f)
        {
            // 근거리 (1.0배 ~ 1.3배) - 60% 확률
            return Random.Range(1.0f, 1.3f);
        }
        else if (roll < 90f)
        {
            // 중거리 (1.3배 ~ 1.7배) - 30% 확률
            return Random.Range(1.3f, 1.7f);
        }
        else
        {
            // 원거리 (1.7배 ~ 2.0배) - 10% 확률
            return Random.Range(1.7f, 2.0f);
        }
    }


}


