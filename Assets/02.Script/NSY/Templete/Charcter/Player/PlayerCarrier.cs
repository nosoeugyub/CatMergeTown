using ALBUSDEV.Sound;
using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

    private IPlayerable _currentTool;

    public bool IsAvailableCarry => _currentItemCount < _maxItemCount;
    public int CurrentItemCount => _currentItemCount;
    public int MaxItemCount => _maxItemCount;

    public bool IsCarryingBox => _juiceStack.Count > 0;
    private List<ItemHolder> _juiceStack = new List<ItemHolder>();

    private struct ItemEntry
    {
        public GameObject GameObject;
        public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa ItemData;

        public ItemEntry(GameObject gameObject, itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
        {
            GameObject = gameObject;
            ItemData = itemData;
        }
    }

    private void Awake()
    {
        InitializeInventory();

        if (this.gameObject.layer == LayerMask.NameToLayer("Player"))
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
        // [🚀 NEW] CurrencyManager의 글로벌 이벤트에 구독합니다.
        if (this.gameObject.layer == LayerMask.NameToLayer("Player") && CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged += OnAnyCurrencyChanged;
        }
    }

    /// <summary>
    /// [🚀 NEW] 돈을 포함한 *어떤* 재화라도 변경되면 호출됩니다.
    /// </summary>
    private void OnAnyCurrencyChanged(CurrencyType type, LargeNumber amount)
    {
        // 돈(Money)이 변경된 것은 가방 용량과 상관없으므로 무시합니다.
        if (type == CurrencyType.Money)
        {
            return;
        }

        // 돈이 아닌 재화(과일, 주스 등)가 변경되었으므로,
        // 가방 UI(총합)를 즉시 업데이트합니다.
        UpdateItemCount();
    }

    private void OnDisable()
    {
        // [🚀 NEW] 구독을 해제합니다.
        if (this.gameObject.layer == LayerMask.NameToLayer("Player") && CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged -= OnAnyCurrencyChanged;
        }
    }

    private bool CheckPickupItem()
    {
        return IsAvailableCarry;
    }

    private void InitializeInventory()
    {
        _currentItemCount = 0;
        carrerHigt = 0;
    }

    public IEnumerator AddItem(GameObject itemObject, Sequence sequence = null)
    {

        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        int totalItemCount = (int)number.Value;
        _currentItemCount = totalItemCount;
        _currentItemCount = Mathf.Clamp(_currentItemCount, 0, _maxItemCount);
        if (_currentItemCount >= _maxItemCount) //가득찼으면
        {
            yield break;
        }

        if (itemObject.TryGetComponent(out FruitAnimationHandler animHandler) == true && animHandler.CurrentSequence != null)
        {
            if (animHandler.CurrentSequence.IsActive())
            {
                animHandler.CurrentSequence.Kill();
            }
            animHandler.CurrentSequence = null;
        }

        ItemHolder itemHolder = itemObject.GetComponent<ItemHolder>();
        if (!ValidateItemHolder(itemHolder)) yield break;

        itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData = itemHolder.itemData;

        CleanupExistingAnimations(itemObject, sequence);

        HandlePickup(itemObject);

        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, this.transform.position);

        if (itemData is JuiceData)
        {
            _juiceStack.Add(itemHolder);
            itemObject.gameObject.SetActive(true);
            itemObject.transform.SetParent(CarrierTr, true);
            itemObject.transform.localScale = Utill_Standard.vector3one;
            itemObject.transform.localRotation = Quaternion.identity;

            float itemHeight = GetItemLocalHeight(itemObject);
            Vector3 _targetLocalPos = Vector3.up * carrerHigt;
            carrerHigt += itemHeight;

            switch (itemData.prefabType)
            {
                case PoolType.StrawberryJuice:
                    // 1. "주스 1개 줍기" 튜토리얼을 위해 기존 이벤트를 유지할 수 있습니다.
                    GameEventManager.NotifyTutorialConditionMet(
            TutorialCondition.StrawberryJuiceMaker_5,
            TutorialAction.JuicePickup
          );
                    break;
                case PoolType.BlueberryJuice:
                    break;
                case PoolType.LemonJucie:
                    break;
                case PoolType.CoconutJuice:
                    break;
            }

            if (itemObject == null)
                yield break;

            Sequence tween = itemObject.transform
                .DOLocalJump(_targetLocalPos, 1, 1, 0.5f)
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    if (_currentItemCount < _maxItemCount) //가득찼으면
                    {
                        UpdateGamePlayData(itemData);
                        ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);
                    }
                });
            yield break;
        }
        else
        {
            itemObject.transform.SetParent(_itemTrf, true);
            Vector3 targetLocalPos = Vector3.zero;
            Vector3 originalScale = itemObject.transform.localScale;

            yield return Utill_Tween.AnimateLocalJump(itemObject, targetLocalPos, onComplete: () =>
            {
                OnItemAnimationComplete(itemObject, itemData, originalScale, sequence);
                ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);
            });
        }
    }

    public IEnumerator AddItem(GameObject itemObject, Transform targetTransform, Sequence sequence = null)
    {

 
        if (itemObject.TryGetComponent(out FruitAnimationHandler animHandler) == true && animHandler.CurrentSequence != null)
        {
            if (animHandler.CurrentSequence.IsActive())
            {
                animHandler.CurrentSequence.Kill();
            }
            animHandler.CurrentSequence = null;
        }

        ItemHolder itemHolder = itemObject.GetComponent<ItemHolder>();
        if (!ValidateItemHolder(itemHolder)) yield break;

        itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData = itemHolder.itemData;
        ItemCategory category = DetermineCategory(itemData);

        CleanupExistingAnimations(itemObject, sequence);

        HandlePickup(itemObject);

       

        SFX sfx = SFX.SE_Fruit_PickUp_01;
        if (UnityEngine.Random.Range(1, 3) == 1)
        {
            sfx = SFX.SE_Fruit_PickUp_02;
        }
        _ = SoundManager.Instance.PlaySFXOneShot(sfx, this.transform.position);

        Vector3 originalScale = itemObject.transform.localScale;

        float duration = 0.5f;
        Sequence suckInSequence = DOTween.Sequence();

        itemObject.transform.SetParent(null, true);

        suckInSequence.Append(itemObject.transform.DOMove(targetTransform.position, 0.2f)
            .SetEase(Ease.InExpo));
        suckInSequence.Join(itemObject.transform.DOScale(Vector3.zero, 0.3f)
            .SetEase(Ease.InSine));

        yield return suckInSequence.WaitForCompletion();

        itemObject.transform.SetParent(_itemTrf, true);

        ReportToCurrentZone(ZoneStateEvent.Collectiong, itemObject);

        //재화  + UI 동기화
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        int totalItemCount = (int)number.Value;
        _currentItemCount = totalItemCount;
        _currentItemCount = Mathf.Clamp(_currentItemCount, 0, _maxItemCount);
        if (_currentItemCount < _maxItemCount) //가득찼으면
        {
            OnItemAnimationComplete(itemObject, itemData, originalScale, sequence);
        }
        UpdateItemCount();

        missionClearCondition_Target tpye = missionClearCondition_Target.Coconut;
        switch (itemData.prefabType)
        {
            case PoolType.Apple:
                tpye = missionClearCondition_Target.Apple;
                break;
            case PoolType.Strawberry:
                tpye = missionClearCondition_Target.Strawberry;
                //튜토리얼
                // 1. ⭐️ 현재 스택(_juiceStack)에 있는 "딸기 주스"가 총 몇 개인지 셉니다.
                //    (LINQ를 사용하면 편리합니다)
                int strawberryJuiceCount = (int)CurrencyManager.Instance.GetCurrencyData(CurrencyType.Strawberry).Amount.Value;

                // 2. ⭐️ 튜토리얼 목표 개수를 정의합니다.
                int JUICE_TUTORIAL_GOAL = TutorialManager.Instance.HARVEST_TUTORIAL_GOAL;

                // 3. ⭐️ [신규] "진행도 텍스트" UI를 위해 전역 이벤트를 방송합니다.
                GameEventManager.NotifySeedProgressUpdated(strawberryJuiceCount, JUICE_TUTORIAL_GOAL);

                // 4. ⭐️ 만약 현재 개수가 정확히 12개라면, "12개 완료" 튜토리얼 이벤트를 방송합니다.
                if (strawberryJuiceCount >= JUICE_TUTORIAL_GOAL)
                {
                    Debug.Log("⭐️ 12개 딸기 주스 줍기 튜토리얼 완료!");
                    GameEventManager.NotifyTutorialConditionMet(
          TutorialCondition.Strawberry_3,
          TutorialAction.Harvest // ⭐️ (직접 만드신 Enum 사용)
                    );
                }

                break;
            case PoolType.Blueberry:
                tpye = missionClearCondition_Target.Blueberry;
                break;
            case PoolType.Lemon:
                tpye = missionClearCondition_Target.Lemon;
                break;
            case PoolType.Coconut:
                tpye = missionClearCondition_Target.Coconut;
                break;
            default:
                break;
        }
        GameEventManager.ReportAction(Utill_Eum.MissionClearConditionType.Harvest, tpye, 1);

    }

    private void ReportToCurrentZone(ZoneStateEvent eventType, GameObject reporter)
    {
        Character _ownerCharacter = GetComponent<Character>();
        if (_ownerCharacter != null)
        {
            ItemPickup pickup = reporter.GetComponent<ItemPickup>();
            if (pickup != null && pickup.OriginZone != null)
            {
                pickup.OriginZone.ReportProgress(eventType, reporter);
            }
            else
            {
                if (_ownerCharacter.CurrentZone != null)
                    _ownerCharacter.CurrentZone.ReportProgress(eventType, reporter);
            }
        }
    }

    private bool ValidateItemHolder(ItemHolder itemHolder)
    {
        if (itemHolder == null)
        {
            Debug.LogWarning("PlayerCarrier: ItemHolder 컴포넌트가 없습니다.");
            return false;
        }

        if (itemHolder.itemData == null)
        {
            Debug.LogWarning("PlayerCarrier: ItemData가 null입니다.");
            return false;
        }

        return true;
    }

    private ItemCategory DetermineCategory(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (itemData.categories != ItemCategory.None)
        {
            return itemData.categories;
        }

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
            {
                animHandler.CurrentSequence.Kill();
            }
            animHandler.CurrentSequence = null;
        }

        if (sequence != null && sequence.IsActive())
        {
            sequence.Kill();
        }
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

        SetFinalTransform(itemObject, originalScale);

        itemObject.transform.DOKill();

        if (sequence != null && sequence.IsPlaying())
        {
            sequence.Kill();
        }

        itemObject.SetActive(false);
    }

    private void UpdateGamePlayData(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (_isWorker == true) return;
        if (Utill_Standard._poolToCurrencyMap.TryGetValue(itemData.prefabType, out CurrencyType currencyType))
        {
            // 2. 찾았다면, CurrencyManager를 통해 해당 재화를 1개 추가합니다.
            CurrencyManager.Instance.AddCurrency(currencyType, new LargeNumber(1));
        }
    }

    private void SetFinalTransform(GameObject itemObject, Vector3 originalScale)
    {
        Quaternion targetRotation = itemObject.name.Contains("Juice")
            ? Quaternion.identity
            : Quaternion.Euler(-90, 0, 0);

        itemObject.transform.localRotation = targetRotation;
    }

    private void UpdateItemCount()
    {
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        int totalItemCount = (int)number.Value;

        _currentItemCount = totalItemCount;

        _currentItemCount = Mathf.Clamp(_currentItemCount, 0, _maxItemCount);


        OnItemCountChanged?.Invoke(_currentItemCount, _maxItemCount);
        if (_currentItemCount >= _maxItemCount) //가득찼으면
        {
            this.GetComponent<Character>()?.UnequipTool();
        }
    }

    public GameObject PopItem(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        // --- 1. 주스 스택 (시각적 오브젝트) ---
        if (itemData is JuiceData && _juiceStack.Count > 0)
        {
            // [수정 1] FindIndex -> FindLastIndex 로 변경하여 가장 위에 있는(마지막에 넣은) 아이템부터 찾습니다.
            // [수정 2] (선택사항) holder.itemData == itemData 대신 PrefabType을 비교하면 더 확실하게 같은 종류를 찾습니다.
            int index = _juiceStack.FindLastIndex(holder => holder.itemData.prefabType == itemData.prefabType);

            if (index != -1)
            {
                ItemHolder holder = _juiceStack[index];
                _juiceStack.RemoveAt(index);

                GameObject juiceObject = holder.gameObject;

                if (_isWorker == false && Utill_Standard._poolToCurrencyMap.TryGetValue(holder.itemData.prefabType, out CurrencyType currencyType))
                {
                    CurrencyManager.Instance.SubtractCurrency(currencyType, new LargeNumber(1));
                }

                _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, this.transform.position);

                // 부모를 해제하여 캐리어에서 분리합니다.
                juiceObject.transform.SetParent(null);

                // 남은 아이템들을 재정렬합니다.
                RearrangeStack();

                juiceObject.transform.position = _itemTrf.position;
                return juiceObject;
            }
        }

        // --- 2. 과일 (재화) ---
        // (FruitData 또는 재화로 관리되는 다른 아이템)
        if (itemData is FruitData)
        {

            // _itemTrf 하위 자식 중 동일한 아이템데이터를 가진 오브젝트 찾기
            for (int i = _itemTrf.childCount - 1; i >= 0; i--)
            {
                Transform child = _itemTrf.GetChild(i);
                ItemHolder holder = child.GetComponent<ItemHolder>();
                if (holder == null) continue;

                // 비교를 ID 기준으로 변경 (레퍼런스 차이 방지)
                if (holder.itemData != null && holder.itemData.prefabType == itemData.prefabType)
                {
                    // 과일 하나 꺼내기
                    GameObject fruitObject = child.gameObject;

                    // 부모 분리
                    fruitObject.transform.localScale = Utill_Standard.vector3one;
                    fruitObject.transform.localRotation = Quaternion.identity;
                    // 사운드 효과
                    _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectTube, transform.position);

                    if (_isWorker == false && Utill_Standard._poolToCurrencyMap.TryGetValue(holder.itemData.prefabType, out CurrencyType currencyType))
                    {
                        CurrencyManager.Instance.SubtractCurrency(currencyType, new LargeNumber(1));
                    }

                    // 개수 업데이트
                    _currentItemCount = Mathf.Max(0, _currentItemCount - 1);
                    UpdateItemCount();

                    return fruitObject;
                }
            }
        }
        return null;
    }

    public bool HasItem(ItemCategory category)
    {
        if (_juiceStack.Any(holder => holder.itemData.categories.HasFlag(category)))
        {
            return true;
        }

        if (category.HasFlag(ItemCategory.RawMaterial))
        {
            LargeNumber total = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
            if (total.Value > _juiceStack.Count)
                return true;
        }

        return false;
    }

    public bool HasItem(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData)
    {
        if (_juiceStack.Any(holder => holder.itemData == itemData))
        {
            return true;
        }

        if (Utill_Standard._poolToCurrencyMap.TryGetValue(itemData.prefabType, out CurrencyType currencyType))
        {
            if (CurrencyManager.Instance.GetAmount(currencyType).Value > 0)
            {
                return true;
            }
        }

        return false;
    }

    public int GetItemCount(ItemCategory category)
    {
        int count = 0;

        foreach (var holder in _juiceStack)
        {
            if (holder.itemData.categories.HasFlag(category))
            {
                count++;
            }
        }

        return count;
    }

    private float GetItemLocalHeight(GameObject itemObject)
    {
        Renderer[] renderers = itemObject.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
            return 0f;

        Bounds bounds = renderers[0].bounds;

        foreach (var rend in renderers)
            bounds.Encapsulate(rend.bounds);

        return bounds.size.y;
    }

    public GameObject FindItem(Func<itemdataaaaaaaaaaaaaaaaaaaaaaaaaa, bool> predicate)
    {
        for (int i = _juiceStack.Count - 1; i >= 0; i--)
        {
            if (_juiceStack[i] != null && predicate(_juiceStack[i].itemData))
            {
                ItemHolder holder = _juiceStack[i];

                // 1. 리스트에서 제거
                _juiceStack.RemoveAt(i);

                // 2. 게임 오브젝트 보관
                GameObject juiceObject = holder.gameObject; // <-- 여기

                // 3. 재화 차감 (요청하신 사항)
                if (_isWorker == false && Utill_Standard._poolToCurrencyMap.TryGetValue(holder.itemData.prefabType, out CurrencyType currencyType))
                {
                    CurrencyManager.Instance.SubtractCurrency(currencyType, new LargeNumber(1));
                }

                // 4. 스택 재정렬
                RearrangeStack();

                // 5. [버그 수정] 삭제된 _juiceStack[i]가 아니라, 보관해둔 juiceObject를 반환해야 합니다.
                return juiceObject;
                // return _juiceStack[i].gameObject; // <-- 여기가 버그의 원인입니다.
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

            float itemHeight = GetItemLocalHeight(itemObject);

            Vector3 newLocalPos = Vector3.up * currentStackHeight;

            if (itemObject.transform.parent != CarrierTr)
            {
                itemObject.transform.SetParent(CarrierTr, true);
            }

            itemObject.transform.DOLocalMove(newLocalPos, 0.2f).SetEase(Ease.OutQuad);
            itemObject.transform.DOLocalRotate(Utill_Standard.vector3one, 0.2f);

            currentStackHeight += itemHeight;
        }

        carrerHigt = currentStackHeight;
    }


    //치트용

    private void Update()
    {
        HandleDebugInput();
    }

    // [🚀 NEW] 디버그 키 입력을 처리하는 메서드
    private void HandleDebugInput()
    {
        // 키보드 1번: 사과 100개 즉시 추가
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            Debug_InstantAddItems(PoolType.Apple, 100);
        }

        // 키보드 2번: 레몬 100개 즉시 추가
        if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            Debug_InstantAddItems(PoolType.Lemon, 100);
        }
    }

    // [🚀 NEW] 디버그용으로 아이템을 즉시 N개 추가하는 함수 (애니메이션 없음)
    // (PopItem이 정상 작동하도록 _itemTrf에 비활성화된 오브젝트를 생성)
    private void Debug_InstantAddItems(PoolType itemType, int amount)
    {
        // (중요) 이 기능은 ObjectPooler.Instance가 있다는 가정 하에 작동합니다.
        if (ObjectPool.Instance == null)
        {
            Debug.LogError("DEBUG: 'ObjectPooler.Instance'를 찾을 수 없습니다. 디버그 기능을 사용할 수 없습니다.");
            return;
        }

        string poolTag = itemType.ToString();
        int addedCount = 0;

        // 임시 스폰 위치 (어차피 바로 비활성화됨)
        Vector3 spawnPos = transform.position;
        itemdataaaaaaaaaaaaaaaaaaaaaaaaaa itemData = null;
        Vector3 originalScale = Vector3.one;

        for (int i = 0; i < amount; i++)
        {
            // 1. 용량 체크 (현재 UI 기준)
            UpdateItemCount(); // 매번 최신 용량을 확인
            if (!IsAvailableCarry)
            {
                Debug.LogWarning($"DEBUG: Carrier is full. Added {addedCount} items.");
                break;
            }

            // 2. 오브젝트 풀에서 스폰
            GameObject itemObject = null;
            try
            {
                itemObject = ObjectPool.Instance.GetObjectFromPool(poolTag);
            }
            catch (Exception e)
            {
                Debug.LogError($"DEBUG: {poolTag} 스폰 실패. 오브젝트 풀러의 태그({poolTag})가 정확한가요? Error: {e.Message}");
                return; // 하나라도 실패하면 중단
            }

            if (itemObject == null)
            {
                Debug.LogWarning($"DEBUG: {poolTag} 스폰 실패. 풀에 오브젝트가 없거나 태그가 잘못되었습니다.");
                continue;
            }

            // 3. ItemData 및 스케일 가져오기 (처음 한 번만)
            ItemHolder holder = itemObject.GetComponent<ItemHolder>();
            if (holder == null || holder.itemData == null)
            {
                Debug.LogError($"DEBUG: {poolTag} prefab에 ItemHolder 또는 ItemData가 없습니다.");
                itemObject.SetActive(false); // 풀로 반환
                return; // 중단
            }
            itemObject.transform.position = spawnPos;

            if (itemData == null)
            {
                itemData = holder.itemData;
                originalScale = itemObject.transform.localScale; // 실제 원본 스케일 저장
            }

            // --- 4. AddItem 코루틴의 "완료" 로직을 수동으로 즉시 실행 ---

            // 4a. 재화 추가 (OnItemAnimationComplete -> UpdateGamePlayData)
            UpdateGamePlayData(itemData); // CurrencyManager에 +1

            // 4b. 트랜스폼 설정 (OnItemAnimationComplete -> SetFinalTransform)
            itemObject.transform.SetParent(_itemTrf, true);
            SetFinalTransform(itemObject, originalScale); // localRotation 등을 -90도로 설정

            // 4c. 오브젝트 비활성화 (OnItemAnimationComplete)
            // (PopItem이 찾을 수 있도록 _itemTrf의 자식으로 비활성화되어 남아있음)
            itemObject.SetActive(false);

            addedCount++;
        }

        if (addedCount > 0)
        {
            Debug.Log($"DEBUG: Instantly added {addedCount} {poolTag}s.");
            // 5. 모든 작업 완료 후 UI 한 번만 최종 업데이트
            UpdateItemCount();
        }
    }
}