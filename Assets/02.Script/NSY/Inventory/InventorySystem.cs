using System; // Action 이벤트를 위해 필요
using System.Collections.Generic;
using UnityEngine;

public class InventorySystem : MonoBehaviour
{
    public static InventorySystem Instance;

    [Header("Settings")]
    public int totalInventorySize = 40;

    // 실제 데이터 (Model)
    public List<InventorySlotData> slots;

    // ★ 핵심 1: 데이터가 변했을 때 UI에게 "변했어!"라고 알리는 신호 (옵저버 패턴)
    // int: 바뀐 슬롯 번호, InventorySlotData: 바뀐 데이터
    public event Action<int, InventorySlotData> OnSlotChanged;

    // UI 제어용 (직접 스크립트를 가져오는게 아니라 GameObject만 제어)
    [Header("UI Reference")]
    public GameObject inventoryUIObject; // 씬에 있는 인벤토리 UI 오브젝트 (꺼져있어도 됨)

    private bool isOpen = false;

    private void Awake()
    {
        Instance = this;
        InitializeInventoryData();
    }

    private void InitializeInventoryData()
    {
        slots = new List<InventorySlotData>();
        // 빈 슬롯으로 초기화
        for (int i = 0; i < totalInventorySize; i++)
        {
            slots.Add(new InventorySlotData(null, 0));
        }
    }

    // ★ 핵심 2: 아이템 추가 로직 (ICollectable에서 호출)
    // 리턴값: 성공적으로 넣었으면 true, 꽉 찼으면 false
    public bool AddItem(ItemData itemData, int amount)
    {
        // 1. 이미 있는 아이템인지 확인 (스택 가능한 경우) - 앞에서부터 검색
        for (int i = 0; i < slots.Count; i++)
        {
            // 데이터가 있고 + 종류가 같고 + (옵션: 꽉 차지 않았다면)
            if (!slots[i].IsEmpty && slots[i].itemData == itemData)
            {
                slots[i].AddAmount(amount);

                // ★ UI에게 알림: "i번 슬롯 데이터가 바뀌었어!"
                OnSlotChanged?.Invoke(i, slots[i]);
                return true;
            }
        }

        // 2. 스택이 안되거나 없는 아이템이면 -> 빈 슬롯 검색
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
            {
                slots[i].itemData = itemData;
                slots[i].amount = amount;

                // ★ UI에게 알림
                OnSlotChanged?.Invoke(i, slots[i]);
                return true;
            }
        }

        // 3. 빈 슬롯도 없으면
        Debug.Log("인벤토리가 가득 찼습니다!");
        return false;
    }

    // ★ 핵심 3: 토글 기능 (단순화)
    public void ToggleInventory()
    {
        isOpen = !isOpen;

        if (inventoryUIObject != null)
        {
            inventoryUIObject.SetActive(isOpen);

            // 켜질 때 전체 갱신이 필요하다면 여기서 이벤트 송출 가능
            // 하지만 보통 데이터가 바뀔 때만 갱신하면 충분합니다.
        }
    }

    // 특정 슬롯 아이템 사용/제거 기능
    public void RemoveItem(int index, int amount)
    {
        if (index >= slots.Count || slots[index].IsEmpty) return;

        slots[index].amount -= amount;
        if (slots[index].amount <= 0)
        {
            slots[index].itemData = null;
            slots[index].amount = 0;
        }

        // ★ 변경 알림
        OnSlotChanged?.Invoke(index, slots[index]);
    }
}