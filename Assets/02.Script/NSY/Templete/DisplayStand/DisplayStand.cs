// DisplayStand.cs (수정)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public class DisplayStand : BaseCraft
{
    private JuiceMaker _juiceMaker;
    [SerializeField] private DisplayStandData _standData;
    public DisplayStandData standData
    {
        get { return _standData; }
        set { _standData = value; }
    }

    [SerializeField] private List<Transform> displaySlots;
    private Dictionary<Transform, GameObject> occupiedSlots = new Dictionary<Transform, GameObject>();

    // ⭐ 애니메이션 중인 슬롯 추적
    private HashSet<Transform> animatingSlots = new HashSet<Transform>();

    // ⭐ 오버플로우된 주스를 저장할 큐 (슬롯에 들어가지 못한 주스들)
    private Queue<GameObject> overflowJuices = new Queue<GameObject>();

    private IDisplayStrategy displayStrategy;

    // ⭐ 진열대에 들어온 주스의 총 개수 (시각적 슬롯 + 오버플로우)
    public int totalJuiceCount => occupiedSlots.Count + overflowJuices.Count;

    // ⭐ 손님이 가져갈 수 있는 주스 개수 (애니메이션 완료된 것만)
    public int availableJuiceCount => occupiedSlots.Count(kvp => !animatingSlots.Contains(kvp.Key)) + overflowJuices.Count;

    public float JuiceSize;

    [Header("Worker")]
    [SerializeField] private Transform _displayWorkerPosition;
    public Transform DisplayWokrerPosition => _displayWorkerPosition;

    [HideInInspector] public bool _isDisplaying = false;

    private void Awake()
    {
        switch (standData.displayStrategy)
        {
            case DisplayMethodType.Jump:
            default:
                displayStrategy = new JumpDisplayStrategy();
                break;
        }
    }

    public bool CanAcceptJuice(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa juiceData)
    {
        if (!juiceData.categories.HasFlag(ItemCategory.ProcessedGood)) return false;
        if (standData.acceptedJuices == null || standData.acceptedJuices.Count == 0) return true;
        return standData.acceptedJuices.Contains(juiceData);
    }

    public bool TryGetEmptySlot(out Transform slotTransform)
    {
        // ⭐ 애니메이션 중이지 않은 빈 슬롯 찾기
        slotTransform = displaySlots.FirstOrDefault(slot =>
            !occupiedSlots.ContainsKey(slot) && !animatingSlots.Contains(slot));
        return slotTransform != null;
    }

    // 진열대의 주스를 차례대로 활성화
    public void FillSlot(Transform slot, GameObject juice)
    {
        if (slot != null && !occupiedSlots.ContainsKey(slot))
        {
            occupiedSlots.Add(slot, juice);
            // ⭐ 애니메이션 완료 시 제거
            animatingSlots.Remove(slot);
        }
    }

    // ⭐ 새로운 메서드: 오버플로우 큐에 주스 추가
    public void AddToOverflow(GameObject juice)
    {
        juice.SetActive(false);
        overflowJuices.Enqueue(juice);
    }

    public IEnumerator DisplayJuice(GameObject juice, Vector3 startPos, Transform targetSlot)
    {
        // ⭐ 애니메이션 시작 시 슬롯 예약
        animatingSlots.Add(targetSlot);

        switch (standData.prefabType)
        {
            case PoolType.AppleDisplayStand:
                //튜토리얼

                break;
            case PoolType.StrawberryDisplayStand:
                //튜토리얼
                GameEventManager.NotifyTutorialConditionMet(
                    TutorialCondition.StrawberryJuiceDisplay_6,
                    TutorialAction.JuiceDisplay
                );
                break;
            case PoolType.BlueberryDisplayStand:
                break;
            case PoolType.LemonDisplayStand:
                break;
            case PoolType.CoconutDisplayStand:
                //튜토리얼
                break;
        }

        yield return StartCoroutine(displayStrategy.Display(juice, startPos, targetSlot, this.JuiceSize));
        FillSlot(targetSlot, juice);
    }


    /// <summary>
    /// 손님에게 줄 주스를 가져옵니다. 
    /// 우선순위: 1) 시각적 슬롯의 주스 (애니메이션 완료된 것만), 2) 오버플로우 큐의 주스
    /// </summary>
    public GameObject TakeJuiceForCustomer()
    {
        // ⭐ 애니메이션 완료된 슬롯만 찾기
        Transform firstOccupiedSlot = displaySlots.FirstOrDefault(slot =>
            occupiedSlots.ContainsKey(slot) && !animatingSlots.Contains(slot));

        if (firstOccupiedSlot != null)
        {
            GameObject juiceToTake = occupiedSlots[firstOccupiedSlot];
            firstOccupiedSlot.gameObject.SetActive(false);
            occupiedSlots.Remove(firstOccupiedSlot);
            juiceToTake.transform.SetParent(null);

            TryRefillFromOverflow();

            return juiceToTake;
        }

        // 2순위: 오버플로우 큐에 있는 주스
        if (overflowJuices.Count > 0)
        {
            GameObject juiceToTake = overflowJuices.Dequeue();
            juiceToTake.SetActive(true);
            juiceToTake.transform.SetParent(null);
            return juiceToTake;
        }

        return null;
    }

    private void TryRefillFromOverflow()
    {
        if (TryGetEmptySlot(out Transform emptySlot) && overflowJuices.Count > 0)
        {
            GameObject juiceToRefill = overflowJuices.Dequeue();
            juiceToRefill.SetActive(true);

            juiceToRefill.transform.position = emptySlot.position;
            juiceToRefill.transform.SetParent(emptySlot);
            juiceToRefill.transform.localScale = Vector3.one * JuiceSize;

            FillSlot(emptySlot, juiceToRefill);
            emptySlot.gameObject.SetActive(true);
        }
    }

    public LargeNumber HandleSale(CustomerController customer)
    {
        LargeNumber price = new LargeNumber(0);
        if (_juiceMaker == null)
        {
            _juiceMaker = CraftManager.Instance.GetJuiceMaker(CraftNumber);
        }

        if (standData.acceptedJuices[0] is JuiceData data)
        {
            price = _juiceMaker.GetCost();
        }

        return price;
    }
}