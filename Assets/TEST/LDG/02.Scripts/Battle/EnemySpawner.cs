using JetBrains.Annotations;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class EnemySpawner
{
    private GameObject enemy;

    private Transform player;

    private GroundChecker groundChecker = new GroundChecker();

    private const float Distance = 20f;
    
    public EnemySpawner(Transform player)
    {
        this.player = player;
        //groundChecker.SetGroundLayer(7); //현재는 숫자로 했는데 나중에 상수 값으로 정의해서 변경해야 됨
    }


    //매개변수로 웨이브 내에서 나올 적들의 정보 값을 받아와야 함
    //string값?
    public void SpawnEnemy(string enemyName, int spawnCount)
    {
        for (int i = 0; i < spawnCount; i++)
        {
            //매번 새로운 임의의 방향과 위치를 계산합니다.
            Vector2 randomDirection = Random.insideUnitCircle.normalized;
            Vector3 offset = new Vector3(randomDirection.x, 0, randomDirection.y) * Distance;
            Vector3 offsetPosition = offset + player.position;

            Vector3 floorPostition; // 바닥 체크로 얻은 위치값을 저장받을 변수


            //매번 새로운 임의의 위치에 대해 바닥 체크를 수행합니다.
            if (groundChecker.TryGetGroundPosition(offsetPosition, out floorPostition))
            {
                //바닥 체크에 성공한 위치에 적 한 마리를 스폰합니다.
                Enemy spwanEnemy = ObjectPool.Instance.GetObjectFromPool(enemyName).GetComponent<Enemy>();
                Debug.Log("적 생성 완료 " + " , 스폰 위치 : " + floorPostition);

                spwanEnemy.transform.position = floorPostition;

                spwanEnemy.gameObject.SetActive(true);
                
                spwanEnemy.SetTartget(player.transform);
            }
            else
            {
                // 해당 위치에 바닥이 없어서 생성 X. 
            }
        }
    }
}


