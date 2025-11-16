using ALBUSDEV.Sound;
using DB;
using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingUpgradeUI : BaseUI
{

    [Header("UI")]
    public TextMeshProUGUI title;
    public Image Image_CardFacilityIcon;
    public Image Image_FacilityIcon;
    public TextMeshProUGUI Text_FacilityName;
    public Image[] Image_AttributeIcon;
    public TextMeshProUGUI[] Text_AttributeValue;
    [SerializeField] private Button _exitButton;





    [Header("UI References")]
    [Tooltip("업그레이드 항목을 생성할 부모 트랜스폼")]
    public Transform contentParent;
    [Tooltip("UI 전체 패널 (DOTween 연출 대상)")]
    public RectTransform uiPanel;

    private UpgradeData currentData; // 현재 건물의 UpgradeData
    public List<UpgradeUIContent> spawnedContents = new List<UpgradeUIContent>();

    private readonly float ANIMATION_DURATION = 0.3f;
    private readonly Vector2 CLOSED_POSITION = new Vector2(0, -1000f); // 화면 아래에 숨김


    [SerializeField] private RectTransform[] _layoutRebuilder;

    public BaseCraft _craft;

    private void OnEnable()
    {
        GameEventManager.UpgardeComplete_Event += UpgradeUi;
    }


    private void OnDisable()
    {
        GameEventManager.UpgardeComplete_Event -= UpgradeUi;
    }

    public override void Init()
    {
        // 초기화 시 UI를 숨겨둡니다.
        uiPanel.anchoredPosition = CLOSED_POSITION;
    }

    public void Set_Craft(BaseCraft craft)
    {
        _craft = craft;
    }
    /// <summary>
    /// UI를 열고 특정 건물의 업그레이드 데이터로 내용을 구성합니다.
    /// </summary>
    public override void Open()
    {
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Btn_01);
        _exitButton.onClick.RemoveAllListeners();
        _exitButton.onClick.AddListener(Close);
        title.text = currentData.BuildingName;
        Text_FacilityName.text = currentData.Name;

        //주스아이콘
        Image_CardFacilityIcon.sprite = currentData.Upgrade_Cardimage;
        //과일 아이콘
        Image_FacilityIcon.sprite = currentData.Upgrade_Fruitimage;

        // DOTween을 사용한 UI 등장 연출
        uiPanel.DOAnchorPos(Vector2.zero, ANIMATION_DURATION).SetEase(Ease.OutBack);
        gameObject.SetActive(true);

        int count = _layoutRebuilder.Length;
        for (int i = count - 1; i >= 0; i--)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_layoutRebuilder[i].transform as RectTransform);
        }
    }

    /// <summary>
    /// UI를 닫고 화면 밖으로 숨깁니다.
    /// </summary>
    public override void Close()
    {
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_Btn_02);

        // DOTween을 사용한 UI 퇴장 연출
        uiPanel.DOAnchorPos(CLOSED_POSITION, ANIMATION_DURATION).SetEase(Ease.InBack);
        gameObject.SetActive(false);
    }

    /// <summary>
    /// 건물 데이터를 받아 UI 내용을 갱신하고 동적으로 항목을 생성합니다.
    /// </summary>
    public void SetDataAndRefresh(UpgradeData data)
    {
        if (data == null) return;
        currentData = data;
        title.text = data.BuildingName;
        Text_FacilityName.text = data.Name;
        // 데이터 리스트 길이
        int dataCount = currentData.UpgradeList.Count;
        // 인스펙터에서 할당된 UI 항목 개수
        int contentCount = spawnedContents.Count;


        for (int i = 0; i < data.UpgradeList.Count; i++)
        {
            Image_AttributeIcon[i].sprite = data.UpgradeList[i].Upgradelist_img;
            Text_AttributeValue[i].text = new LargeNumber(data.UpgradeList[i].CurrentValue).ToString();
        }


        for (int i = 0; i < contentCount; i++)
        {
            UpgradeUIContent content = spawnedContents[i];

            if (i < dataCount)
            {
                // 데이터가 있는 경우: UI를 활성화하고 데이터 설정 (Setup 호출)
                var item = currentData.UpgradeList[i];

                string key = $"{currentData.juicetype}_{currentData.BuildingType}_{item.Key}";
                
                DataManager.StageMission.UpgradeAdd(key, item.Level);
                item.dataKey = key;
                item.Level = DataManager.StageMission.UpgradeLevel[key];
                // UI 항목 활성화
                content.gameObject.SetActive(true);

                // Setup 호출: 개별 UpgradeItem과 건물 전체 데이터(UpgradeData)를 전달
                content.Setup(item, currentData , _craft);
            }
            else
            {
                // 데이터가 더 이상 없는 경우: 남은 UI 항목 숨기기
                content.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 업그레이드가 성공적으로 완료된 후 UI 항목들을 갱신합니다.
    /// </summary>
    public void RequestUpgrade(UpgradeData buildingData, Utill_Eum.UpgradeItemType key, UpgradeUIContent uiContent)
    {
        // D. UI 갱신
        uiContent.UpdateDisplay(); // 
    }

    private void UpgradeUi(UpgradeData data)
    {

        for (int i = 0; i < data.UpgradeList.Count; i++)
        {
            Image_AttributeIcon[i].sprite = data.UpgradeList[i].Upgradelist_img;
            Text_AttributeValue[i].text = new LargeNumber(data.UpgradeList[i].CurrentValue).ToString();
        }
    }

}
