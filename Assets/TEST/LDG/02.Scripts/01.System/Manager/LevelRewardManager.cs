using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class LevelRewardManager : MonoBehaviour
{
    [SerializeField] private GameObject RewardPanel;
    [SerializeField] private LevelRewardPanel levelRewardPanel = new LevelRewardPanel();

    private LevelSystem levelSystem;
    private UIEffectManager uiEffectManager;


    //현재 보유하고 있는 아이템(무기, 장신구)(키 : ID, 값 : 현재 아이템 레벨) 이것도 플레이어 데이터에서 받아올 예정
    private Dictionary<int, int> currentBattleInventory = new Dictionary<int, int>();
    //보상 슬롯에 등록할 아이템들(ID, 레벨)
    private Dictionary<int, int> ApplySlotItems = new Dictionary<int, int>();
    //변환시켜야하는 아이템 종류
    private HashSet<int> evolutionItems = new HashSet<int>();

    private List<int> _cachedCandidateList = new List<int>();
    
    public ItemGetEvent obtainedItem;


    public void Init(LevelSystem levelSystem)
    {
        // 1. 의존성 주입 (받아온 시스템 저장)
        this.levelSystem = levelSystem;

        // 2. 이벤트 연결 (구독)
        levelSystem.OnLevelUpSequenceStart += ShowRewardSlot;
        uiEffectManager = GetComponent<UIEffectManager>();

        // 3. UI 내부 초기화
        levelRewardPanel.ClosedPanel += ClosePanel;
        levelRewardPanel.ClosedPanel += levelSystem.EndRewardSequence;

        Debug.Log("LevelRewardManager 초기화 완료: LevelSystem 연결됨");
    }
    private void OnDisable()
    {
        levelSystem.OnLevelUpSequenceStart -= ShowRewardSlot;

        levelRewardPanel.ClosedPanel -= ClosePanel;
        levelRewardPanel.ClosedPanel -= levelSystem.EndRewardSequence;
    }

    private void Start()
    {
        if(RewardPanel != null)
        {
            RewardPanel.gameObject.SetActive(false);
        }

        levelRewardPanel.InitSlotUI();
    }

    //플레이어 인벤토리에서 해당 메서드를 사용예정
    //보상으로 선택한 아이템에 대한 정보 수집 및 전달
    //private void AddItem(BattleItemData item, int currentLevel)
    //{
    //    //추후 최종무기 작업 후 하위 무기에서 최종무기로 전환하는 기능도 넣기
    //    if (currentBattleInventory.ContainsKey(item.ID))
    //    {
    //        if (currentBattleInventory[item.ID] < item.GetMaxLevel())
    //        {
    //            currentBattleInventory[item.ID] = currentLevel;
    //        }
    //    }
    //    else
    //    {
    //        currentBattleInventory.Add(item.ID, currentLevel);
    //    }

    //    //플레이어에게 변경된 점을 다시 적용하는 메서드 넣기
    //}

    public void ShowRewardSlot()
    {
        RewardPanel.SetActive(true);

        //배경음 볼륨 줄이기 + 커서 활성화
        BattleEventBus.Instance.Publish<RewardSelectStartEvent>(new RewardSelectStartEvent());

        _cachedCandidateList.Clear();
        ApplySlotItems.Clear();

        var itemDataDictionary = ServiceLocator.Instance.Get<ItemRepository>();

        //필터링하고 필터링 한 리스트에서 아이템 데이터 찾기
        foreach (var itemData in itemDataDictionary._itemDataDic)
        {
            //다른 필터링 코드 추가 예정
           
            _cachedCandidateList.Add(itemData.Key);
        }

        //슬롯 갯수 체크 후 값 적용해야 함
        int slotcount = 3;

        for(int i=0; i< slotcount; i++)
        {
            AddRewardSlot();
        }
        levelRewardPanel.SetSlotUI(ApplySlotItems); //실제 아이템에 대한 데이터를 슬롯에다 전달해주는 코드

        uiEffectManager.PlayRewardEffect();

        Time.timeScale = 0f;
    }

    private void AddRewardSlot()
    {
        int itemId = GetRandomItem();

        if (currentBattleInventory.ContainsKey(itemId))
        {
            int nextLevel = currentBattleInventory[itemId] + 1;
            ApplySlotItems.Add(itemId, nextLevel);
        }
        else
        {
            ApplySlotItems.Add(itemId, 1); 
        }

        _cachedCandidateList.Remove(itemId);
    }

    private int GetRandomItem()
    {
        //추후 아이템에 따른 총 가중치 측정 및 뽑기 방식으로 전환하기
        int randomValue = UnityEngine.Random.Range(0, _cachedCandidateList.Count);

        return _cachedCandidateList[randomValue];
    }

    private void ClosePanel()
    {
        RewardPanel.SetActive(false);
        uiEffectManager.StopRewardEffect();
        BattleEventBus.Instance.Publish<RewardSelectEndEvent>(new RewardSelectEndEvent());
    }

}

[System.Serializable]
public class LevelRewardPanel
{
    [SerializeField] private List<RewardRewardSlot> rewardSlots = new List<RewardRewardSlot>();
    [SerializeField] private Button exitButton;
    int count = 0;

    public event Action ClosedPanel;
    //획득했다는 걸 다른 곳에도 전달

    public void InitSlotUI()
    {
        for (int i = 0; i < rewardSlots.Count; i++)
        {
            rewardSlots[i].ApplyEvent(ClosedPanel);
            rewardSlots[i].ApplyEvent(CloseUI);
        }

        exitButton.onClick.AddListener(CloseUI); //UI 닫기 이벤트 적용
    }

    public void SetSlotUI(Dictionary<int, int> SlotItemDatas)
    {
        int slotIndex = 0;
       foreach(var rewardSlotData in SlotItemDatas)
        {
            rewardSlots[slotIndex].SetItem(rewardSlotData.Key, rewardSlotData.Value);
            slotIndex++;
        }
    }

    public void CloseUI()
    {
        ClosedPanel?.Invoke();

        Time.timeScale = 1f;
    }

}
