using UnityEngine;
using TMPro;
using UnityEngine.UI;
using ALBUSDEV;

[RequireComponent(typeof(Button))]
public class MissionButtonUI : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private TextMeshProUGUI missionNameText;
    [SerializeField] private TextMeshProUGUI missionProgressText;
    [SerializeField] private Image missionIcon;
    [SerializeField] private GameObject contentHolder;
    [SerializeField] private Image MissionBt_Bg;

    [Header("팝업 UI 설정")]
    [SerializeField] private string missionListPoolName = "MssionListUI";

    private Button _button;
    GameObject panelGO;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(OnMissionButtonClicked);
    }

    private void OnEnable()
    {
        GameEventManager.OnMissionStarted += HandleMissionStarted;
        GameEventManager.OnMissionProgressUpdated += HandleMissionProgressUpdated;
        GameEventManager.OnAllMissionsCompleted += HandleAllMissionsDone;

        if (MissionManager.Instance != null && MissionManager.Instance.IsInitialized) // 초기화 완료 확인
        {
            HandleMissionState(MissionManager.Instance.CurrentActiveMission,
                               MissionManager.Instance.AreAllMissionsComplete);
        }
    }

    private void OnDisable()
    {
        GameEventManager.OnMissionStarted -= HandleMissionStarted;
        GameEventManager.OnMissionProgressUpdated -= HandleMissionProgressUpdated;
        GameEventManager.OnAllMissionsCompleted -= HandleAllMissionsDone;
    }

    private void HandleMissionStarted(ActiveMission mission)
    {
        HandleMissionState(mission, false);
    }

    private void HandleMissionProgressUpdated(ActiveMission mission)
    {
        HandleMissionState(mission, false);
    }

    private void HandleAllMissionsDone()
    {
        HandleMissionState(null, true);
    }

    /// <summary>
    /// 현재 미션 상태에 따라 이 버튼의 UI를 갱신합니다.
    /// </summary>
    private void HandleMissionState(ActiveMission mission, bool allComplete)
    {
        if (contentHolder != null) contentHolder.SetActive(true);

        if (allComplete)
        {
            //missionNameText.text = "모든 미션 완료!";
            //missionProgressText.text = "🎉";
        }
        else if (mission != null)
        {
            // --- 진행 중인 미션 있음 ---

            // --- 진행도와 상관없이 항상 UI 업데이트 ---
            int langIndex = 1; // 다국어 처리 필요
            missionNameText.text = mission.missionData.missionName[langIndex];
            missionProgressText.text = $"({mission.currentProgress} / {mission.missionData.clearCondition.RequiredCount})"; // "0/1" 또는 "1/1" 표시

            if (mission.currentProgress == -1)
            {
                MissionBt_Bg.sprite = Utill_Standard.Get_SpriteNameIcon("Main_MissionComplete_Bg", true);
                missionProgressText.text = $"({mission.missionData.clearCondition.RequiredCount} / {mission.missionData.clearCondition.RequiredCount})";
            }
            else if(mission.currentProgress >= mission.missionData.clearCondition.RequiredCount) //미션이 완료 되었다면 
            {
                MissionBt_Bg.sprite = Utill_Standard.Get_SpriteNameIcon("Main_MissionComplete_Bg", true);
            }
            else
            {
                MissionBt_Bg.sprite = Utill_Standard.Get_SpriteNameIcon("Main_Mission_Bg", true);
            }
            // (선택적) 완료 시 시각적 효과 추가 (예: 체크마크 표시)
            // bool isCompleted = mission.currentProgress >= mission.missionData.clearCondition.RequiredCount;
            // checkmarkImage.SetActive(isCompleted);

            // 아이콘 설정
            if (missionIcon != null)
            {
                string spriteKey = "";
                if (mission.missionData.clearCondition.TargetType == Utill_Eum.missionClearCondition_Target.Area)
                {
                    spriteKey = $"Icon_NewZone";
                    missionIcon.sprite = ResourcesPoolingManager.Instance.GetSprite($"Icon_{mission.missionData.clearCondition.TargetType}");
                }
                else if (mission.missionData.clearCondition.TargetType == Utill_Eum.missionClearCondition_Target.Worker)
                {
                    switch (mission.missionData.clearCondition.Type)
                    {
                        case Utill_Eum.MissionClearConditionType.SellerScout_01: spriteKey = "Icon_Cashier"; break;
                        case Utill_Eum.MissionClearConditionType.SellerScout_02: spriteKey = "Icon_Cashier"; break;
                        case Utill_Eum.MissionClearConditionType.DisplayScout: spriteKey = "Picto_DisplayWorker"; break;
                        case Utill_Eum.MissionClearConditionType.HarvestScout: spriteKey = "Picto_HarvestWorker"; break;
                        case Utill_Eum.MissionClearConditionType.DeliveryScout: spriteKey = "Picto_TransportWorker"; break;
                    }

                    if (string.IsNullOrEmpty(spriteKey))
                    {
                        spriteKey = "Picto_Cashier";
                    }
                }
                else
                {
                    spriteKey = $"Icon_{mission.missionData.clearCondition.TargetType}";
                }
                missionIcon.sprite = ResourcesPoolingManager.Instance.GetSprite(spriteKey);

                //missionIcon.sprite = Utill_Standard.Get_SpriteNameIcon(mission.missionData.clearCondition.TargetType.ToString());
                missionIcon.gameObject.SetActive(true);
            }
            // else if (missionIcon != null) // 불필요한 else if 제거
            // {
            //     missionIcon.gameObject.SetActive(false);
            // }
        }
        else
        {
            // --- 로딩 중 또는 시작 전 ---
            if (contentHolder != null) contentHolder.SetActive(false);
        }
    }

    private void OnMissionButtonClicked()
    {
        if (MissionManager.Instance == null) return;

        MissionGroup currentGroup = MissionManager.Instance.GetCurrentMissionGroup();
        ActiveMission activeMission = MissionManager.Instance.CurrentActiveMission;

        if (panelGO == null)
        {
            panelGO = ObjectPool.Instance.GetObjectFromPool(missionListPoolName);
        }
        else
        {
            panelGO.SetActive(true);
        }
        MissionListUI missionListUI = panelGO.GetComponent<MissionListUI>();
        if (missionListUI == null) return; // 오류 로그는 제거하거나 필요시 다시 추가

        panelGO.SetActive(true);
    }

}