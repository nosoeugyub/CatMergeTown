using ALBUSDEV.Sound;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class PlayerCarrier : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private Transform _itemTrf;
    public Transform CarrierTr;

    public Transform ItemTrf => _itemTrf;
    [SerializeField] private int _maxItemCount = 9999;
    [SerializeField] private ItemCountUI _itemCountUI;
    [SerializeField] private bool _isWorker;

    private int _currentItemCount;
    private Action<int, int> OnItemCountChanged;
    private float carrerHigt;

    // public bool IsAvailableCarry => _currentItemCount < _maxItemCount; // 아래 로직과 동일하지만 안전성을 위해 직접 비교
    public bool IsAvailableCarry => CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount().Value < _maxItemCount;
    public int CurrentItemCount => _currentItemCount;
    public int MaxItemCount => _maxItemCount;

    public bool IsCarryingBox => _juiceStack.Count > 0;
    private List<ItemHolder> _juiceStack = new List<ItemHolder>();

    // [최적화] 사용하지 않는 구조체 제거 (ItemEntry)

    private void Awake()
    {
        InitializeInventory();

        if (gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            GameEventManager.CharacterCanStackObj_Event += CheckPickupItem;
        }

        if (_itemCountUI != null)
        {
            OnItemCountChanged = _itemCountUI.OnValueChanged;
            UpdateItemCount();
        }
    }

    private void OnEnable()
    {
        if (gameObject.layer == LayerMask.NameToLayer("Player") && CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged += OnAnyCurrencyChanged;
        }
    }

    private void OnDisable()
    {
        if (gameObject.layer == LayerMask.NameToLayer("Player") && CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged -= OnAnyCurrencyChanged;
        }
    }

    private void OnAnyCurrencyChanged(CurrencyType type, LargeNumber amount)
    {
        if (type == CurrencyType.Money) return;
        UpdateItemCount();
    }

    private bool CheckPickupItem() => IsAvailableCarry;

    private void InitializeInventory()
    {
        _currentItemCount = 0;
        carrerHigt = 0;
    }

    // [공통 기능 분리] 아이템 획득 전 유효성 검사 및 초기화
    private bool TryPrepareItemForPickup(GameObject itemObject, Sequence sequence, out ItemHolder itemHolder, out itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        itemHolder = null;
        itemData = null;

        // 재화 용량 체크
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        _currentItemCount = Mathf.Clamp((int)number.Value, 0, _maxItemCount);

        if (_currentItemCount >= _maxItemCount) return false;

        // 애니메이션 초기화
        if (itemObject.TryGetComponent(out FruitAnimationHandler animHandler))
        {
            if (animHandler.CurrentSequence != null && animHandler.CurrentSequence.IsActive())
                animHandler.CurrentSequence.Kill();
            animHandler.CurrentSequence = null;
        }

        itemHolder = itemObject.GetComponent<ItemHolder>();
        if (!ValidateItemHolder(itemHolder)) return false;

        itemData = itemHolder.itemData;
        CleanupExistingAnimations(itemObject, sequence);
        HandlePickup(itemObject); // 사운드/이펙트

        return true;
    }

    public IEnumerator AddItem(GameObject itemObject, Sequence sequence = null)
    {
        if (!TryPrepareItemForPickup(itemObject, sequence, out ItemHolder itemHolder, out itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData))
            yield break;

        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, transform.position);

        // [최적화] 트윈 충돌 방지를 위해 Kill 호출
        itemObject.transform.DOKill();

        if (itemData is JuiceData)
        {
            _juiceStack.Add(itemHolder);
            itemObject.SetActive(true);
            itemObject.transform.SetParent(CarrierTr, true);
            itemObject.transform.localScale = Utill_Standard.vector3one;
            itemObject.transform.localRotation = Quaternion.identity;

            float itemHeight = GetItemLocalHeight(itemObject);
            Vector3 targetLocalPos = Vector3.up * carrerHigt;
            carrerHigt += itemHeight;

            // 튜토리얼 체크
            if (itemData.prefabType == PoolType.StrawberryJuice)
            {
                GameEventManager.NotifyTutorialConditionMet(TutorialCondition.StrawberryJuiceMaker_5, TutorialAction.JuicePickup);
            }

            // 점프 애니메이션
            itemObject.transform
                .DOLocalJump(targetLocalPos, 1, 1, 0.5f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    // 애니메이션 중 가득 찼는지 다시 확인
                    if (IsAvailableCarry)
                    {
                        UpdateGamePlayData(itemData);
                        ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);
                    }
                });
        }
        else
        {
            itemObject.transform.SetParent(_itemTrf, true);
            Vector3 originalScale = itemObject.transform.localScale;

            // [최적화] Utill_Tween 내부 구현에 의존하지 않고 직접 제어하거나 유지
            yield return Utill_Tween.AnimateLocalJump(itemObject, Vector3.zero, onComplete: () =>
            {
                OnItemAnimationComplete(itemObject, itemData, originalScale, sequence);
                ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);
            });
        }
    }

    public IEnumerator AddItem(GameObject itemObject, Transform targetTransform, Sequence sequence = null)
    {
        if (!TryPrepareItemForPickup(itemObject, sequence, out ItemHolder itemHolder, out itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData))
            yield break;

        SFX sfx = UnityEngine.Random.Range(1, 3) == 1 ? SFX.SE_Fruit_PickUp_02 : SFX.SE_Fruit_PickUp_01;
        _ = SoundManager.Instance.PlaySFXOneShot(sfx, transform.position);

        Vector3 originalScale = itemObject.transform.localScale;

        // [최적화] 부모 해제 및 기존 트윈 제거
        itemObject.transform.SetParent(null, true);
        itemObject.transform.DOKill();

        Sequence suckInSequence = DOTween.Sequence();
        suckInSequence.Append(itemObject.transform.DOMove(targetTransform.position, 0.2f).SetEase(Ease.InExpo));
        suckInSequence.Join(itemObject.transform.DOScale(Vector3.zero, 0.3f).SetEase(Ease.InSine));

        yield return suckInSequence.WaitForCompletion();

        itemObject.transform.SetParent(_itemTrf, true);
        ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);

        // 재화 동기화
        UpdateItemCount();

        if (IsAvailableCarry)
        {
            OnItemAnimationComplete(itemObject, itemData, originalScale, sequence);
        }
        UpdateItemCount(); // UI 갱신

        // 미션/튜토리얼 체크 로직
        ProcessMissionAndTutorial(itemData);
    }

    // [로직 분리] AddItem 내부의 거대한 switch문을 분리하여 가독성 확보
    private void ProcessMissionAndTutorial(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        missionClearCondition_Target type = missionClearCondition_Target.Coconut;
        switch (itemData.prefabType)
        {
            case PoolType.Apple: type = missionClearCondition_Target.Apple; break;
            case PoolType.Strawberry:
                type = missionClearCondition_Target.Strawberry;

                int strawberryJuiceCount = (int)CurrencyManager.Instance.GetCurrencyData(CurrencyType.Strawberry).Amount.Value;
                int goal = TutorialManager.Instance.HARVEST_TUTORIAL_GOAL;

                GameEventManager.NotifySeedProgressUpdated(strawberryJuiceCount, goal);

                if (strawberryJuiceCount >= goal)
                {
                    Debug.Log("⭐️ 12개 딸기 주스 줍기 튜토리얼 완료!");
                    GameEventManager.NotifyTutorialConditionMet(TutorialCondition.Strawberry_3, TutorialAction.Harvest);
                }
                break;
            case PoolType.Blueberry: type = missionClearCondition_Target.Blueberry; break;
            case PoolType.Lemon: type = missionClearCondition_Target.Lemon; break;
            case PoolType.Coconut: type = missionClearCondition_Target.Coconut; break;
        }
        GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.Harvest, type, 1);
    }

    private void ReportToCurrentZone(ZoneStateEvent eventType, GameObject reporter)
    {
        Character ownerCharacter = GetComponent<Character>();
        if (ownerCharacter == null) return;

        ItemPickup pickup = reporter.GetComponent<ItemPickup>();
        if (pickup != null && pickup.OriginZone != null)
        {
            pickup.OriginZone.ReportProgress(eventType, reporter);
        }
        else if (ownerCharacter.CurrentZone != null)
        {
            ownerCharacter.CurrentZone.ReportProgress(eventType, reporter);
        }
    }

    private bool ValidateItemHolder(ItemHolder itemHolder)
    {
        if (itemHolder == null || itemHolder.itemData == null)
        {
            Debug.LogWarning("PlayerCarrier: Invalid ItemHolder or ItemData.");
            return false;
        }
        return true;
    }

    private ItemCategory DetermineCategory(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (itemData.categories != ItemCategory.None) return itemData.categories;

        switch (itemData.prefabType)
        {
            case PoolType.Apple:
            case PoolType.Strawberry:
                return ItemCategory.RawMaterial;
            default:
                return ItemCategory.None;
        }
    }

    private void CleanupExistingAnimations(GameObject itemObject, Sequence sequence)
    {
        if (itemObject.TryGetComponent(out FruitAnimationHandler animHandler))
        {
            if (animHandler.CurrentSequence != null && animHandler.CurrentSequence.IsActive())
                animHandler.CurrentSequence.Kill();
            animHandler.CurrentSequence = null;
        }

        if (sequence != null && sequence.IsActive()) sequence.Kill();
    }

    private void HandlePickup(GameObject itemObject)
    {
        if (itemObject.TryGetComponent(out ItemPickup pickup))
        {
            pickup.OnPickupBegin();
        }
    }

    private void OnItemAnimationComplete(GameObject itemObject, itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData, Vector3 originalScale, Sequence sequence)
    {
        UpdateGamePlayData(itemData);
        SetFinalTransform(itemObject, itemData, originalScale); // [최적화] ItemData 전달

        itemObject.transform.DOKill(); // [중요] 모든 트윈 종료

        if (sequence != null && sequence.IsPlaying()) sequence.Kill();

        itemObject.SetActive(false);
    }

    private void UpdateGamePlayData(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (_isWorker) return;
        if (Utill_Standard._poolToCurrencyMap.TryGetValue(itemData.prefabType, out CurrencyType currencyType))
        {
            CurrencyManager.Instance.AddCurrency(currencyType, new LargeNumber(1));
        }
    }

    // [최적화] 문자열 파싱 대신 itemData 타입 체크 사용
    private void SetFinalTransform(GameObject itemObject, itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData, Vector3 originalScale)
    {
        Quaternion targetRotation = (itemData is JuiceData) ? Quaternion.identity : Quaternion.Euler(-90, 0, 0);
        itemObject.transform.localRotation = targetRotation;
    }

    private void UpdateItemCount()
    {
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        _currentItemCount = Mathf.Clamp((int)number.Value, 0, _maxItemCount);

        OnItemCountChanged?.Invoke(_currentItemCount, _maxItemCount);

        if (_currentItemCount >= _maxItemCount)
        {
            GetComponent<Character>()?.UnequipTool();
        }
    }

    public GameObject PopItem(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        // 1. 주스 (스택에서 제거)
        if (itemData is JuiceData && _juiceStack.Count > 0)
        {
            // [최적화] FindLastIndex는 그대로 유지 (리스트 뒤쪽 검색이 유리함)
            int index = _juiceStack.FindLastIndex(holder => holder.itemData.prefabType == itemData.prefabType);

            if (index != -1)
            {
                ItemHolder holder = _juiceStack[index];
                _juiceStack.RemoveAt(index);

                GameObject juiceObject = holder.gameObject;
                ProcessItemRemoval(holder.itemData); // 재화 차감 공통화

                _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, transform.position);

                juiceObject.transform.SetParent(null);
                juiceObject.transform.DOKill(); // 트윈 초기화

                RearrangeStack(); // 재정렬

                juiceObject.transform.position = _itemTrf.position;
                return juiceObject;
            }
        }

        // 2. 과일 (자식 오브젝트 검색)
        if (itemData is FruitData)
        {
            // [최적화] 뒤에서부터 검색하여 Find 및 Remove 효율 증대
            for (int i = _itemTrf.childCount - 1; i >= 0; i--)
            {
                Transform child = _itemTrf.GetChild(i);
                ItemHolder holder = child.GetComponent<ItemHolder>();

                if (holder != null && holder.itemData != null && holder.itemData.prefabType == itemData.prefabType)
                {
                    GameObject fruitObject = child.gameObject;

                    fruitObject.transform.localScale = Utill_Standard.vector3one;
                    fruitObject.transform.localRotation = Quaternion.identity;

                    _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, transform.position);

                    ProcessItemRemoval(holder.itemData); // 재화 차감

                    _currentItemCount = Mathf.Max(0, _currentItemCount - 1);
                    UpdateItemCount();

                    return fruitObject;
                }
            }
        }
        return null;
    }

    private void ProcessItemRemoval(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (!_isWorker && Utill_Standard._poolToCurrencyMap.TryGetValue(itemData.prefabType, out CurrencyType currencyType))
        {
            CurrencyManager.Instance.SubtractCurrency(currencyType, new LargeNumber(1));
        }
    }

    public bool HasItem(ItemCategory category)
    {
        // [최적화] LINQ Any() 대신 foreach 사용 (GC 감소)
        foreach (var holder in _juiceStack)
        {
            if (holder.itemData.categories.HasFlag(category)) return true;
        }

        if (category.HasFlag(ItemCategory.RawMaterial))
        {
            LargeNumber total = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
            if (total.Value > _juiceStack.Count) return true;
        }

        return false;
    }

    public bool HasItem(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        foreach (var holder in _juiceStack)
        {
            if (holder.itemData == itemData) return true;
        }

        if (Utill_Standard._poolToCurrencyMap.TryGetValue(itemData.prefabType, out CurrencyType currencyType))
        {
            return CurrencyManager.Instance.GetAmount(currencyType).Value > 0;
        }

        return false;
    }

    public int GetItemCount(ItemCategory category)
    {
        int count = 0;
        foreach (var holder in _juiceStack)
        {
            if (holder.itemData.categories.HasFlag(category)) count++;
        }
        return count;
    }

    private float GetItemLocalHeight(GameObject itemObject)
    {
        // [최적화] GetComponentsInChildren 할당 최소화 필요하지만, 렌더러 구조를 모르므로 유지하되 방어 코드 추가
        Renderer[] renderers = itemObject.GetComponentsInChildren<Renderer>();
        if (renderers == null || renderers.Length == 0) return 0f;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }
        return bounds.size.y;
    }

    public GameObject FindItem(Func<itemdataaaaaaaaaaaaaaaaaaaaaaaaaa, bool> predicate)
    {
        for (int i = _juiceStack.Count - 1; i >= 0; i--)
        {
            if (_juiceStack[i] != null && predicate(_juiceStack[i].itemData))
            {
                ItemHolder holder = _juiceStack[i];
                _juiceStack.RemoveAt(i);
                GameObject juiceObject = holder.gameObject;

                ProcessItemRemoval(holder.itemData); // 재화 차감
                RearrangeStack();

                return juiceObject;
            }
        }
        return null;
    }

    private void RearrangeStack()
    {
        float currentStackHeight = 0;

        for (int i = 0; i < _juiceStack.Count; i++)
        {
            ItemHolder holder = _juiceStack[i];
            if (holder == null) continue;

            GameObject itemObject = holder.gameObject;

            // [중요] 기존 움직임 제거하여 꼬임 방지
            itemObject.transform.DOKill();

            if (itemObject.transform.parent != CarrierTr)
            {
                itemObject.transform.SetParent(CarrierTr, true);
            }

            float itemHeight = GetItemLocalHeight(itemObject);
            Vector3 newLocalPos = Vector3.up * currentStackHeight;

            itemObject.transform.DOLocalMove(newLocalPos, 0.2f).SetEase(Ease.OutQuad);
            itemObject.transform.DOLocalRotate(Utill_Standard.vector3one, 0.2f); // 회전값 주의 (벡터값이 1,1,1인지 확인 필요)

            currentStackHeight += itemHeight;
        }
        carrerHigt = currentStackHeight;
    }

    private void Update()
    {
        HandleDebugInput();
    }

    // 치트용
    private void HandleDebugInput()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) Debug_InstantAddItems(PoolType.Apple, 100);
        if (Input.GetKeyDown(KeyCode.Alpha2)) Debug_InstantAddItems(PoolType.Lemon, 100);
    }

    private void Debug_InstantAddItems(PoolType itemType, int amount)
    {
        if (ObjectPool.Instance == null)
        {
            Debug.LogError("DEBUG: 'ObjectPooler.Instance' Not Found");
            return;
        }

        string poolTag = itemType.ToString();
        int addedCount = 0;
        Vector3 spawnPos = transform.position;
        Vector3 originalScale = Vector3.one;
        itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData = null;

        for (int i = 0; i < amount; i++)
        {
            UpdateItemCount();
            if (!IsAvailableCarry) break;

            GameObject itemObject = ObjectPool.Instance.GetObjectFromPool(poolTag);
            if (itemObject == null) continue;

            ItemHolder holder = itemObject.GetComponent<ItemHolder>();
            if (holder == null || holder.itemData == null)
            {
                itemObject.SetActive(false);
                return;
            }

            itemObject.transform.position = spawnPos;

            if (itemData == null)
            {
                itemData = holder.itemData;
                originalScale = itemObject.transform.localScale;
            }

            UpdateGamePlayData(itemData);
            itemObject.transform.SetParent(_itemTrf, true);
            SetFinalTransform(itemObject, itemData, originalScale);
            itemObject.SetActive(false);

            addedCount++;
        }

        if (addedCount > 0) UpdateItemCount();
    }
}