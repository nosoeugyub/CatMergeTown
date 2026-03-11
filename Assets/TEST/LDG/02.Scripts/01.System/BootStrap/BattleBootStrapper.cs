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
        //풀이 전부 로드 될 때까지 대기


        // 3. 게임 월드 구성
        SpawnSetup();

        // 4. UI 초기화 (모든 서비스가 등록된 후)
        if (hudDisplay != null)
        {
            hudDisplay.Init(
                ServiceLocator.Instance.Get<LevelSystem>(),
                ServiceLocator.Instance.Get<IBattleStatus>()
            );
        }

        if(levelRewardManager != null)
        {
            levelRewardManager.Init(
                ServiceLocator.Instance.Get<LevelSystem>()
            );
        }

        Debug.Log("<color=green><b>[Bootstrapper]</b> 조립 및 UI 연결 완료</color>");
    }

    private void RegisterAndAssemble()
    {
        // 기초 데이터 등록
        ServiceLocator.Instance.Register(particleDataBase);
        ServiceLocator.Instance.Register(new ItemRepository(battleItems));
        ServiceLocator.Instance.Register(new CursorControl());
        ServiceLocator.Instance.Register(new InGameDataStorage());

        // 사운드 시스템
        var soundManager = new FMODSoundManager();
        soundManager.Init(sfxSoundStorage);
        soundManager.PlayBGM(bgm);
        ServiceLocator.Instance.Register(soundManager);

        // 핵심 로직 조립 (BattleManager의 WaveInfo 활용)
        var progress = ServiceLocator.Instance.Get<BattleProgress>();
        var waveManager = new WaveManager(battleManager.waveInfo, progress);

        // WaveManager를 클래스 타입과 인터페이스 타입 두 가지로 등록
        ServiceLocator.Instance.Register(waveManager);
        ServiceLocator.Instance.Register<IBattleStatus>(waveManager);

        // 경험치 시스템 (의존성 주입)
        var expGiver = new ExperienceGiver();
        expGiver.Init(ServiceLocator.Instance);
        ServiceLocator.Instance.Register(expGiver);
    }

    //생성과 관련된 클래스들을 생성 및 서비스로케이터에 등록합니다.
    private void SpawnSetup()
    {
        GameObject player = ObjectPool.Instance.GetObjectFromPool(spawnPlayerName);

        InjectToAll(player);

        player.SetActive(true);
        player.transform.position = spawnPos;

        if (player.TryGetComponent<PlayerCharacter>(out var character))
        {
            freeLookCamera.LookAt = character.CameraRoot.transform;
            freeLookCamera.Follow = character.CameraRoot.transform;
        }

        // 스포너들은 플레이어 Transform이 필요하므로 여기서 생성/등록
        ServiceLocator.Instance.Register(new ItemSpawner(player.transform));
        ServiceLocator.Instance.Register(new EnemySpawner(player.transform, ServiceLocator.Instance.Get<BattleProgress>()));
    }

    private void OnDestroy()
    {
        if (ServiceLocator.Instance.IsRegistered<FMODSoundManager>())
            ServiceLocator.Instance.Get<FMODSoundManager>().OnDisable();

        if (ServiceLocator.Instance.IsRegistered<CursorControl>())
            ServiceLocator.Instance.Get<CursorControl>().OnDisable();

        ServiceLocator.Instance.Clear();
    }

    private void InjectToAll(GameObject target)
    {
        var injectables = target.GetComponentsInChildren<IDependencyInjectable>(true);
        foreach (var injectable in injectables)
        {
            injectable.InjectDependencies(ServiceLocator.Instance);
        }
    }


}