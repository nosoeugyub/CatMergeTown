using ALBUSDEV;
using Cinemachine;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BattleManager : Singleton<BattleManager>
{
    //생성시킬 플레이어의 프리팹(혹은 해당 매니저에 프리팹을 넣어줘도 됨)
    [SerializeField] private GameObject player;

    //현재는 벡터 방식 스폰(추후 스폰포인트 트랜스폼 연결 방식으로 변경예정)
    [SerializeField] private Vector3 spawnPos = Vector3.zero;

    [field: SerializeField] public WaveInfo waveInfo { get; private set; }
    [field: SerializeField] public BattleItemDataList itemDataList { get; private set; }
    [field: SerializeField] public Dictionary<int, BattleItemData> itemDataDic = new Dictionary<int, BattleItemData>();

    private WaveManager waveManager;
    [field: SerializeField] public LevelSystem levelSystem { get; private set; }


    public Camera mainCamera;
    //더미 시네머신 프리룩 카메라
    public CinemachineFreeLook freeLookCamera;

    protected override void OnDisable()
    {
        base.OnDisable();
    }


    private void Start()
    {
        player = ObjectPool.instance.GetObjectFromPool("AttackTestPlayer");
        player.gameObject.SetActive(true);
        player.transform.position = spawnPos;

        waveManager = new WaveManager(waveInfo, player.transform, this);
        levelSystem.PreSpawnExpItems();

        LevelRewardManager levelRewardManager = FindAnyObjectByType<LevelRewardManager>();
        levelRewardManager.Init(levelSystem);

        itemDataDic.Clear();
        for (int i = 0; i < itemDataList.Datas.Count; i++)
        {
            itemDataDic.Add(itemDataList.Datas[i].ID, itemDataList.Datas[i]);
        }


        freeLookCamera.LookAt = player.transform;
        freeLookCamera.Follow = player.transform;

        //전투시에는 커서잠금이 필요
        //Cursor.lockState = CursorLockMode.Locked; 
    }

    private void Update()
    {
        //Debug.Log("시간 체크");
        waveManager.CheckCurrentTime(Time.deltaTime);
    }

    public float GetLeftTime()
    {
        return waveManager.GetLeftTime();
    }    


}