using UnityEngine;

public class BattleManager : MonoBehaviour
{
    [field: SerializeField] public WaveInfo waveInfo { get; private set; }

    private WaveManager _waveManager;
    private EnemyConditionChecker _enemyConditionChecker;
    private BattleProgress _timeScaleProvider;

    // Bootstrapper가 모든 준비를 마친 후 Start가 호출됩니다.
    private void Start()
    {
        // 로케이터에서 조립된 부품들을 가져옵니다.
        _timeScaleProvider = ServiceLocator.Instance.Get<BattleProgress>();
        _enemyConditionChecker = ServiceLocator.Instance.Get<EnemyConditionChecker>();
        _waveManager = ServiceLocator.Instance.Get<WaveManager>();

        // 전투 시작
        _waveManager.StartWave();
    }

    private void Update()
    {
        // 심장 박동: 각 시스템의 Update를 호출하여 로직을 구동시킵니다.
        float dt = Time.deltaTime;

        _timeScaleProvider.UpdateTime(dt);
        _waveManager.UpdateWave();
        _enemyConditionChecker.UpdateConditions();
    }

    // 전투 종료 연출 등은 이벤트 버스를 통해 받거나 여기서 관리합니다.
    public void HandleWaveClear()
    {
        Debug.Log("웨이브 종료! 승리 연출 시작");
    }
}