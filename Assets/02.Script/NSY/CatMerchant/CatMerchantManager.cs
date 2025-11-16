using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ALBUSDEV;
using System;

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
        int randomIndex = UnityEngine.Random.Range(0, spawnPoints.Length);
        Transform randomSpawnPoint = spawnPoints[randomIndex];

        // 6. 프리팹을 해당 위치에 생성
        currentMerchantInstance = ObjectPool.instance.GetObjectFromPool(Utill_String.CatMerchant);
        currentMerchantInstance.transform.position = randomSpawnPoint.transform.position;
        currentMerchantInstance.gameObject.SetActive(true);

        // 7. 상인이 스폰되었다고 상태 변경
        isMerchantSpawned = true;
    }

    /// <summary>
    /// 기획 6: 상인이 퇴장할 때 CatMerchant 스크립트에서 호출할 함수
    /// </summary>
    public void OnMerchantDeparted()
    {
        // CatMerchant 스크립트의 LeaveShop() 함수 마지막에 
        // CatMerchantManager.Instance.OnMerchantDeparted(); 를 호출해주세요.

        isMerchantSpawned = false;
        currentMerchantInstance = null; // 참조 제거 (필수는 아니지만 정리 차원)

        Debug.Log("고양이 상인이 떠났습니다. 다음 스폰 타이머를 시작합니다.");
        // SpawnTimerCoroutine이 자동으로 다음 스폰을 준비합니다.
    }
}
