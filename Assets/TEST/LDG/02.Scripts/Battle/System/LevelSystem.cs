
//경험치 프랍 생성 및 레벨업 시 보상 출력 관리
using System;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public class LevelSystem
{
    //경험치 획득 드롭 (경험치를 몬스터를 쓰러트렸다고 자동으로 획득하는 것이 아닌 경험치가 아이템화 되어 드롭됨)
    [SerializeField] private GameObject expObj; //프리팹
    public Button dummyLevelUPBtn;
    public bool canGetEXP { get; private set; } = true; //경험치를 현재 획득 가능한 상태인지(레벨 업시 보상이 출력되는 도중에는 경험치를 획득하지 못하도록 제어)

    public event Action levelIncreased;


    private const int poolSize = 100;

    public void Pre_SpawnEXP()
    {
        for (int i = 0; i < poolSize; i++)
        {
            ObjectPool.Instance.GetObjectFromPool("EXP_ITEM");
        }
    }

    //스폰시킬 위치를 받아 해당 위치에 경험치 오브젝트를 스폰시킵니다.
    public void SpawnEXP(Vector3 spawnPos)
    {
        GameObject spawnedExpObj = ObjectPool.Instance.GetObjectFromPool("EXP_ITEM");
        spawnedExpObj.transform.position = spawnPos;
    }

    public int LevelUP(int currentLevel = 1)
    {
        //최대 레벨일시 종료
        if (currentLevel >= 30) return 0;

        //레벨 증가
        currentLevel++;


        //보상슬롯 오픈(현재 플레이어가 획득한 아이템 현황도 받아야함)
        OpenRewardPanel();

        return currentLevel;
    }

    public void OpenRewardPanel()
    {
        canGetEXP = false;

        levelIncreased?.Invoke();
    }

    public void CloseRewardPanel()
    {
        canGetEXP = true;
    }

}