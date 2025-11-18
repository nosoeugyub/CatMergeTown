using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ALBUSDEV; // Singleton 사용
using System;

// 1. 이 구조체를 CatMerchantManager 클래스 *위에* 추가
[System.Serializable]
public struct SpawnArrivalPair
{
    [Tooltip("상인이 처음 나타나는 '소환' 지점")]
    public Transform spawnPoint;
    [Tooltip("소환된 상인이 걸어서 이동할 '도착(영업)' 지점")]
    public Transform arrivalPoint;
}

public class CatMerchantManager : Singleton<CatMerchantManager>
{
    [Header("고양이 상인이 나타날 장소")]
    // 2. Transform[]을 SpawnArrivalPair[]로 변경
    public SpawnArrivalPair[] spawnLocations; // << 수정됨

    [Header("고양이 등장하는 주기")]
    public float spawnIntervalSeconds = 300.0f; // 예시: 5분

    [Header("고양이 이동 설정")]
    [Tooltip("소환된 후, 이동을 시작할 때까지의 대기 시간(N초)")]
    public float moveDelaySeconds = 3.0f; // << N초 (요청사항)

    // ... (내부 상태 변수들은 그대로) ...
    private bool isMerchantSpawned = false;
    private GameObject currentMerchantInstance;

    private void Start()
    {
        StartCoroutine(SpawnTimerCoroutine());
    }

    public IEnumerator SpawnTimerCoroutine()
    {
        while (true)
        {
            if (!isMerchantSpawned)
            {
                yield return new WaitForSeconds(spawnIntervalSeconds);
                SpawnMerchant();
            }
            else
            {
                yield return new WaitForSeconds(1.0f);
            }
        }
    }

    private void SpawnMerchant()
    {
        // 3. spawnLocations 배열을 사용하도록 수정
        if (spawnLocations.Length == 0)
        {
            Debug.LogError("고양이 상인 스폰/도착 위치가 지정되지 않았습니다!");
            return;
        }

        // 4. 랜덤 위치 '쌍'을 선택
        int randomIndex = UnityEngine.Random.Range(0, spawnLocations.Length);
        SpawnArrivalPair selectedLocation = spawnLocations[randomIndex]; // << 수정됨

        // 5. '소환 지점(spawnPoint)'에 오브젝트 풀로 생성
        currentMerchantInstance = ObjectPool.instance.GetObjectFromPool(Utill_String.CatMerchant);
        currentMerchantInstance.transform.position = selectedLocation.spawnPoint.position; // << 수정됨
        currentMerchantInstance.gameObject.SetActive(true);

        // 6. [매우 중요] 스폰된 상인에게 '도착 지점'과 'N초'를 전달
        CatMerchant merchantScript = currentMerchantInstance.GetComponent<CatMerchant>();
        if (merchantScript != null)
        {
            // '도착 지점'과 'N초'를 전달하며 이동 시작을 명령합니다.
            merchantScript.SetupArrival(selectedLocation.arrivalPoint.position, moveDelaySeconds);
        }
        else
        {
            Debug.LogError("CatMerchant 프리팹에 CatMerchant 스크립트가 없습니다!");
        }

        isMerchantSpawned = true;
    }

    public void OnMerchantDeparted()
    {
        isMerchantSpawned = false;
        currentMerchantInstance = null;
        Debug.Log("고양이 상인이 떠났습니다. 다음 스폰 타이머를 시작합니다.");
    }
}