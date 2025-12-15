using ALBUSDEV;
using Cinemachine;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BattleManager : Singleton<BattleManager>
{


    #region 웨이브 관리
    [field: SerializeField] public WaveInfo waveInfo { get; private set; }
    private WaveManager waveManager;

    #endregion

    //플레이어 레벨시스템
    public LevelSystem levelSystem { get; private set; } = new LevelSystem();


    [field: SerializeField] public FMODSoundStorage soundStorage { get; private set; }

    //사운드 출력
    private FMODSoundManager soundInvoker;

    //다른 클래스에서 관리해야 하는 것들..


    //플레이어 스폰 위치 설정
    [SerializeField] private Vector3 spawnPos = Vector3.zero;


    //아이템 데이터
    [field : SerializeField] public BattleItemDataList itemDataList { get; private set; }
    public Dictionary<int, BattleItemData> itemDataDic = new Dictionary<int, BattleItemData>();

    //카메라
    public Camera mainCamera;
    public CinemachineFreeLook freeLookCamera;

    protected override void OnDisable()
    {
        base.OnDisable();
        soundInvoker.OnDisable();
    }


    private void Start()
    {
        //레벨 보상 관리자 초기화
        LevelRewardManager levelRewardManager = FindAnyObjectByType<LevelRewardManager>();
        levelRewardManager.Init(levelSystem);

        //(효과음)사운드 인보커 초기화
        soundInvoker = new FMODSoundManager();
        soundInvoker.Init(soundStorage);

        //아이템 데이터 딕셔너리에 데이터 저장
        itemDataDic.Clear();
        for (int i = 0; i < itemDataList.Datas.Count; i++)
        {
            itemDataDic.Add(itemDataList.Datas[i].ID, itemDataList.Datas[i]);
        }

        //플레이어 스폰위치에 생성
        GameObject player = ObjectPool.instance.GetObjectFromPool("AttackTestPlayer");
        player.gameObject.SetActive(true);
        player.transform.position = spawnPos;
        //플레이어 기준으로 카메라 타겟 팔로우 설정
        freeLookCamera.LookAt = player.transform;
        freeLookCamera.Follow = player.transform;


        //웨이브 시작
        waveManager = new WaveManager(waveInfo, player.transform, this);
        
        //경험치 구 사전 생성
        levelSystem.PreSpawnExpItems();

     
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