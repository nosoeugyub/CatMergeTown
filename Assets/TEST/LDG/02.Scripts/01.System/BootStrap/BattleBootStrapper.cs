
using Cinemachine;
using FMODUnity;
using System.Collections.Generic;
using UnityEngine;

public class BattleBootstrapper : MonoBehaviour
{
    [Header("Environment & Spawning")]
    [SerializeField] private Vector3 spawnPos = Vector3.zero;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private CinemachineFreeLook freeLookCamera;

    [Header("Data & Media")]
    [SerializeField] private ParticleDataBase particleDataBase;
    [SerializeField] private FMODSoundStorage sfxSoundStorage;
    [SerializeField] private BattleItemDataList battleItems;
    [SerializeField] private EventReference bgm;

    private void Start()
    {
        // 1. 순수 C# 클래스 인스턴스 생성 및 ServiceLocator 등록
        var timeScaleProvider = new BattleProgress();
        ServiceLocator.Register(timeScaleProvider);

        var levelSystem = new LevelSystem();
        ServiceLocator.Register(levelSystem);

        // 2. 의존성이 필요한 객체는 Locator에서 꺼내서 주입 (BattleManager 전체를 넘기지 않음)
        var expGiver = new ExperienceGiver();
        expGiver.Init(timeScaleProvider); // 예시: 필요한 정보만 명확히 전달
        ServiceLocator.Register(expGiver);

        var soundManager = new FMODSoundManager();
        soundManager.Init(sfxSoundStorage);
        soundManager.PlayBGM(bgm);
        ServiceLocator.Register(soundManager);

        var cursorControl = new CursorControl();
        ServiceLocator.Register(cursorControl);

        var inGameDataStroage = new InGameDataStorage();
        ServiceLocator.Register(inGameDataStroage);

        ServiceLocator.Register(particleDataBase);

        var itemDataDic = new ItemRepository(battleItems);

        ServiceLocator.Register(itemDataDic);


        // 3. 플레이어 스폰 및 카메라 세팅 로직
        SpawnPlayerAndSetupCamera();
    }

    private void SpawnPlayerAndSetupCamera()
    {
        GameObject player = ObjectPool.Instance.GetObjectFromPool("AttackTestPlayer");
        player.SetActive(true);
        player.transform.position = spawnPos;

        PlayerCharacter character = player.GetComponent<PlayerCharacter>();
        freeLookCamera.LookAt = character.CameraRoot.transform;
        freeLookCamera.Follow = character.CameraRoot.transform;
    }

    private void OnDestroy()
    {
        // 씬이 끝날 때 자원 해제
        ServiceLocator.Get<FMODSoundManager>()?.OnDisable();
        ServiceLocator.Get<CursorControl>()?.OnDisable();
        ServiceLocator.Clear();
    }
}