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

    private void Start()
    {
        // 1. 인벤토리 시스템이 켜져 있는지 확인
        if (InventorySystem.Instance == null)
        {
            Debug.LogError("InventorySystem이 씬에 없습니다!");
            return;
        }

        // 2. 시스템의 슬롯 개수만큼 UI 슬롯 미리 생성
        InitializeUI(InventorySystem.Instance.totalInventorySize);

        // ★ 핵심 수정: 시스템의 "변화 감지 이벤트"에 내 함수를 연결(구독)함
        InventorySystem.Instance.OnSlotChanged += UpdateSlotUI;
    }

    private void OnDestroy()
    {
        // 에러 방지를 위해 게임이 끝나거나 파괴될 때 연결 끊기
        if (InventorySystem.Instance != null)
        {
            InventorySystem.Instance.OnSlotChanged -= UpdateSlotUI;
        }
    }

    // 초기화 (InventorySystem의 사이즈에 맞춰 슬롯 생성)
    public void InitializeUI(int totalSlots)
    {
        uiSlots.Clear();
        // 기존 자식들 제거 (중복 생성 방지)
        foreach (Transform child in slotParent) Destroy(child.gameObject);

        for (int i = 0; i < totalSlots; i++)
        {
            GameObject go = Instantiate(slotPrefab, slotParent);
            InventorySlotUI uiSlot = go.GetComponent<InventorySlotUI>();
            uiSlot.ClearSlot(); // 처음엔 비워두기
            uiSlots.Add(uiSlot);
        }
    }

    // 화면 갱신 (InventorySystem이 호출하게 될 함수)
    public void UpdateSlotUI(int index, InventorySlotData data)
    {
        if (index < uiSlots.Count)
        {
            uiSlots[index].UpdateSlot(data);
        }
    }
}