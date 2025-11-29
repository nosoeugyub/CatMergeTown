using System.Collections.Generic;
using UnityEngine;
using System.Linq; // 정렬을 위해 사용

public class InventorySystem : MonoBehaviour
{
    public static InventorySystem Instance; // 싱글톤 (편의상)

    [Header("Settings")]
    public int inventorySize = 20;  // 인벤토리 칸 수
    public List<InventorySlotData> slots; // 실제 데이터 리스트

    [Header("UI Reference")]
    public Transform slotParent;    // 슬롯 UI들이 생성될 부모 객체 (Grid Layout)
    public GameObject slotPrefab;   // 슬롯 UI 프리팹
    private List<InventorySlotUI> uiSlots = new List<InventorySlotUI>();

    private void Awake()
    {
        Instance = this;
        InitializeInventory();
    }

    // 1. 초기화
    private void InitializeInventory()
    {
        slots = new List<InventorySlotData>();

        // 데이터 슬롯 생성 (빈 슬롯으로 채우기)
        for (int i = 0; i < inventorySize; i++)
        {
            slots.Add(new InventorySlotData(null, 0));
        }

        // UI 슬롯 생성 및 연결
        // (미리 에디터에 배치했다면 Find로 찾아와도 됨)
    }

    // 2. 아이템 획득 (AddItem)
    public bool AddItem(ItemData item, int amount = 1)
    {
        // A. 이미 가지고 있는 아이템인지 확인 (스택 가능 여부 체크)
        InventorySlotData existingSlot = slots.Find(s => !s.IsEmpty && s.itemData == item && s.amount < s.itemData.maxStackAmount);

        if (existingSlot != null)
        {
            existingSlot.AddAmount(amount);
            UpdateUI(); // UI 갱신
            return true;
        }

        // B. 빈 슬롯 찾기
        InventorySlotData emptySlot = slots.Find(s => s.IsEmpty);
        if (emptySlot != null)
        {
            emptySlot.itemData = item;
            emptySlot.amount = amount;
            UpdateUI(); // UI 갱신
            return true;
        }

        Debug.Log("인벤토리가 가득 찼습니다.");
        return false;
    }

    // 3. 아이템 제거/사용 (Remove)
    public void RemoveItem(int slotIndex, int amount = 1)
    {
        if (slots[slotIndex].IsEmpty) return;

        slots[slotIndex].amount -= amount;

        if (slots[slotIndex].amount <= 0)
        {
            slots[slotIndex].itemData = null;
            slots[slotIndex].amount = 0;
        }
        UpdateUI();
    }

    // 4. 슬롯 스왑 (Swap) - 드래그 앤 드롭 구현 시 사용
    public void SwapSlots(int indexA, int indexB)
    {
        InventorySlotData temp = slots[indexA];
        slots[indexA] = slots[indexB];
        slots[indexB] = temp;

        UpdateUI();
    }

    // 5. 정렬 (Sorting)
    public void SortInventory(bool byName)
    {
        // LINQ를 사용하여 정렬 (빈 슬롯은 뒤로 보냄)
        if (byName)
        {
            slots = slots.OrderByDescending(s => !s.IsEmpty) // 빈 슬롯을 뒤로
                         .ThenBy(s => s.itemData ? s.itemData.itemName : "") // 이름순
                         .ToList();
        }
        else // 최신 획득순 등은 별도의 timestamp가 필요하지만, 여기선 ID순 예시
        {
            slots = slots.OrderByDescending(s => !s.IsEmpty)
                         .ThenBy(s => s.itemData ? s.itemData.id : int.MaxValue)
                         .ToList();
        }
        UpdateUI();
    }

    // UI 업데이트 (Observer 패턴이나 Event를 쓰면 더 좋음)
    public void UpdateUI()
    {
        for (int i = 0; i < uiSlots.Count; i++)
        {
            if (i < slots.Count)
                uiSlots[i].UpdateSlot(slots[i]);
            else
                uiSlots[i].ClearSlot();
        }
    }

    // 6. 저장 & 로드 (Save/Load)
    // 간단한 예시이며, 실제로는 JSONUtility나 Newtonsoft.Json 사용 권장
    public void SaveInventory()
    {
        // ItemData는 ScriptableObject라 저장되지 않으므로 ID와 개수만 별도 클래스로 묶어서 저장해야 함
        // 예: SaveSystem.Save(slots); 
        Debug.Log("저장 로직 구현 필요 (ID 기반 저장)");
    }
}