using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ALBUSDEV;
public class CatMerchantManager : Singleton<CatMerchantManager>
{
    [Header("고양이 상인이 나타날 장소")]
    public Transform[] spawnPoints;

    [Header("고양이 등장하는 주기")]
    public float spawnIntervalSeconds;

    // 2. 내부 상태 변수
    private bool isMerchantSpawned = false; // 현재 상인이 맵에 스폰되어 있는지
    private GameObject currentMerchantInstance; // 현재 스폰된 상인 인스턴스 (관리용)

    private void Start()
    {
        StartCoroutine(SpawnTimerCoroutine());
    }

    /// <summary>
    ///  N초마다 상인 스폰을 체크하는 메인 코루틴
    /// </summary>
    public IEnumerator SpawnTimerCoroutine()
    {
        // 게임이 실행되는 동안 계속 반복
        while (true)
        {
            // 4. 상인이 맵에 없다면
            if (!isMerchantSpawned)
            {
                // N초만큼 기다립니다.
                yield return new WaitForSeconds(spawnIntervalSeconds);

                // N초가 지났으므로 상인을 스폰합니다.
                SpawnMerchant();
            }
            else
            {
                // 상인이 이미 스폰되어 있다면, 1초마다 다시 체크
                yield return new WaitForSeconds(1.0f);
            }
        }
    }

    /// <summary>
    ///  랜덤 위치에 상인을 스폰
    /// </summary>
    
    private void SpawnMerchant()
    {
        if (spawnPoints.Length == 0)
        {
            Debug.LogError("고양이 상인 스폰 위치가 지정되지 않았습니다!");
            return;
        }

        // 5. 스폰 위치 배열에서 랜덤 인덱스 선택
        int randomIndex = Random.Range(0, spawnPoints.Length);
        Transform randomSpawnPoint = spawnPoints[randomIndex];

        // 6. 프리팹을 해당 위치에 생성
        currentMerchantInstance = ObjectPool.instance.GetObjectFromPool(Utill_String.Chibi_Cat_Show_Equipment);
        currentMerchantInstance.gameObject.SetActive(true);

        // 7. 상인이 스폰되었다고 상태 변경
        isMerchantSpawned = true;
    }
}
