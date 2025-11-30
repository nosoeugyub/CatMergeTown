using ALBUSDEV.Sound;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using static Utill_Eum;

//주스제작대
public class JuiceMaker : BaseCraft
{
    [Header("상태 관리")]
    [SerializeField] private JuiceMakerState currentState = JuiceMakerState.Idle;
    private bool isInputCoolingDown = false;
    Coroutine outputtingVisualsRoutine;

    [Header("과일 투입 설정")]
    [SerializeField] private float fruitLaunchInterval = 0.2f; // 과일 투입 간격
    private float lastLaunchTime = 0f;

    [Header("레시피 설정")]
    [SerializeField] private JuiceData recipe;
    public JuiceData recipeJuiceData
    {
        get { return recipe; }
        set { recipe = value; }
    }

    [Header("과일 스태킹 (입력 버퍼)")]
    [SerializeField] private string FruitBox_JuiceMaker = "FruitBox_JuiceMaker";
    [SerializeField] private Transform fruitBoxStackParent;
    private int maxTotalFruitCapacity = 999;
    [SerializeField] private Vector3 boxOnBoxOffset = new Vector3(0, 0.5f, 0);
    private List<GameObject> inputFruitObjects = new List<GameObject>();

    private int maxTotalJuiceCapacity = 999;
    private List<GameObject> outputJuiceObjects = new List<GameObject>();
    [SerializeField] private List<Transform> juiceStackPositions = new List<Transform>();
    private List<GameObject> visibleJuiceObjects = new List<GameObject>();
    public int totalJuiceCount = 0;

    [Header("상호작용 트리거")]
    [SerializeField] private GameObject depositTriggerObject;
    [SerializeField] private GameObject withdrawTriggerObject;
    [SerializeField] private GameObject upgardeTriggerObject;

    [Header("기타")]
    [SerializeField] private Transform blenderIntakeTransform;
    public JuiceMakerCraftDirector _craftDirector;

    public PoolType PrefabType => recipe.prefabType;
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa RequiredFruit => recipe.requiredFruit;
    public int CompletedJuiceCount => totalJuiceCount;

    [Header("Worker")]
    [SerializeField] private Transform _transportWorkerPosition;
    public Transform TransportWokrerPosition => _transportWorkerPosition;
    [SerializeField] private Transform _displayWorkerPosition;
    public Transform DisplayWokrerPosition => _displayWorkerPosition;

    private List<FruitBox_JuiceMaker> fruitBoxList = new List<FruitBox_JuiceMaker>();
    private CancellationTokenSource _cts;
    public bool IsFruitBufferFull => inputFruitObjects.Count >= maxTotalFruitCapacity;

    public int UpgradeLevel;

    private void Start()
    {
        TriggerCheck();
    }


    /// <summary>
    /// ⭐️ [신규] MissionManager가 "직접" 호출할 함수입니다.
    /// 이 주스 메이커의 레벨을 반환합니다. (이제 -1을 반환할 필요가 없습니다)
    /// </summary>
    public int GetUpgradeLevel(UpgradeItemType upgradetpye)
    {
        if (_Upgradedata == null)
        {
            Debug.LogWarning($"[JuiceMaker] {recipeJuiceData.name}의 _Upgradedata가 null입니다.");
            return 0; // 업그레이드 데이터가 없으면 0
        }

        UpgradeItem temp = _Upgradedata.GetUpgradeItem(upgradetpye);

        if (temp != null)
        {
            return temp.Level; // (예: 35 반환)
        }

        Debug.LogWarning($"[JuiceMaker] {recipeJuiceData.name}에서 {upgradetpye} 아이템을 찾지 못했습니다.");
        return 0; // 해당 업그레이드 아이템이 없으면 0
    }

    public LargeNumber GetCost()
    {
        UpgradeItem temp = _Upgradedata.GetUpgradeItem(UpgradeItemType.ProductPrice);
        return new LargeNumber(temp.CurrentValue);
    }

    private void Update()
    {
        TryConsumeFruitForCrafting();
    }

    // --- [과일 투입: 물리적 상자 LIFO] ---
    public IEnumerator AddFruit(GameObject fruitObject)
    {
        if (inputFruitObjects.Count >= maxTotalFruitCapacity)
        {
            Debug.LogWarning("과일 버퍼가 꽉 찼습니다.");
            yield break;
        }

        FruitBox_JuiceMaker targetBox = fruitBoxList.LastOrDefault();

        if (targetBox == null || targetBox.IsFull)
        {
            GameObject boxObj = ObjectPool.Instance.GetObjectFromPool(FruitBox_JuiceMaker);
            targetBox = boxObj.GetComponent<FruitBox_JuiceMaker>();

            targetBox.transform.SetParent(fruitBoxStackParent, false);
            targetBox.transform.localPosition = boxOnBoxOffset * fruitBoxList.Count;
            targetBox.transform.localRotation = Quaternion.identity;
            targetBox.gameObject.SetActive(true);

            fruitBoxList.Add(targetBox);
        }

        inputFruitObjects.Add(fruitObject);
        targetBox.AddFruit(fruitObject);

        yield return new WaitForSeconds(0.1f);

        TriggerCheck();
    }

    // --- [과일 소모: 일정 간격으로 연속 투입] ---
    private void TryConsumeFruitForCrafting()
    {
        // 일정 시간 간격으로만 과일 투입
        if (!_craftDirector.IsProcessing && inputFruitObjects.Count > 0
            && Time.time >= lastLaunchTime + fruitLaunchInterval)
        {
            if (fruitBoxList.Count == 0)
            {
                Debug.LogError("데이터 불일치: 과일은 있는데 담을 상자가 없습니다. 강제로 초기화합니다.");
                inputFruitObjects.Clear();
                return;
            }

            FruitBox_JuiceMaker lastBox = fruitBoxList.Last();

            // 🆕 애니메이션 진행 중이면 대기
            if (lastBox.HasAnyAnimating)
            {
                return;
            }

            GameObject fruitToConsume = lastBox.PopFruit();

            if (fruitToConsume != null)
            {
                inputFruitObjects.Remove(fruitToConsume);

                if (lastBox.IsEmpty)
                {
                    fruitBoxList.Remove(lastBox);
                    ObjectPool.Instance.ReturnObjectToPool(lastBox.gameObject);
                }

                StartCoroutine(ConsumeFruitRoutine(fruitToConsume));
                lastLaunchTime = Time.time;
            }

            TriggerCheck();
        }
    }

    private IEnumerator ConsumeFruitRoutine(GameObject fruitObject)
    {
        UpdateProcessingState(false);

        Transform target = blenderIntakeTransform;

        if (fruitObject != null)
        {
            fruitObject.transform.SetParent(null, true);
        }
        else
        {
            yield break;
        }

        if (fruitObject == null) yield break;
        _craftDirector.RequestCraft(fruitObject);

        Vector3 startPos = fruitObject.transform.position;
        Vector3 targetPos = target.position;

        float jumpHeight = 1f;
        Vector3 midPoint = (startPos + targetPos) * 0.5f;
        midPoint.y = Mathf.Max(startPos.y, targetPos.y) + jumpHeight;

        Vector3[] path = new Vector3[] { startPos, midPoint, targetPos };

        fruitObject.transform.DOPath(path, 0.5f, PathType.CatmullRom)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                if (fruitObject != null && fruitObject.activeInHierarchy)
                {
                    fruitObject.gameObject.SetActive(false);
                    fruitObject.transform.localPosition = Vector3.zero;
                    fruitObject.transform.localRotation = Quaternion.identity;
                }
            });
    }

    // --- [주스 생성: 단순 리스트] ---
    public void AddJuice()
    {
        totalJuiceCount++;

        if (visibleJuiceObjects.Count < juiceStackPositions.Count)
        {
            GameObject newJuice = ObjectPool.Instance.GetObjectFromPool(recipe.prefabType.ToString());
            newJuice.SetActive(true);

            Transform targetPos = juiceStackPositions[visibleJuiceObjects.Count];

            newJuice.transform.SetParent(targetPos, false);
            newJuice.transform.localPosition = Vector3.zero;
            newJuice.transform.localRotation = Quaternion.identity;

            visibleJuiceObjects.Add(newJuice);

            newJuice.transform.localScale = Vector3.zero;
            newJuice.transform.DOScale(Vector3.one, 0.3f).SetEase(Ease.OutBack);
        }

        if (recipeJuiceData.prefabType == PoolType.StrawberryJuice)
        {
            GameEventManager.NotifyTutorialConditionMet(TutorialCondition.StrawberryJuiceMaker_4, TutorialAction.MakeJuice);
        }
        ReportJuiceMakeMission();
        TriggerCheck();
    }

    // --- [주스 가져가기: LIFO] ---
    public GameObject PopJuice()
    {
        if (totalJuiceCount > 0)
        {
            totalJuiceCount--;
            _craftDirector._gaugeUI.UpdateTotalJuiceCount(new LargeNumber(totalJuiceCount));

            GameObject juiceToPop = null;

            if (visibleJuiceObjects.Count > 0)
            {
                int lastIndex = visibleJuiceObjects.Count - 1;
                juiceToPop = visibleJuiceObjects[lastIndex];
                visibleJuiceObjects.RemoveAt(lastIndex);
            }
            else
            {
                juiceToPop = ObjectPool.Instance.GetObjectFromPool(recipe.prefabType.ToString());
            }

            if (totalJuiceCount > visibleJuiceObjects.Count && visibleJuiceObjects.Count < juiceStackPositions.Count)
            {
                GameObject refillJuice = ObjectPool.Instance.GetObjectFromPool(recipe.prefabType.ToString());
                refillJuice.SetActive(true);
                Transform targetPos = juiceStackPositions[visibleJuiceObjects.Count];
                refillJuice.transform.SetParent(targetPos, false);
                refillJuice.transform.localPosition = Vector3.zero;
                refillJuice.transform.localRotation = Quaternion.identity;
                refillJuice.transform.localScale = Vector3.one;
                visibleJuiceObjects.Add(refillJuice);
            }

            if (juiceToPop != null)
            {
                juiceToPop.transform.SetParent(null, true);
            }

            TriggerCheck();
            return juiceToPop;
        }
        return null;
    }

    private void TriggerCheck()
    {
        depositTriggerObject.SetActive(inputFruitObjects.Count < maxTotalFruitCapacity);
        withdrawTriggerObject.SetActive(totalJuiceCount > 0);
        upgardeTriggerObject.SetActive(true);
    }

    private void ReportJuiceMakeMission()
    {
        missionClearCondition_Target tpye = missionClearCondition_Target.Coconut;
        switch (recipeJuiceData.requiredFruit.prefabType)
        {
            case PoolType.Apple: tpye = missionClearCondition_Target.Apple; break;
            case PoolType.Strawberry: tpye = missionClearCondition_Target.Strawberry; break;
            case PoolType.Blueberry: tpye = missionClearCondition_Target.Blueberry; break;
            case PoolType.Lemon: tpye = missionClearCondition_Target.Lemon; break;
            case PoolType.Coconut: tpye = missionClearCondition_Target.Coconut; break;
        }
        GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.MakeJuice, tpye, 1);
    }

    public void UpdateProcessingState(bool isCrafting)
    {
        if (isCrafting)
        {
            if (currentState == JuiceMakerState.Idle)
            {
                currentState = JuiceMakerState.Processing;
                StartProcessingVisuals();
            }
        }
        else
        {
            if (currentState == JuiceMakerState.Processing)
            {
                StopProcessingVisuals();
                currentState = JuiceMakerState.Idle;
            }
        }
    }

    private void StartProcessingVisuals()
    {
        if (CraftAnimator == null) return;
        if (_cts == null)
        {
            _cts = new();
            _ = SoundManager.Instance.PlaySFXLoop(SFX.SE_Blender, _cts, this.transform);
        }
        if (recipeJuiceData.prefabType == PoolType.CoconutJuice)
            CraftAnimator.Play(Utill_String.CoconutCutter_Cutting);
        else
            CraftAnimator.Play(Utill_String.Blender_On);
    }

    private void StopProcessingVisuals()
    {
        if (CraftAnimator == null) return;
        if (recipeJuiceData.prefabType == PoolType.CoconutJuice)
            CraftAnimator.Play(Utill_String.CoconutCutter_Idle);
        else
            CraftAnimator.Play(Utill_String.Blender_Idle);

        if (_cts != null)
        {
            _cts.Cancel();
            _cts = null;
        }
    }

    public void StartJuiceOutputting()
    {
        if (outputtingVisualsRoutine == null)
        {
            outputtingVisualsRoutine = StartCoroutine(OutputtingVisualsRoutine());
        }
    }

    private IEnumerator OutputtingVisualsRoutine()
    {
        if (Time.time < lastLaunchTime + fruitLaunchInterval)
        {
            yield return new WaitForSeconds(0.2f);
        }
        if (_craftDirector.IsProcessing)
        {
            StartProcessingVisuals();
        }
        outputtingVisualsRoutine = null;
    }
 
}