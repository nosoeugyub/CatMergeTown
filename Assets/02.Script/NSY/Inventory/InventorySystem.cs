using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InventorySystem : MonoBehaviour
{
    public static InventorySystem Instance;

    [Header("Settings")]
    public int totalInventorySize = 40;
    public List<InventorySlotData> slots;

    [Header("UI Prefab Settings")]
    public GameObject inventoryCanvasPrefab; // ★ 인스펙터에 프리팹 연결
    private InventoryUI uiInstance;          // ★ 생성된 UI 인스턴스 보관 변수

    private bool isOpen = false; // 현재 열려있는지 상태 체크

    private void Awake()
    {
        Instance = this;
        InitializeInventoryData();
    }

    private void InitializeInventoryData()
    {
        slots = new List<InventorySlotData>();
        for (int i = 0; i < totalInventorySize; i++) slots.Add(new InventorySlotData(null, 0));
    }

    // ★ 핵심: 토글 기능
    public void ToggleInventory()
    {
        isOpen = !isOpen;

        if (isOpen)
        {
            OpenInventoryUI();
        }
        else
        {
            CloseInventoryUI();
        }
    }

    private void OpenInventoryUI()
    {
        // 1. UI가 아직 없으면 생성 (Lazy Instantiation)
        if (uiInstance == null)
        {
            // 방법 A: Instantiate 사용 (추천 - 인벤토리는 보통 1개니까)
            GameObject go = ObjectPool.Instance.GetObjectFromPool("Inventroy");
            go.gameObject.SetActive(true);
            uiInstance = go.GetComponent<InventoryUI>();

            // UI 초기화 (슬롯 생성 등)
            uiInstance.InitializeUI(34); // 페이지당 20개 예시

        }

        // 2. UI 켜기
        uiInstance.gameObject.SetActive(true);

        // 3. 데이터 반영
        UpdateUI();
    }

    private void CloseInventoryUI()
    {
        if (uiInstance != null)
        {
            // Destroy하지 않고 꺼두기만 함 (데이터 유지를 위해)
            uiInstance.gameObject.SetActive(false);

            // ObjectPool 사용 시:
            // ObjectPool.Instance.ReturnObject("Inventory", uiInstance.gameObject);
            // uiInstance = null; // 풀로 돌려보냈으면 참조 끊기
        }
    }

    public void UpdateUI()
    {
        if (uiInstance == null || !uiInstance.gameObject.activeSelf) return;

        // 현재 페이지 로직에 맞춰 UI 갱신 요청
        // (간략화된 예시)
        for (int i = 0; i < 20; i++)
        {
            if (i < slots.Count) uiInstance.UpdateSlotUI(i, slots[i]);
            else uiInstance.ClearSlotUI(i);
        }
    }
}