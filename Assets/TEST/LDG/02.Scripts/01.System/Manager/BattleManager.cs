using UnityEngine;

public class BattleManager : MonoBehaviour // 시스템이 분리되었으므로 굳이 복잡한 Singleton일 필요가 줄어듭니다.
{
    [field: SerializeField] public WaveInfo waveInfo { get; private set; }
    private WaveManager waveManager;
    private EnemyConditionChecker enemyConditionChecker;
    private BattleProgress timeScaleProvider;

    private void Start()
    {
        // Bootstrapper에서 생성해둔 시스템을 가져와서 사용
        timeScaleProvider = ServiceLocator.Get<BattleProgress>();
        enemyConditionChecker = new EnemyConditionChecker();
        ServiceLocator.Register(enemyConditionChecker);


        waveManager = new WaveManager(waveInfo, timeScaleProvider);
        waveManager.StartWave();
    }

    private void Update()
    {
        // 전투 흐름 업데이트에만 집중
        timeScaleProvider.UpdateTime(Time.deltaTime);
        waveManager.UpdateWave();
        enemyConditionChecker.UpdateConditions();
    }

    public float GetLeftTime() => waveManager.GetLeftTime();
    
    public float GetLeftTime_Minutes() => GetLeftTime() / 60f;

    public void HandleWaveClear()
    {
        Debug.Log("웨이브 종료! 승리!");
        // 결과 UI 표시 로직
    }
}