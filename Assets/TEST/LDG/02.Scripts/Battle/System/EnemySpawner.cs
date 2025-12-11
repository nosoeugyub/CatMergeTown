using JetBrains.Annotations;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class EnemySpawner
{
    private GameObject enemy;

    private Transform player;

    private GroundChecker groundChecker = new GroundChecker();

    private const float SpawnDistance = 20f;
    
    public EnemySpawner(Transform player)
    {
        this.player = player;
        groundChecker.SetGroundLayer(LayerMask.NameToLayer("Ground")); //현재는 숫자로 했는데 나중에 상수 값으로 정의해서 변경해야 됨
    }


    //매개변수로 웨이브 내에서 나올 적들의 정보 값을 받아와야 함
    //string값?
    public void SpawnEnemy(string enemyName, int spawnCount)
    {
        Vector2 randomDirection;
        Vector3 offset = Utill_Standard.vector3zero; // 초기화
        Vector3 offsetPosition;
        Vector3 floorPosition;// 바닥 체크로 얻은 위치값을 저장받을 변수

        Transform playerTransform = player.transform;
        Vector3 playerPos = player.position;


        for (int i = 0; i < spawnCount; i++)
        {
            //매번 새로운 임의의 방향과 위치를 계산합니다.
            randomDirection = Random.insideUnitCircle.normalized;

            offset.x = randomDirection.x * SpawnDistance; offset.y = 0f; offset.z = randomDirection.y * SpawnDistance;
            
            offsetPosition = offset + playerTransform.position;


            //매번 새로운 임의의 위치에 대해 바닥 체크를 수행합니다.
            if (groundChecker.TryGetGroundPosition(offsetPosition, out floorPosition))
            {
                //바닥 체크에 성공한 위치에 적 한 마리를 스폰합니다.
                GameObject obj = ObjectPool.Instance.GetObjectFromPool(enemyName);
                Enemy spawnEnemy = obj.GetComponent<Enemy>();
                spawnEnemy.transform.position = floorPosition;

                spawnEnemy.gameObject.SetActive(true);

                spawnEnemy.SetTartget(player.transform);
            }
            else
            {
                // 해당 위치에 바닥이 없어서 생성 X. 

                Debug.Log("바닥이 아님");

            }
        }
    }
}


