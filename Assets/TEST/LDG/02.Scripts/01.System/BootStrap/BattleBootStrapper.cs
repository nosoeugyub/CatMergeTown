using Cinemachine;
using FMODUnity;
using UnityEngine;

public class BattleBootstrapper : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BattleManager battleManager; // WaveInfo를 가져오기 위함
    [SerializeField] private HUDDisplay hudDisplay;
    [SerializeField] private LevelRewardManager levelRewardManager; // WaveManager에 전달하기 위함

    [Header("Environment & Spawning")]
    [SerializeField] private string spawnPlayerName;
    [SerializeField] private Vector3 spawnPos = Vector3.zero;
    [SerializeField] private CinemachineFreeLook freeLookCamera;

    [Header("Data Bases")]
    [SerializeField] private ParticleDataBase particleDataBase;
    [SerializeField] private BattleItemDataList battleItems;

    [Header("Sound & Media")]
    [SerializeField] private FMODSoundStorage sfxSoundStorage;
    [SerializeField] private EventReference bgm;

    private void Awake()
    {
        // 1. 자동 등록 서비스 로드 (BattleProgress 등)
        ServiceAutoLoader.LoadAllServices();

        // 2. 수동 등록 및 의존성 조립
        RegisterAndAssemble();
    }

    private void Start()
    {
        // 3. 게임 월드 구성
        SpawnSetup();

        // 4. UI 초기화 (모든 서비스가 등록된 후)
        if (hudDisplay != null)
        {
            hudDisplay.Init(
                ServiceLocator.Get<LevelSystem>(),
                ServiceLocator.Get<IBattleStatus>()
            );
        }

        if(levelRewardManager != null)
        {
            levelRewardManager.Init(
                ServiceLocator.Get<LevelSystem>()
            );
        }

        Debug.Log("<color=green><b>[Bootstrapper]</b> 조립 및 UI 연결 완료</color>");
    }

    private void RegisterAndAssemble()
    {
        // 기초 데이터 등록
        ServiceLocator.Register(particleDataBase);
        ServiceLocator.Register(new ItemRepository(battleItems));
        ServiceLocator.Register(new CursorControl());
        ServiceLocator.Register(new InGameDataStorage());

        // 사운드 시스템
        var soundManager = new FMODSoundManager();
        soundManager.Init(sfxSoundStorage);
        soundManager.PlayBGM(bgm);
        ServiceLocator.Register(soundManager);

        // 핵심 로직 조립 (BattleManager의 WaveInfo 활용)
        var progress = ServiceLocator.Get<BattleProgress>();
        var waveManager = new WaveManager(battleManager.waveInfo, progress);

        // WaveManager를 클래스 타입과 인터페이스 타입 두 가지로 등록
        ServiceLocator.Register(waveManager);
        ServiceLocator.Register<IBattleStatus>(waveManager);

        // 경험치 시스템 (의존성 주입)
        var expGiver = new ExperienceGiver();
        expGiver.Init(progress);
        ServiceLocator.Register(expGiver);
    }

    private void SpawnSetup()
    {
        GameObject player = ObjectPool.Instance.GetObjectFromPool(spawnPlayerName);
        player.SetActive(true);
        player.transform.position = spawnPos;

        if (player.TryGetComponent<PlayerCharacter>(out var character))
        {
            freeLookCamera.LookAt = character.CameraRoot.transform;
            freeLookCamera.Follow = character.CameraRoot.transform;
        }

        // 스포너들은 플레이어 Transform이 필요하므로 여기서 생성/등록
        ServiceLocator.Register(new ItemSpawner(player.transform));
        ServiceLocator.Register(new EnemySpawner(player.transform, ServiceLocator.Get<BattleProgress>()));
    }

    private void OnDestroy()
    {
        if (ServiceLocator.IsRegistered<FMODSoundManager>())
            ServiceLocator.Get<FMODSoundManager>().OnDisable();

        if (ServiceLocator.IsRegistered<CursorControl>())
            ServiceLocator.Get<CursorControl>().OnDisable();

        ServiceLocator.Clear();
    }
}