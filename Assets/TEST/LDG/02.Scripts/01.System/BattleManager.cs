using ALBUSDEV;
using Cinemachine;
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BattleManager : Singleton<BattleManager>
{
    #region 시간관리

    [field: SerializeField] public float GameTimeScale { get; private set; } = 1f; // 게임 전체의 시간 배율
    
    [field: SerializeField] public BattleProgress timeScaleProvider { get; private set; } = new BattleProgress();

    #endregion
    #region 웨이브 관리
    [field: SerializeField] public WaveInfo waveInfo { get; private set; }
    [SerializeField]private WaveManager waveManager;

    #endregion

    [field: SerializeField] public InGameDataStorage InGameDataStorage { get; private set; } = new InGameDataStorage();
    [field: SerializeField] public StageClearInvoker StageClearInvoker { get; private set; } = new StageClearInvoker();

    //플레이어 레벨시스템
    public LevelSystem levelSystem { get; private set; } = new LevelSystem();

    //경험치 출력
    public ExperienceGiver experienceGiver { get; private set; } = new ExperienceGiver();
    public ItemSpawner ItemSpawner { get; private set; } = new ItemSpawner();
    public EnemyConditionChecker enemyConditionChecker { get; private set; } = new EnemyConditionChecker();

    //파티클
    private CombatEffectManager effectPlayer;
    [SerializeField] private ParticleDataBase particleDataBase;



    //효과음 사운드 + BGM
    [field: SerializeField] public FMODSoundStorage sfxSoundStorage { get; private set; }
    [field: SerializeField] public EventReference bgm;

    //사운드 출력
    private FMODSoundManager battleSoundManager;

    private CursorControl cursorControl;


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
        
        //할당한 이벤트 제거
        battleSoundManager.OnDisable();
        cursorControl.OnDisable();

        experienceGiver.OnExpGiven -= HandleExpGiven;

    }


    private void Start()
    {
        //레벨 보상 관리자 초기화
        LevelRewardManager levelRewardManager = FindAnyObjectByType<LevelRewardManager>();
        levelRewardManager.Init(levelSystem);
        
        //경험치 관리자
        experienceGiver.Init(this);
        experienceGiver.OnExpGiven += HandleExpGiven;

        //공유 파티클 플레이어
        effectPlayer = new CombatEffectManager(particleDataBase);

        //(효과음)사운드 인보커 초기화
        battleSoundManager = new FMODSoundManager();
        battleSoundManager.Init(sfxSoundStorage);
        battleSoundManager.PlayBGM(bgm);

        //아이템 데이터 딕셔너리에 데이터 저장(다른 곳으로 이주 예정)
        itemDataDic.Clear();
        for (int i = 0; i < itemDataList.Datas.Count; i++)
        {
            itemDataDic.Add(itemDataList.Datas[i].ID, itemDataList.Datas[i]);
        }

        //플레이어 스폰위치에 생성
        GameObject player = ObjectPool.instance.GetObjectFromPool("AttackTestPlayer");
        player.gameObject.SetActive(true);
        player.transform.position = spawnPos;


        PlayerCharacter character = player.GetComponent<PlayerCharacter>();
        //플레이어 기준으로 카메라 타겟 팔로우 설정
        freeLookCamera.LookAt = character.CameraRoot.transform;
        freeLookCamera.Follow = character.CameraRoot.transform;


        //웨이브 시작
        waveManager = new WaveManager(waveInfo, player.transform, timeScaleProvider, this);
        waveManager.OnWaveFinished += HandleWaveClear;


        //커서 시스템 기본 생성시 커서를 잠금 상태로 설정합니다.
        cursorControl = new CursorControl();
    }

    private void Update()
    {
        timeScaleProvider.UpdateTime(Time.deltaTime);
        waveManager.UpdateWave();
        enemyConditionChecker.UpdateConditions();
    }

    public float GetLeftTime()
    {
        return waveManager.GetLeftTime();
    }

    public float GetLeftTime_Minutes()
    {
        float currentMinute = GetLeftTime() / 60f;
        return currentMinute;
    }

    // 종료 시 실행될 로직을 따로 분리
    public void HandleWaveClear()
    {
        Debug.Log("웨이브 종료! 승리!");

        // 결과 UI 표시
        // 다음 스테이지 로드 등
    }

    private void HandleExpGiven(Vector3 pos, double amount)
    {
        ExpOrb orb = ItemSpawner.SpawnItem("EXP_ITEM", pos).GetComponentInChildren<ExpOrb>();
        orb.SetExp(amount);
    }

}