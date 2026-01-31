
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class BossHPUIController : MonoBehaviour
{
    [SerializeField] private  GameObject healthUI_Obj; //풀로 만들어놓을 프리팹
    [SerializeField] private Transform ui_Head; //UI에 부모 트랜스폼
    
    public Dictionary<int, HealthUI> activeBossUIs = new Dictionary<int, HealthUI>();

    private int initialPoolSize = 10;
    private Queue<HealthUI> _poolQueue = new Queue<HealthUI>();



    public void Awake()
    {
        BattleEventBus.Instance.Subscribe<BossSpawnEvent>(OnBossSpawn);
        BattleEventBus.Instance.Subscribe<BossHealthEvent>(OnBossHealth);
        BattleEventBus.Instance.Subscribe<BossDefeatEvent>(OnBossDefeat);


        InitializePool();
    }

    private void OnDestroy()
    {
        // 안전하게 구독 해제 (습관화하면 좋습니다)
        if (BattleEventBus.Instance != null)
        {
            BattleEventBus.Instance.Unsubscribe<BossSpawnEvent>(OnBossSpawn);
            BattleEventBus.Instance.Unsubscribe<BossHealthEvent>(OnBossHealth);
            BattleEventBus.Instance.Unsubscribe<BossDefeatEvent>(OnBossDefeat);
        }
    }

    // 풀 초기화 메서드
    private void InitializePool()
    {
        for (int i = 0; i < initialPoolSize; i++)
        {
            CreateNewUIInstance();
        }
    }

    private HealthUI CreateNewUIInstance()
    {
        GameObject newUiObj = Instantiate(healthUI_Obj, ui_Head);
        HealthUI uiScript = newUiObj.GetComponent<HealthUI>();

        newUiObj.SetActive(false); // 꺼진 상태로 생성
        _poolQueue.Enqueue(uiScript); // 큐에 저장

        return uiScript;
    }

    // 2. 보스 등장 -> 큐에서 꺼내서(Dequeue) 사용
    private void OnBossSpawn(BossSpawnEvent evt)
    {
        if (activeBossUIs.ContainsKey(evt.instanceId)) return;

        HealthUI uiScript;

        // 큐에 남은 게 있다면 꺼내 쓰고, 없다면 새로 만들어서 씀 (자동 확장)
        if (_poolQueue.Count > 0)
        {
            uiScript = _poolQueue.Dequeue();
        }
        else
        {
            // 예외 처리: 보스가 10마리 넘게 나와서 풀이 모자랄 경우
            Debug.LogWarning("Boss UI Pool Expanded!");
            // 큐에 넣지 않고 바로 리턴받아서 사용
            GameObject newUiObj = Instantiate(healthUI_Obj, ui_Head);
            uiScript = newUiObj.GetComponent<HealthUI>();
        }

        // 활성화 및 초기화
        uiScript.gameObject.SetActive(true);
        uiScript.Initialize(evt.enemyName, evt.maxHealth);

        // 관리 리스트에 등록
        activeBossUIs.Add(evt.instanceId, uiScript);
    }

    // 3. 체력 변경 (변경 없음)
    private void OnBossHealth(BossHealthEvent evt)
    {
        if (activeBossUIs.TryGetValue(evt.instanceId, out HealthUI targetUi))
        {
            targetUi.UpdateHealth(evt.currentHealth);
        }
    }

    // 4. 사망 -> 사용한 UI를 끄고 큐에 반납(Enqueue)
    private void OnBossDefeat(BossDefeatEvent evt)
    {
        if (activeBossUIs.TryGetValue(evt.instanceId, out HealthUI targetUi))
        {
            // 딕셔너리(활성 목록)에서 제거
            activeBossUIs.Remove(evt.instanceId);

            // UI 비활성화 (화면에서 숨김)
            targetUi.gameObject.SetActive(false);

            // 풀(큐)로 반납
            _poolQueue.Enqueue(targetUi);
        }
    }


}