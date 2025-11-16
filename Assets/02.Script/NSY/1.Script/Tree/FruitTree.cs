/* FruitTree.cs - DropFruits 포함 전체 코드 */
using ALBUSDEV.Sound;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Serialization;
using UnityEngine;
using static Utill_Eum;

[RequireComponent(typeof(Animator))]
public class FruitTree : MonoBehaviour, IInteractable , IZoneInteractable
{
    public ProgressAction KickTrigger;//발차기 트리거
    public ProgressAction WateringTrigger; // 물주기 트리거

    public GameObject TreeObj;
    private Sequence growthSequence; // ⭐️ 추가: 2단계 성장 애니메이션 시퀀스
    private int initialHarvestCount; // ⭐️ Start()에서 초기화되어야 함

    // 💡 변경: 나무가 완전히 고갈되어 재생이 필요할 때 호출될 이벤트. 
    // 자신(FruitTree)의 GameObject를 인수로 전달합니다.
    public event System.Action<FruitTree> OnTreeDepleted; // delegate

    // 이 나무를 관리하는 HarvestableZone 참조 (Awake 또는 Start 시점에 설정 필요)
    public HarvestableZone parentZone;

    [Header("연출을위한 애니메이션")]
    public Animator Anim;


    [Header("성장 관련 설정")]
    [SerializeField] private Vector3 initialScale = new Vector3(0.4f, 0.4f, 0.4f); // 씨앗이 심어졌을 때의 초기 크기
    [SerializeField] private Vector3 fullGrownScale = Vector3.one; // 다 자랐을 때의 크기

    [Header("데이터 설정")]
    public TreeType treetype;
    [SerializeField] private FruitTreeData treeData; // Inspector에서 연결할 나무 데이터
    [SerializeField] private Transform fruitDropPoint; // 과일이 떨어질 위치

    // --- Private 상태 변수들 ---
    private IHarvestingStrategy harvestingStrategy; // 나무의 실제 수확 로직
    private bool isHarvestable = true;

    private int currentHarvestCount; // 💡 현재 수확 횟수 (나무에 달린 과일 수)

    // 외부에서 이 나무의 데이터를 읽을 수 있도록 public 프로퍼티를 열어줍니다.
    public FruitTreeData Data => treeData;

    public List<GameObject> attachedFruits = new List<GameObject>(); //나무에 달려있는 열매
    public List<GameObject> GetAttachedFruits() => attachedFruits;
    public Transform GetFruitDropPoint() => fruitDropPoint;


    //=========================================================
    // Worker 기능 추가(이후 컴포넌트화할 예정)
    //=========================================================
    // 이 객체의 상호작용 우선순위를 정의합니다.
    // 워커가 객체를 대상으로 경로를 돌 때, 그 순서를 정의합니다.
    [Header("Worker")]
    [SerializeField] private int _pathPriority = 0;
    public int PathPriority => _pathPriority;

    [SerializeField] private Transform _pathPoint;
    public Transform PathPoint => _pathPoint;

    // PlayerController가 호출하는 핵심 메소드입니다.
    public InteractionAction GetAction()
    {
        if (IsHarvestable())
        {
            return new HarvestAction(this); // -> PlayerController에서 무시될 임시 Action
        }
        else
        {
            // 💡 수확할 수 없을 때는 null을 반환합니다. (PlayerController의 중단 로직에 사용됨)
            return null;
        }
    }


    //=========================================================
    // IInteractable 인터페이스 구현
    //=========================================================

    public int Priority => 3;


    //=========================================================

    private void Awake()
    {
        Anim = GetComponent<Animator>();
        KickTrigger?.gameObject.SetActive(false);
        WateringTrigger?.gameObject.SetActive(false);
    }

    private void Start()
    {
        initialHarvestCount = attachedFruits.Count; // ⭐️ 수정: 꼭 이 변수에 초기 과일 수를 저장해주세요.
        currentHarvestCount = initialHarvestCount;
    }

    // HarvestAction이 호출하는 공개 함수입니다.
    public IEnumerator HarvestRoutine(GameObject actor)
    {
        // 1. 수확 가능 검사 및 종료 신호
        if (currentHarvestCount <= 0)
        {
            StopHarvesting(); // HarvestAction 루프 종료 신호 발생
            yield break;
        }

        // 2. 수확 횟수 1 감소
       

        // 3. 실제 재배 연출과 로직을 Strategy에게 위임합니다.
      //  yield return harvestingStrategy.Harvest(this, actor);

        // 4. 마지막 수확이었다면 재성장 로직 시작
        if (currentHarvestCount <= 0)
        {
            isHarvestable = false; // 수확 불가능 상태로 전환
            OnTreeDepleted?.Invoke(this);
            StopHarvesting(); // HarvestAction 루프 종료 신호 발생
        }
    }
    [Header("재성장")]
    // 💡 재성장 로직 
    public bool isRegrowing;
    public void StartRegrowthByZone(float regrowthTime)
    {
        // 💡 [2] 이미 재성장 중이면 아무것도 하지 않고 리턴
        if (isRegrowing) return;


        // 1. 나무의 현재 상태를 즉시 고갈 상태로 만듭니다 (Awake에서 호출될 때 필요).
        ImmediatelyDeplete();

        // 2. 나무의 재성장 코루틴이 Zone의 재생성 로직을 따르도록 시작합니다.
       StartCoroutine(RegrowthRoutine(regrowthTime));
    }
    // 💡 변경된 재성장 루틴
    private IEnumerator RegrowthRoutine(float regrowthTime)
    {
        // 💡 [3] 코루틴 시작 시 플래그를 true로 설정하여 잠금
        isRegrowing = true;

        // 1. 나무를 즉시 고갈 상태로 만듭니다. (과일 숨기기)
        ImmediatelyDeplete();

        // 2. TaskGauge 로직 (이전 코드와 동일, ObjectPool 버전에 맞게 사용)
        var pooledObj = ObjectPool.Instance.GetObjectFromPool(PoolType.TaskGauge.ToString());
        if (pooledObj.TryGetComponent(out TaskGauge gauge) == false)
        {
            Debug.LogError("TaskGauge is null");
            isRegrowing = false; // 오류 발생 시 잠금 해제
            yield break;
        }
        pooledObj.SetActive(true);

        // 3. 재성장 완료 후 상태 복구
        yield return gauge.Initialize(regrowthTime,
            () =>
            {
                ObjectPool.Instance.ReturnObjectToPool(gauge.gameObject);
                foreach (GameObject fruit in attachedFruits)
                {
                    if (fruit == null) continue;
                    fruit.SetActive(true);
                    ItemPickup itemPickup = fruit.GetComponent<ItemPickup>();
                    if (itemPickup != null) { itemPickup.enabled = false; }
                }
                currentHarvestCount = attachedFruits.Count;
                isHarvestable = true;
                isBeingCut = false;
                if (treeSequence != null) { treeSequence.Kill(); treeSequence = null; }

                // 💡 [4] 모든 복구가 끝나면 플래그를 false로 설정하여 잠금 해제
                isRegrowing = false;
            }, this.transform, 5.5f);
    }

    // HarvestingStrategy가 호출하는 공개 함수입니다. (원래 내용 그대로 유지)
    [Header("과일 드랍 연출 설정")]
    [Tooltip("과일이 생성될 높이")]
    [SerializeField] private float dropHeight = 2.5f;
    [Tooltip("과일이 흩어질 최대 반경")]
    [SerializeField] private float dropRadius = 1.2f;
    [Tooltip("과일이 '후두둑' 떨어질 때의 시간 간격")]
    public float dropInterval = 0.1f;
    [Tooltip("과일이 떨어진 후, 주울 수 있게 되기까지의 기본 시간")]
    [SerializeField] private float pickupDelay = 0.8f;

    [Header("구르기 연출 추가 설정")]
    [Tooltip("착지 후 길게 구를 확률 (0.0 ~ 1.0)")]
    [Range(0, 1)]
    [SerializeField] private float longRollChance = 0.4f; // 40% 확률로 길게 구름
    [Tooltip("길게 구를 때의 지속 시간(초)")]
    [SerializeField] private float longRollDuration = 1.0f;
    [Tooltip("구르는 최대 거리")]
    [SerializeField] private float rollDistance = 0.5f;

    public void DropFruits()
    {
        return;
    }

    public bool Interact(GameObject actor)
    {
        return false;
    }

    public void StopHarvesting()
    {
        // 이 이벤트를 호출하여 HarvestAction에서 구독된 메서드를 실행합니다.
       
    }
    private bool IsHarvestable()
    {
        return currentHarvestCount > 0;
    }

    public void ImmediatelyDeplete()
    {
        isHarvestable = false;
        currentHarvestCount = 0; // 수확 횟수를 0으로 설정

        // 나무에 달려있는 모든 과일 오브젝트를 비활성화합니다.
        foreach (GameObject fruit in attachedFruits)
        {
            if (fruit != null)
            {
                fruit.SetActive(false);
            }
        }

        foreach (GameObject fruit in _generatedFruits)
        {
            ObjectPool.Instance.ReturnObjectToPool(fruit);
        }
        Debug.Log($"{gameObject.name}이(가) 즉시 고갈 상태로 초기화되었습니다.");
    }

    private List<GameObject> _generatedFruits = new();

    public void GenerateFruit(string key)
    {
        _generatedFruits.Clear();

        int count = attachedFruits.Count;
        for(int i = 0; i<count; i++)
        {
            var fruit = ObjectPool.Instance.GetObjectFromPool(key);
            _generatedFruits.Add(fruit);

            //과일을 생성할 때, 자신의 부모 Zone을 "출신지"로 각인시킵니다.
            ItemPickup itemPickUp = fruit.GetComponent<ItemPickup>();
            if (itemPickUp != null)
            {
                itemPickUp.OriginZone = this.parentZone;
            }

            fruit.layer = LayerMask.NameToLayer("Default");

            Rigidbody rigidbody = fruit.GetComponent<Rigidbody>();
            Collider collider = fruit.GetComponent<Collider>();

            rigidbody.isKinematic = true;
            collider.enabled = true;
            collider.isTrigger = false;
            itemPickUp.SetPickable(false);

            fruit.transform.SetParent(attachedFruits[i].transform);
            fruit.transform.SetLocalPositionAndRotation(Utill_Standard.vector3zero, Quaternion.identity);
            fruit.transform.localScale = Utill_Standard.vector3one;
            //fruit.transform.position += UnityEngine.Random.insideUnitSphere * 0.05f;
            //fruit.transform.rotation = UnityEngine.Random.rotation;
            fruit.SetActive(true);
        }
    }


    /// <summary>
    /// 💡 예초기(Cutter)에 의해 수확될 때의 전용 연출 및 로직
    /// </summary>
    Sequence treeSequence;
    public bool isBeingCut;
    public void BeCutByCutter()
    {

        if (isBeingCut || !isHarvestable) return;
        isBeingCut = true;

        int dropCount = this.currentHarvestCount;
        if (dropCount <= 0)
        {
            isBeingCut = false;
            return;
        }

        float shakeDuration = 1.0f;
        float shakeStrength = 15.0f;
        int vibrato = 10;

        treeSequence = DOTween.Sequence();
        treeSequence.Append(transform.DOShakeRotation(shakeDuration, new Vector3(0, 0, shakeStrength), vibrato, 90, false, ShakeRandomnessMode.Harmonic));

        treeSequence.OnComplete(() =>
        {
            // 1. 나무의 상태를 '고갈'로 바꿉니다. (과일 숨기기)
            ImmediatelyDeplete();

            // 2. 부모 Zone에게 "저 고갈됐어요!" 라고 이벤트를 보냅니다.
            OnTreeDepleted?.Invoke(this);

            // 3. 과일 분출 애니메이션을 시작합니다.
            SprayFruits(dropCount);

            // 4. 시퀀스 변수를 정리합니다.
            treeSequence = null;
        });

    }

    /// <summary>
    /// 💡 과일을 Y축 점프로 분출시키는 로직
    /// </summary>
    private List<IInteractable> SprayFruits(int dropCount)
    {
        // ⭐️ 반환할 아이템 목록 생성
        List<IInteractable> spawnedItems = new List<IInteractable>();

        PoolType poolKey = treeData.fruitToDrop.prefabType;
        int count = _generatedFruits.Count;
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Fruit_Drop, this.transform.position);

        for (int i = 0; i <  count; i++)
        {
            int index = i;
            var fruit = _generatedFruits[index];
            var rigidbody = fruit.GetComponent<Rigidbody>();
            var collider = fruit.GetComponent<Collider>();
            var itemPickUp = fruit.GetComponent<ItemPickup>();

            if (itemPickUp != null)
            {
                spawnedItems.Add(itemPickUp);
            }

            _generatedFruits[i].transform.SetParent(null);
            // _generatedFruits[i].transform.localScale = Utill_Standard.vector3one;

            rigidbody.useGravity = true;
            rigidbody.isKinematic = false;
            collider.isTrigger = false;
            itemPickUp.SetPickable(false);

            Vector3 randomForce = new Vector3(UnityEngine.Random.Range(-1.5f, 1.5f), 0f, UnityEngine.Random.Range(-1.5f, 1.5f));
            rigidbody.AddForce(randomForce, ForceMode.Impulse);

            DOVirtual.DelayedCall(UnityEngine.Random.Range(2f, 3f), () => 
            {
                rigidbody.useGravity = true;
                rigidbody.isKinematic = true;
                collider.isTrigger = true;
                itemPickUp.SetPickable(true);
                itemPickUp.EnableInteraction(null);
                fruit.layer = LayerMask.NameToLayer("OnlyWorkable");
                fruit.gameObject.SetActive(true);
            });
        }

        return spawnedItems;
    }

    private bool isZoneManaged = false; // Zone이 재생을 관리하는지 여부
    [Header("나무자라는시간/과일 자라는시간")]
    public float TreeGrowTime;
    public float FruitGrowTime;

    public void SetParentZone(HarvestableZone zone)
    {
        parentZone = zone;
        isZoneManaged = (zone != null);
    }

    /// <summary>
    /// Zone의 상태 변경 신호를 받아 나무의 상태를 직접 변경하는 함수 (Enum 사용)
    /// </summary>
    public void OnZoneStateChanged(ZoneStateEvent stateEvent, Action onComplete = null)
    {
        // 기존 growthSequence를 킬(Kill)하는 로직 추가
        if (growthSequence != null && growthSequence.IsActive())
        {
            growthSequence.Kill();
        }

        switch (stateEvent)
        {
            case ZoneStateEvent.SeedingEnter:
                _generatedFruits.Clear();
                parentZone.IsSeedingComplete = false;
                gameObject.SetActive(false);
                TreeObj.SetActive(false);
                ResetTreeData();
                break;

            case ZoneStateEvent.SeedingProgress:
                parentZone.IsSeedingComplete = false;
                gameObject.SetActive(true);
                gameObject.transform.localScale = Utill_Standard.vector3one;

                TreeObj.SetActive(true);
                TreeObj.transform.localScale = Utill_Standard.vector3zero;
                //씨뿌리기 새싹도 연출로나오게
                TreeObj.transform.DOScale(initialScale, 0.3f).OnComplete(() =>
                {
                    // DOScale 애니메이션이 완료된 후에 이 로직이 실행됩니다.
                    parentZone.currentProgress++;

                });
                isHarvestable = false;
                foreach (var fruit in attachedFruits) fruit.SetActive(false);

                break;

            case ZoneStateEvent.GrowingStart:
                if (parentZone == null) return;
                parentZone.IsSeedingComplete = true;
                parentZone.IsGrowingStart = true;
                growthSequence = DOTween.Sequence();

                // 3단계: 10초 동안 최종 크기(1)까지 성장
                growthSequence.Append(
                    TreeObj.transform.DOScale(fullGrownScale, TreeGrowTime)
                          .SetEase(Ease.OutSine)
                );

                // 4단계: 나무 성장이 모두 끝나면, 이어서 과일 성장 시작
                growthSequence.AppendCallback(() =>
                {
                    PoolType poolKey = treeData.fruitToDrop.prefabType;
                    GenerateFruit(poolKey.ToString());

                    Debug.Log($"{name} 3단계: 과일 성장 시작");
                    StartFruitGrowth(FruitGrowTime);
                });

                // TaskGauge는 전체 나무 성장 시간만큼만 표시
                float totalTreeGrowthTime = FruitGrowTime + TreeGrowTime;
                parentZone.ShowGrowthGauge(totalTreeGrowthTime, onComplete);
                break;

            case ZoneStateEvent.Disable:
                parentZone.IsGrowingStart = false;
                gameObject.SetActive(false);
                break;
            case ZoneStateEvent.Watering: //코코넛 나무에 물줘야할떄
                _generatedFruits.Clear();
                foreach (var fruit in attachedFruits) fruit.SetActive(false);

                break;
            case ZoneStateEvent.None:
                break;
            case ZoneStateEvent.Seeding:
                break;
            case ZoneStateEvent.Collectiong:
                break;
            case ZoneStateEvent.CoconutGrowing:
                if (parentZone == null) return;
                growthSequence = DOTween.Sequence();

                growthSequence.AppendCallback(() =>
                {
                    PoolType poolKey = treeData.fruitToDrop.prefabType;
                    GenerateFruit(poolKey.ToString());
                    StartFruitGrowth(FruitGrowTime);
                    
                });
                float coconutactiontime = FruitGrowTime;
                parentZone.ShowGrowthGauge(coconutactiontime, onComplete);

                
                break;
        }
    }

    // Unity가 셰이더 속성 이름을 내부적으로 사용하는 정수 ID로 변환합니다.
    private static readonly int BaseMapID = Shader.PropertyToID("_BaseMap");
    private void StartFruitGrowth(float duration)
    {
        const string texturePropertyName = "_BaseMap";

        foreach (GameObject fruit in attachedFruits)
        {
            if (fruit == null) continue;
            // 2. "model" 오브젝트가 존재하고, Renderer 컴포넌트를 가지고 있는지 확인합니다.
            Transform modelTransform = fruit.GetComponentInChildren<FruitModel>().transform;
            ItemHolder holder = fruit.GetComponentInChildren<ItemHolder>();

            Renderer modelRenderer = null;
            if (modelTransform != null)
            {
                modelRenderer = modelTransform.GetComponent<Renderer>();
            }

            // 1. 과일 활성화 및 크기 애니메이션
            fruit.SetActive(true);
            fruit.transform.localScale = Vector3.zero;
            fruit.transform.DOScale(Vector3.one , duration).SetEase(Ease.OutBack);



            switch (holder.itemData.prefabType)
            {
                case PoolType.Strawberry:
                    // 2. 텍스처 오프셋 초기 설정
                    modelRenderer.material.SetTextureOffset(texturePropertyName, new Vector2(0f, 0f));
                    // 3. 텍스처 오프셋 애니메이션
                    modelRenderer.material.DOOffset(
                        endValue: new Vector2(0f, -0.56f),
                        propertyID: BaseMapID,
                        duration: duration
                    );
                    break;
                case PoolType.Blueberry:
                    // 2. 텍스처 오프셋 초기 설정
                    modelRenderer.material.SetTextureOffset(texturePropertyName, new Vector2(0f, 0f));
                    // 3. 텍스처 오프셋 애니메이션
                    modelRenderer.material.DOOffset(
                        endValue: new Vector2(0f, -0.9f),
                        propertyID: BaseMapID,
                        duration: duration
                    );
                    break;
                case PoolType.Apple:
                    // 2. 텍스처 오프셋 초기 설정
                    modelRenderer.material.SetTextureOffset(texturePropertyName, new Vector2(0f, 0f));
                    // 3. 텍스처 오프셋 애니메이션
                    modelRenderer.material.DOOffset(
                        endValue: new Vector2(0f, -0.65f),
                        propertyID: BaseMapID,
                        duration: duration
                    );
                    break;
                case PoolType.Lemon:
                    // 2. 텍스처 오프셋 초기 설정
                    modelRenderer.material.SetTextureOffset(texturePropertyName, new Vector2(0f, 0f));
                    // 3. 텍스처 오프셋 애니메이션
                    modelRenderer.material.DOOffset(
                        endValue: new Vector2(0f, -0.65f),
                        propertyID: BaseMapID,
                        duration: duration
                    );
                    break;
                default:
                    break;
            }


    
        }
    }

    // 3. DropFruitsAndDisable이 List<IInteractable>을 반환하도록 수정
    public List<IInteractable> DropFruitsAndDisable()
    {
        if (!gameObject.activeInHierarchy) return new List<IInteractable>(); // 이미 비활성화되었으면 빈 리스트 반환

        Debug.Log($"{name}이(가) 과일을 드랍하고 사라집니다.");

        // 1. SprayFruits가 반환하는 리스트를 받음
        List<IInteractable> droppedItems = SprayFruits(initialHarvestCount);

        // 2. 나무 오브젝트(자신)를 비활성화합니다.
        gameObject.SetActive(false);

        // 3. 다음 사이클을 위해 나무 상태를 리셋합니다.
        ResetTreeData();

        // 4. ⭐️ 리스트 반환
        return droppedItems;
    }

    //코코넛 나무에서 떨어질때 드랍 함수
    // 4. CoconutDrop이 List<IInteractable>을 반환하도록 수정
    public List<IInteractable> CoconutDrop()
    {
        // 1. FruitDrop이 반환하는 리스트를 받음
        List<IInteractable> droppedItems = FruitDrop();

        // 2. 다음 사이클을 위해 나무 상태를 리셋합니다.
        ResetTreeData();

        // 3. ⭐️ 리스트 반환
        return droppedItems;
    }

    // ⭐️ 추가: 나무의 '데이터'만 리셋하는 함수 (비주얼 제외)
    private void ResetTreeData()
    {
        if (growthSequence != null) growthSequence.Kill();
        growthSequence = null;

       // transform.localScale = initialScale; // 스케일도 초기화
        currentHarvestCount = initialHarvestCount;
        isHarvestable = false; // 씨앗 상태이므로 수확 불가능
        isBeingCut = false;

        // (기존 ResetTreeState에 있던 과일 활성화 로직은 여기서 제거됨)
    }

    public List<IInteractable> FruitDrop()
    {
        List<IInteractable> spawnedItems = new List<IInteractable>();
        int count = _generatedFruits.Count;
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Fruit_Drop, this.transform.position);

        for (int i = 0; i < count; i++)
        {
            int index = i;
            var fruit = _generatedFruits[index];
            var rigidbody = fruit.GetComponent<Rigidbody>();
            var collider = fruit.GetComponent<Collider>();
            var itemPickup = fruit.GetComponent<ItemPickup>();

            if (itemPickup != null)
            {
                spawnedItems.Add(itemPickup);
            }

            if (_generatedFruits[i] == null)
            {
                continue;
            }

            _generatedFruits[i].transform.SetParent(null);
           // _generatedFruits[i].transform.localScale = Utill_Standard.vector3one;

            rigidbody.useGravity = true;
            rigidbody.isKinematic = false;
            collider.isTrigger = false;
            itemPickup.SetPickable(false);

            Vector3 randomForce = new Vector3(UnityEngine.Random.Range(-2f, 2f), 0f, UnityEngine.Random.Range(-2f, 2f));
            rigidbody.AddForce(randomForce, ForceMode.Impulse);

            DOVirtual.DelayedCall(UnityEngine.Random.Range(3f, 4f), () =>
            {
                rigidbody.useGravity = true;
                rigidbody.isKinematic = true;
                collider.isTrigger = true;
                itemPickup.SetPickable(true);
                itemPickup.EnableInteraction(null);
                fruit.layer = LayerMask.NameToLayer("OnlyWorkable");
                fruit.gameObject.SetActive(true);
            });
        }
        
    return spawnedItems;
    }

    //애니메이션 이벤트
    //낫뭇잎 이펙트
    public void Tree_leafEffect()
    {
        GameObject effect = ObjectPool.Instance.GetObjectFromPool(Utill_String.FX_Leaves);
        effect.transform.position = gameObject.transform.position;
        effect.transform.localScale = Utill_Standard.vector3one;
        effect.gameObject.SetActive(true);

    }

    //나무열매 흔드는 연출
    internal void ShakeingFruit()
    {
        if (attachedFruits == null || attachedFruits.Count == 0)
            return;

        foreach (var fruit in attachedFruits)
        {
            if (fruit == null) continue;

            Transform fruitTransform = fruit.transform;

            // 기본 회전값 저장
            Quaternion originalRot = fruitTransform.localRotation;

            // 랜덤 회전 세기 (과일마다 약간씩 다르게)
            float randomShake = UnityEngine.Random.Range(5f, 12f); // 각도 범위
            float duration = UnityEngine.Random.Range(0.4f, 0.7f); // 흔들림 시간

            // 이미 트윈 중이라면 중복 방지
            fruitTransform.DOKill();

            // 흔들림 시퀀스 구성
            Sequence shakeSeq = DOTween.Sequence();

            // 1) 오른쪽으로 기울였다가
            shakeSeq.Append(fruitTransform.DOLocalRotate(
                new Vector3(0, 0, randomShake),
                duration * 0.5f
            ).SetEase(Ease.InOutSine));

            // 2) 반대쪽으로 기울였다가
            shakeSeq.Append(fruitTransform.DOLocalRotate(
                new Vector3(0, 0, -randomShake),
                duration
            ).SetEase(Ease.InOutSine));

            // 3) 원래 회전으로 복귀
            shakeSeq.Append(fruitTransform.DOLocalRotateQuaternion(
                originalRot,
                duration * 0.5f
            ).SetEase(Ease.InOutSine));

            // 과일마다 살짝 시간차를 줘서 더 자연스럽게
            shakeSeq.SetDelay(UnityEngine.Random.Range(0f, 0.2f));
        }
    }
}