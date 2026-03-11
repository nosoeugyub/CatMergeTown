using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static GlobalEnum;
using static Utill_Standard;



public class RewardRewardSlot : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private TextMeshProUGUI nameText;       // 아이템 이름
    [SerializeField] private TextMeshProUGUI typeText;       // 아이템 타입 (무기/장신구)
    //[SerializeField] private TextMeshProUGUI descriptionText; // 설명
    //[SerializeField] private TextMeshProUGUI nextUpgradeInfoText; // 다음 업그레이드 시에 대한 효과설명
    [SerializeField] private Image iconImage;                // 아이템 아이콘
    [SerializeField] private Button selectButton;            // 선택 버튼

    [Header("Level Display")]
    [SerializeField] private Image[] levelSlots;
    // 채워졌을 때 보여줄 스프라이트 (예: 빨간색/노란색 네모)
    [SerializeField] private Sprite activeLevelSprite;
    // 비어있을 때 보여줄 스프라이트 (예: 검은색/회색 네모)
    [SerializeField] private Sprite inactiveLevelSprite;


    private ItemRepository repository;

    private int currentItemID;           // 선택 시 전달할 ID값
    private int currentLevel;
    //private Action<int, int> onSelectCallback; // 선택 시 실행할 함수(대리자) 이벤트 버스로 대체
    private Action onCloseCallback;
    private ItemGetEvent getEvent;

    private void Awake()
    {
        //애니메이션 UnscaledTime으로 설정

        
    }


    /// <summary>
    /// 슬롯의 데이터를 설정하고 화면을 갱신하는 함수
    /// </summary>
    /// <param name="itemData">표시할 아이템 데이터 객체</param>
    /// <param name="nextLevel">다음 레벨 (현재 보유 레벨 + 1)</param>
    /// <param name="onSelect">클릭 시 실행될 콜백 함수</param>
    public void SetItem(int id, int nextLevel)
    {
        if(repository == null)
        {
            repository = ServiceLocator.Instance.Get<ItemRepository>();
        }

        BattleItemData itemData = repository.GetItem(id);

        getEvent = new ItemGetEvent(id, nextLevel);

        // 1. 데이터 바인딩
        currentItemID = itemData.ID;
        

        // 2. 텍스트 표시
        nameText.text = itemData.Name;

        // 타입 표기 (ex: "WEAPON", "PASSIVE")
        // 아이템 데이터에 타입 enum이나 string이 있다고 가정
        //typeText.text = itemData.itemType.ToString();

        // 아이콘 표시
        iconImage.sprite = itemData.Icon;

        //descriptionText.text = itemData.Description;

        SetLevelDisplay(nextLevel);

       
    }

    private void SetLevelDisplay(int currentLevel)
    {
        // 슬롯이 5개, 현재 레벨이 3이라면 -> i는 0, 1, 2, 3, 4
        for (int i = 0; i < levelSlots.Length; i++)
        {
            // i는 0부터 시작하므로, 레벨 3일 경우 (0, 1, 2) 인덱스가 참이 됨
            if (i < currentLevel)
            {
                // 활성화된 레벨 (채워진 이미지)
                levelSlots[i].sprite = activeLevelSprite;
            }
            else
            {
                // 비활성화된 레벨 (비어있는 이미지)
                levelSlots[i].sprite = inactiveLevelSprite;

                // 만약 비어있는 이미지는 아예 안 보여주고 싶다면
                // levelSlots[i].enabled = false; 
                // 혹은 색상을 어둡게 처리
                // levelSlots[i].color = new Color(0.5f, 0.5f, 0.5f, 1f);
            }
        }
    }

    public void ApplyEvent(Action close)
    {
        onCloseCallback = close;

        //버튼 리스너 연결 
        selectButton.onClick.RemoveAllListeners();
        selectButton.onClick.AddListener(OnClicked);

        onCloseCallback?.Invoke();
    }


    // 버튼 클릭 시 호출
    private void OnClicked()
    {
        SFXSoundInvokeEvent SFXSoundInvokeEvent = new SFXSoundInvokeEvent(SoundType.UI_Click, vector3zero);
        BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);
        BattleEventBus.Instance.Publish(getEvent);
        //onSelectCallback?.Invoke(currentItemID, currentLevel);
        onCloseCallback?.Invoke();
    }




}
