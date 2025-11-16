// HarvestableZone.cs (최종 수정본)
using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq; // ⭐️ HasCollectableItemsNear를 위해 Linq 추가
using static Utill_Eum;

public class HarvestableZone : BaseCraft
{
    [Header("Zone Type")]
    public ZoneType zoneType;
    public JuiceType Zone_FruitType;

    // 2. 현재 Zone의 상태 (State Pattern)
    private ZoneState currentState;
    public ZoneState CurrentState => currentState;

    [Header("Zone 내부 구성 요소")]
    public List<GameObject> zoneInteractables = new List<GameObject>();

    [Header("데이터 참조 (필요 시)")]
    public float growthTime = 10f; // 예시: 성장 시간
    public EquipmentType equipmentTooltpye; // 예시: 씨앗 심기 도구

    [Header("성장이 끝난 후, 과일이 떨어지기까지의 대기 시간(N초)")]
    public float postGrowthDelay = 1.5f; // 예시: 1.5초

    // 3. 진행 상황 카운터 (상태가 관리)
     public int currentProgress = 0;
    [HideInInspector] public int requiredProgress = 0;


    [Header("워커")]
    [SerializeField] private Transform _workerOriginPos;
    [SerializeField] private Transform _workerFruitBoxPos;
    public Transform WorkerOriginPos => _workerOriginPos;
    public Transform WorkerFruitBoxPos => _workerFruitBoxPos;

    [HideInInspector] public int kickStackAmount = 0;
    [Header("플레이어 씨뿌리기 감지 범위")]
    public float seedingRadius = 2.5f; //플레이어 씨뿌리기 감지 범위

    [Header("과일 상자 관련")]
    [SerializeField] private FruitBox _fruitBox;
    public FruitBox FruitBox => _fruitBox;

    [Header("게이지 위치 수정")]
    public Transform _gaugeTrf;

    // ⭐️ 1. 현재 Zone에 진입한 캐릭터를 저장할 변수
    private Character _playerCharacterInZone;
    public Character PlayerCararcterInZone
    {
        get
        {
            return _playerCharacterInZone;
        }
        set
        {
            _playerCharacterInZone = value;
        }
    }

    private Character _workerCharacterInZone;
    public Character WorkerCharacterInZone
    {
        get => _workerCharacterInZone;
        set { _workerCharacterInZone = value; }
    }

    // 워커가 객체를 대상으로 경로를 돌 때, 그 순서를 정의합니다.
    [SerializeField] private int _pathPriority = 0;
    public int PathPriority => _pathPriority;

    private bool _isSeedingComplete;
    public bool IsSeedingComplete
    {
        get => _isSeedingComplete;
        set
        {
            _isSeedingComplete = value;
        }
    }

    private bool _isGrowingStart = false;
    public bool IsGrowingStart
    {
        get => _isGrowingStart;
        set { _isGrowingStart = value; }
    }

    private bool _isGrowthComplete;  // 성장 완료 플래그 (중복 실행 방지)
    public bool IsGrowthComplete
    {
        get
        {
            return _isGrowthComplete;
        }
        set
        {
            _isGrowthComplete = value;
        }
    }

    private void Update()
    {
        if (_isInitialize == true)
        {
            // 5. 모든 로직을 현재 상태 객체에 위임합니다.
            currentState?.Execute();
        }
    }

    private bool _isInitialize = false;
    public void InitializeZone()
    {
        _isInitialize = true;
        // 6. ZoneType에 따라 첫 번째 상태를 결정하여 시작
        switch (zoneType)
        {
            case ZoneType.Farming:
                ChangeState(new Farming_SeedingState(this));
                break;
            case ZoneType.Lumber:
                ChangeState(new Lumber_SeedingState(this));
                break;
            case ZoneType.Orchard:
                ChangeState(new Orchard_GrowingState(this));
                break;
        }

        CraftManager.Instance.AddCraft(this);
    }

    /// <summary>
    /// Zone의 상태를 다음 단계로 변경하는 핵심 함수
    /// </summary>
    public void ChangeState(ZoneState newState)
    {
        if (currentState == newState)
        {
            return;
        }

        currentState?.Exit();
        currentState = newState;
        currentState.Enter();

        // ⭐️ 2. [수정] 상태가 변경될 때마다 '플레이어'의 도구만 업데이트!
        UpdatePlayerToolForState(newState);
    }


    /// <summary>
    /// ⭐️ 3. [수정] '플레이어'의 도구만 현재 상태에 맞게 설정
    /// (이름 변경: UpdatePlayerAnimationForState -> UpdatePlayerToolForState)
    /// </summary>
    private void UpdatePlayerToolForState(ZoneState state)
    {
        // Zone에 '플레이어'가 없으면 아무것도 하지 않음
        if (_playerCharacterInZone == null) return;

        // ⭐️ '직원' 관련 코드 모두 삭제
        //해당맞는 상태애따라 '플레이어'의 도구를 장착해줌
        if (state is Farming_SeedingState)
        {
            _playerCharacterInZone.EquipTool(EquipmentType.Seed);
        }
        else if (state is Farming_CollectingState) // 청소기 껴야함
        {
            _playerCharacterInZone.EquipTool(EquipmentType.Vaccum);
        }
        // (else if ... 다른 상태 로직)
    }



    public void ReportProgress(Utill_Eum.ZoneStateEvent eventType, GameObject reporter)
    {
        Debug.Log($"AAAAAA reporter's name {reporter.name} {eventType}");
        currentState?.OnProgressReport(eventType, reporter);
    }

    // ⭐️ --- [수정] 캐릭터(플레이어/직원) 진입 로직 ---
    private void OnTriggerEnter(Collider other)
    {
        if (currentState is Orchard_CollectingState && zoneInteractables[0].GetComponent<FruitTree>().KickTrigger.gameObject.activeSelf == true)
        {
            return;
        }

        Character character = other.GetComponent<Character>();
        if (character == null) return; // 캐릭터가 아니면 무시

        // 공통 로직: 현재 Zone 설정
        character.SetCurrentZone(this);

        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            PlayerCarrier carrier = character.GetComponent<PlayerCarrier>();

            if (carrier != null && carrier.IsCarryingBox)
            {
                // 주스를 들고 있다면, 밭에서 일(도구 장착, 상태 진입)을
                // 할 수 없으므로 로직을 여기서 중단합니다.
                return;
            }

            // --- 🙋‍♂️ 플레이어 전용 로직 ---
            _playerCharacterInZone = character;
            if (zoneType == ZoneType.Farming)
            {
                character.Set_Spped(1.5f);
            }
        

            // 1. 플레이어에게만 현재 상태에 맞는 도구를 장착시킴
            UpdatePlayerToolForState(currentState);

            // 2. 상태 객체에게 '플레이어' 진입을 알림
            currentState?.OnPlayerTrigger(character, true);
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Worker"))
        {
            // --- 🤖 직원 전용 로직 ---
            _workerCharacterInZone = character;
            if (zoneType == ZoneType.Farming)
            {
                character.Set_Spped(1.5f);
            }
            // 1. (중요) 직원에게 도구를 강제로 장착시키지 않음!

            // 2. 상태 객체에게 '직원' 진입을 알림 (예: 사운드 재생, 속도 조절 등을 위해)
            currentState?.OnPlayerTrigger(character, true);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (currentState is Orchard_CollectingState == false) return;
        if (zoneInteractables[0].GetComponent<FruitTree>().KickTrigger.gameObject.activeSelf == true) return;

        OnTriggerEnter(other);
    }

    // ⭐️ --- [수정] 캐릭터(플레이어/직원) 이탈 로직 ---
    private void OnTriggerExit(Collider other)
    {
        Character character = other.GetComponent<Character>();
        if (character == null) return; // 캐릭터가 아니면 무시

        // 1. 상태(State) 객체에게 캐릭터 이탈을 *먼저* 알림 (예: 사운드 중지, 속도 복구)
        currentState?.OnPlayerTrigger(character, false);

        // 2. 캐릭터의 도구를 해제 (플레이어/직원 공통)
        character.UnequipTool();

        // 3. 캐릭터의 Zone 정보 초기화
        if (character.CurrentZone == this)
        {
            character.SetCurrentZone(null);
        }

        // 4. Zone에 캐시된 참조를 제거
        if (other.gameObject.layer == LayerMask.NameToLayer("Player") && character == _playerCharacterInZone)
        {
            character.Set_Spped(3f);
            _playerCharacterInZone = null;
        }
        else if (other.gameObject.layer == LayerMask.NameToLayer("Worker") && character == _workerCharacterInZone)
        {
            character.Set_Spped(3f);
            _workerCharacterInZone = null;
        }
    }


    // ⭐️ TaskGauge를 표시하는 함수
    public void ShowGrowthGauge(float duration, Action onComplete)
    {
        var pooledObj = ObjectPool.Instance.GetObjectFromPool(PoolType.ZoneTaskGauge.ToString());
        if (pooledObj != null)
        {
            pooledObj.transform.position = _gaugeTrf.transform.position;
            pooledObj.transform.localScale = Utill_Standard.vector3one * 0.02f;
            if (pooledObj.TryGetComponent(out TaskGauge_Zone gauge))
            {
                pooledObj.SetActive(true);
                // 게이지가 끝나면 자동으로 풀에 반환되도록 설정
                string juicetypestr = Zone_FruitType.ToString();
                gauge.Initialize(juicetypestr, duration,
                    () => {
                        onComplete?.Invoke(); // Farming_GrowingState의 OnSingleTreeGrowthComplete가 여기서 호출됩니다.
                        ObjectPool.Instance.ReturnObjectToPool(gauge.gameObject);
                    });
            }
        }
       
    }

    // ⭐️ --- [추가] Harvester가 호출할 헬퍼 함수 ---
    /// <summary>
    /// 특정 위치 주변에 수집할 아이템이 있는지 확인합니다.
    /// (Farming_CollectingState에서만 작동)
    /// </summary>
    /// <param name="position">확인할 중심 위치 (나무 위치)</param>
    /// <param name="radius">확인할 반경</param>
    /// <returns>수집할 아이템이 있으면 true</returns>
    public bool HasCollectableItemsNear(Vector3 position, float radius)
    {
        // 1. 현재 상태가 '수집' 상태인지 확인
        if (currentState is Farming_CollectingState collectingState)
        {
            // 2. 수집 상태의 실시간 아이템 목록을 가져옴
            List<IInteractable> itemsToCheck;

            // ⭐️ (Farming_CollectingState에서 목록 접근을 lock 처리했는지 확인 필요)
            // ⭐️ (만약 안했다면 여기서 lock(collectingState.DroppedItems)을 걸어야 함)

            // 여기서는 Farming_CollectingState의 DroppedItems 프로퍼티가 
            // 락이 걸린 복사본을 반환한다고 가정하거나,
            // Linq 사용 시 스냅샷을 만듭니다.
            lock (collectingState.DroppedItems)
            {
                itemsToCheck = new List<IInteractable>(collectingState.DroppedItems);
            }

            if (itemsToCheck.Count == 0)
                return false;

            // 3. Linq의 Any를 사용하여 해당 반경 내에 하나라도 있는지 확인
            float radiusSqr = radius * radius; // 제곱근 계산 방지
            return itemsToCheck.Any(item =>
            {
                if (item == null || (item as MonoBehaviour) == null) return false;
                // (거리 계산)
                return Vector3.SqrMagnitude((item as MonoBehaviour).transform.position - position) < radiusSqr;
            });
        }

        // 수집 상태가 아니면 (아이템이 없으므로) false
        return false;
    }


    public Vector3 GetNearestPos(Vector3 originPos)
    {
        float closestDistance = float.MaxValue;
        int count = zoneInteractables.Count;
        Vector3 nearestPos = default;

        switch (zoneType)
        {
            case ZoneType.Farming:

                if (currentState is Farming_SeedingState == true)
                {
                    var state = currentState as Farming_SeedingState;
                    for (int idx = 0; idx < count; idx++)
                    {
                        GameObject point = zoneInteractables[idx];
                        if (state.IsSeeding(point)) continue;

                        float distance = Vector3.Distance(originPos, point.transform.position);
                        if (distance < closestDistance)
                        {
                            closestDistance = distance;
                            nearestPos = zoneInteractables[idx].transform.position;
                        }
                    }
                }
                else if (currentState is Farming_GrowingState == true)
                {
                    //var state = currentState as Farming_GrowingState;
                    return Vector3.zero;
                }

                return nearestPos;
            case ZoneType.Lumber:
                break;
            case ZoneType.Orchard:
                break;
        }

        return default;
    }


    //나무 흔들리는 애니메이션 + 나뭇잎 떨어지기 이펙트
    public void Tree_ShakeAndEffect()
    {
        Tree_shake();
    }

    //나무 흔들리는 애니메이션
    public void Tree_shake()
    {
        foreach (var zone in zoneInteractables)
        {
            FruitTree fruitTree = zone.GetComponent<FruitTree>();

            fruitTree.Anim.Play(Utill_String.Process , 0 , 0f);
            //열매도 흔들거림
            fruitTree.ShakeingFruit();

        }
    }
}