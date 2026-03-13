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

    private IServiceResolver serviceResolver;

    private void Awake()
    {
        serviceResolver = ServiceLocator.Instance;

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

        // 4. 씬 내에 존재하는 모든 ITargetable 등록(생성된 개체 중)
        RegisterExistingTargets();

        // 5. UI 초기화 (모든 서비스가 등록된 후)
        if (hudDisplay != null)
        {
            hudDisplay.Init(
                serviceResolver.Get<LevelSystem>(),
                serviceResolver.Get<IBattleStatus>()
            );
        }

        if(levelRewardManager != null)
        {
            levelRewardManager.Init(
                serviceResolver.Get<LevelSystem>()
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
        var progress = serviceResolver.Get<BattleProgress>();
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

        player.InjectDependencies(serviceResolver);

        player.SetActive(true);
        player.transform.position = spawnPos;

        if (player.TryGetComponent<PlayerCharacter>(out var character))
        {
            freeLookCamera.LookAt = character.CameraRoot.transform;
            freeLookCamera.Follow = character.CameraRoot.transform;
        }

        ItemSpawner itemSpawner = new ItemSpawner(player.transform);
        EnemySpawner enemySpawner = new EnemySpawner(player.transform, serviceResolver.Get<BattleProgress>());

        itemSpawner.InjectDependencies(serviceResolver);
        enemySpawner.InjectDependencies(serviceResolver);

        // 스포너들은 플레이어 Transform이 필요하므로 여기서 생성/등록
        ServiceLocator.Instance.Register(itemSpawner);
        ServiceLocator.Instance.Register(enemySpawner);
    }

    /// <summary>
    /// 씬에 이미 배치되어 있는 모든 ITargetable 객체들을 찾아 TargetManagement에 등록합니다.
    /// </summary>
    private void RegisterExistingTargets()
    {
        var targetManager = serviceResolver.Get<TargetManagement>();

        // 1. 씬 내의 모든 MonoBehaviour 중 ITargetable을 구현한 것들을 찾습니다.
        // (FindObjectsInactive.Exclude를 사용하여 활성화된 대상만 찾거나, 필요 시 Include로 변경 가능)
        var existingTargets = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);

        int registerCount = 0;
        foreach (var mono in existingTargets)
        {
            if (mono is ITargetable target)
            {
                targetManager.RegisterTarget(target);
                registerCount++;
            }
        }

        Debug.Log($"<color=cyan><b>[Bootstrapper]</b> {registerCount}개의 기존 타겟 등록 완료</color>");
    }


    private void OnDestroy()
    {
        if (serviceResolver.IsRegistered<FMODSoundManager>())
            serviceResolver.Get<FMODSoundManager>().OnDisable();

        if (serviceResolver.IsRegistered<CursorControl>())
            serviceResolver.Get<CursorControl>().OnDisable();

        ServiceLocator.Instance.Clear();
    }

}