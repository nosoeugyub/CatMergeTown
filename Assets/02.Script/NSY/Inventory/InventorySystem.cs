using System;
using System.Collections.Generic;
using System.Linq; // 리스트 검색을 위해 필요
using UnityEngine;

public class InventorySystem : MonoBehaviour
{
    public static InventorySystem Instance;

    [Header("Settings")]
    public int totalInventorySize = 40;

    // [추가됨] 저장된 데이터를 불러올 때, '타입'을 보고 '원본 데이터'를 찾기 위한 도감
    // ★ 인스펙터창에서 게임에 존재하는 모든 ItemData(ScriptableObject 등)를 여기에 등록해주세요!
    public List<ItemData> allGameItemsDatabase;

    // 실제 데이터 (Model)
    public List<InventorySlotData> slots;

    public event Action<int, InventorySlotData> OnSlotChanged;

    [Header("UI Reference")]
    private GameObject currentUIInstance;
    public bool IsOpen => currentUIInstance != null && currentUIInstance.activeSelf;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject); // 씬 이동해도 유지되도록
        }
        else
        {
            Destroy(gameObject);
        }

        InitializeInventoryData();
    }

    private void Start()
    {
        // 게임 시작 시 저장된 데이터 불러오기
        LoadInventory();
    }

    private void OnApplicationQuit()
    {
        // 게임 종료 시 저장
        SaveInventory();
    }

    private void InitializeInventoryData()
    {
        slots = new List<InventorySlotData>();
        for (int i = 0; i < totalInventorySize; i++)
        {
            slots.Add(new InventorySlotData(null, 0));
        }
    }

    public bool AddItem(ItemData itemData, int amount)
    {
        // [수정됨 1] 스택 확인 로직 변경 (객체 비교 -> 타입 비교)
        for (int i = 0; i < slots.Count; i++)
        {
            // 슬롯이 비어있지 않고 && 아이템의 '종류(prefabType)'가 같다면
            if (!slots[i].IsEmpty && slots[i].itemData.prefabType == itemData.prefabType)
            {
                slots[i].AddAmount(amount);
                OnSlotChanged?.Invoke(i, slots[i]);

                SaveInventory(); // 데이터 변경 시 저장
                return true;
            }
        }

        // [수정됨 2] 빈 슬롯 찾기
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
            {
                slots[i].itemData = itemData;
                slots[i].amount = amount;
                OnSlotChanged?.Invoke(i, slots[i]);

                SaveInventory(); // 데이터 변경 시 저장
                return true;
            }
        }

        Debug.Log("인벤토리가 가득 찼습니다!");
        return false;
    }

    public void ToggleInventory()
    {
        if (IsOpen)
        {
            currentUIInstance.SetActive(false);
            // 필요하다면 여기서 풀 반납 로직 수행
            // ObjectPool.Instance.ReturnObject(currentUIInstance); 

            currentUIInstance = null;
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
        else
        {
            // UI를 가져와서 켬
            if (ObjectPool.Instance != null)
            {
                currentUIInstance = ObjectPool.Instance.GetObjectFromPool("Inventroy"); // 태그 확인 필수
                if (currentUIInstance != null)
                {
                    currentUIInstance.SetActive(true);

                    // ★ UI가 켜질 때 현재 데이터로 전체 갱신 (UI 스크립트와 연동 필요)
                    var uiScript = currentUIInstance.GetComponent<InventoryUI>();
                    if (uiScript != null)
                    {
                        // UI 스크립트에 RefreshAll 같은 함수를 만들어서 호출하거나,
                        // 여기서 하나씩 이벤트를 쏴줄 수도 있습니다.
                        for (int i = 0; i < slots.Count; i++) OnSlotChanged?.Invoke(i, slots[i]);
                    }

                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                }
            }
        }
    }

    public void RemoveItem(int index, int amount)
    {
        if (index >= slots.Count || slots[index].IsEmpty) return;

        slots[index].amount -= amount;
        if (slots[index].amount <= 0)
        {
            slots[index].itemData = null;
            slots[index].amount = 0;
        }

        OnSlotChanged?.Invoke(index, slots[index]);
        SaveInventory(); // 변경 시 저장
    }

    // =========================================================
    // [추가됨] 저장 및 불러오기 시스템
    // =========================================================

    public void SaveInventory()
    {
        InventorySaveData saveData = new InventorySaveData();
        saveData.slotSaveDatas = new List<SlotSaveInfo>();

        for (int i = 0; i < slots.Count; i++)
        {
            if (!slots[i].IsEmpty)
            {
                // 아이템의 종류(Enum)와 개수, 그리고 몇 번째 슬롯인지 저장
                saveData.slotSaveDatas.Add(new SlotSaveInfo
                {
                    slotIndex = i,
                    itemType = slots[i].itemData.prefabType,
                    amount = slots[i].amount
                });
            }
        }

        string json = JsonUtility.ToJson(saveData);
        PlayerPrefs.SetString("UserInventory", json);
        PlayerPrefs.Save();
        // Debug.Log("인벤토리 저장 완료");
    }

    public void LoadInventory()
    {
        if (!PlayerPrefs.HasKey("UserInventory")) return;

        string json = PlayerPrefs.GetString("UserInventory");
        InventorySaveData saveData = JsonUtility.FromJson<InventorySaveData>(json);

        // 기존 슬롯 초기화
        InitializeInventoryData();

        foreach (var info in saveData.slotSaveDatas)
        {
            // 저장된 Enum 타입을 실제 ItemData 객체로 변환
            ItemData originalData = FindItemDataByType(info.itemType);

            if (originalData != null && info.slotIndex < slots.Count)
            {
                slots[info.slotIndex].itemData = originalData;
                slots[info.slotIndex].amount = info.amount;

                // UI 갱신 이벤트는 나중에 UI가 켜질 때 처리하거나 여기서 즉시 호출
            }
        }
        // Debug.Log("인벤토리 불러오기 완료");
    }

    // 저장된 Enum 타입으로 실제 ItemData를 찾아주는 함수
    private ItemData FindItemDataByType(PoolType type)
    {
        // allGameItemsDatabase 리스트에서 검색
        return allGameItemsDatabase.Find(x => x.prefabType == type);
    }
}

// [추가됨] 저장을 위한 데이터 클래스
[Serializable]
public class InventorySaveData
{
    public List<SlotSaveInfo> slotSaveDatas;
}

[Serializable]
public class SlotSaveInfo
{
    public int slotIndex;
    public PoolType itemType; // ItemData 전체를 저장할 수 없으니 타입(Enum)만 저장
    public int amount;
}