using UnityEngine;
using System.Collections.Generic;

public class InventoryUI : MonoBehaviour
{
    [Header("UI Reference")]
    public Transform slotParent;    // Grid 오브젝트
    public GameObject slotPrefab;   // 슬롯 프리팹
    public CanvasGroup canvasGroup; // 애니메이션용

    // 생성된 슬롯 UI 리스트
    private List<InventorySlotUI> uiSlots = new List<InventorySlotUI>();

    // 초기화 (InventorySystem에서 호출)
    public void InitializeUI(int slotsPerPage)
    {
        // 슬롯들 생성
        uiSlots.Clear();
        foreach (Transform child in slotParent) Destroy(child.gameObject);

        for (int i = 0; i < slotsPerPage; i++)
        {
            GameObject go = Instantiate(slotPrefab, slotParent);
            uiSlots.Add(go.GetComponent<InventorySlotUI>());
        }
    }

    // 화면 갱신
    public void UpdateSlotUI(int index, InventorySlotData data)
    {
        if (index < uiSlots.Count)
        {
            uiSlots[index].UpdateSlot(data);
        }
    }

    public void ClearSlotUI(int index)
    {
        if (index < uiSlots.Count)
        {
            uiSlots[index].ClearSlot();
        }
    }
}