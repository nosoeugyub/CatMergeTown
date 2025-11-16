using ALBUSDEV;
using ALBUSDEV.Sound;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Utill_Eum;

public enum MissionStatus { InProgress, Completed }

public class MissionSlotUI : MonoBehaviour
{
    [SerializeField] private Image missionIcon;
    [SerializeField] private Image missionTargetIcon;
    [Header("UI References")]
    [SerializeField] private Image MissionContentsBG;
    [SerializeField] private TextMeshProUGUI missionNameText;
    [SerializeField] private TextMeshProUGUI missionProgressText;
    [SerializeField] private Image rewardIcon;
    [SerializeField] private TextMeshProUGUI rewardAmountText;

    [Header("미션 완료 /진행중 버튼 / 텍스트")]
    [SerializeField] private Button completedCheckmarkBtn;
    [SerializeField] private Button FindCheckBtn;
    [SerializeField] private TextMeshProUGUI completedCheckmarktxt;
    [SerializeField] private TextMeshProUGUI FindCheckTxt;

    [SerializeField] private GameObject CompleteImg;

    [SerializeField] private Image _findButtonImage;
    [SerializeField] private Image _successButtonImage;

    public Sprite _WokerMissionsprite;
    public Sprite _FruitMissionSprite;

    private Mission _missionData;
    private MissionListUI _parentListUI;

    public Mission MissionData
    {
        get
        {
            return _missionData;
        }
        set
        {
            _missionData = value;
        }
    }

    private void Awake()
    {
        completedCheckmarkBtn.onClick.AddListener(OnCompleteButtonClicked);
        // FindCheckBtn.onClick.AddListener(OnFindButtonClicked);
    }

    public void SetData(Mission mission, MissionStatus status, int currentProgress, MissionListUI parentList)
    {
        _missionData = mission;
        _parentListUI = parentList;

        int langIndex = 1;//0 한국 1 영어
        missionNameText.text = mission.missionName[langIndex];
        MissionContentsBG.sprite = (mission.clearCondition.TargetType == Utill_Eum.missionClearCondition_Target.Worker)
                                    ? _WokerMissionsprite : _FruitMissionSprite;

        bool hasReward = mission.reward != null && mission.reward.Count > 0;

        // ⭐️ [수정] 보상이 없을 경우를 대비한 방어 코드
        if (hasReward)
        {
            var reward = mission.reward[0];
            rewardAmountText.text = reward.rewardAmount.ToString();
            rewardIcon.sprite = Utill_Standard.Get_SpriteNameIcon(mission.reward[0].rewardType.ToString());
            rewardAmountText.gameObject.SetActive(true);
            rewardIcon.gameObject.SetActive(true);
        }
        else
        {
            // 보상이 없으면 아이콘과 텍스트를 숨깁니다.
            rewardAmountText.gameObject.SetActive(false);
            rewardIcon.gameObject.SetActive(false);
        }

        // ⭐️ [시작] 여기가 숫자/버튼 갱신이 수정된 로직입니다. ⭐️

        int required = _missionData.clearCondition.RequiredCount;

        // ⭐️ [수정] 진행도를 표시할 때, 실제 값(currentProgress)을 사용하되
        // 텍스트 표기상 상한선(required)을 넘지 않게 시각적으로만 Min 처리를 합니다.
        // (미청구/청구완료 상태를 명확히 구분)

        bool isClaimed = (currentProgress == -1);
        // ⭐️ '미청구' 상태는 (청구 안됨) 그리고 (현재값이 목표치 이상)
        bool isClaimable = (!isClaimed && currentProgress >= required);

        if (isClaimed) // 1. 청구 완료 (Claimed)
        {
            CompleteImg.gameObject.SetActive(true);
            completedCheckmarkBtn.gameObject.SetActive(true);
            completedCheckmarkBtn.interactable = false;
            FindCheckBtn.gameObject.SetActive(false);

            // 진행도를 "X / X"로 표시
            missionProgressText.text = $"{required} / {required}";

            if (completedCheckmarktxt != null)
                completedCheckmarktxt.text = "Complete";
        }
        else if (isClaimable) // 2. 완료 (미청구) (Claimable)
        {
            CompleteImg.gameObject.SetActive(false);
            completedCheckmarkBtn.gameObject.SetActive(true);
            completedCheckmarkBtn.interactable = true;
            FindCheckBtn.gameObject.SetActive(false);

            // ⭐️ [수정] "50 / 10" 같이 보이지 않고, "10 / 10"으로 보이도록
            // 시각적으로만 상한선을 적용합니다.
            // (하지만 currentProgress 값 자체는 50을 유지합니다)
            missionProgressText.text = $"{required} / {required}";

            if (completedCheckmarktxt != null)
                completedCheckmarktxt.text = "Claim";
        }
        else // 3. 진행 중 (In-Progress)
        {
            CompleteImg.gameObject.SetActive(false);
            completedCheckmarkBtn.gameObject.SetActive(false);
            FindCheckBtn.gameObject.SetActive(true);
            FindCheckBtn.interactable = true;

            // ⭐️ [수정] "0 / 10" 처럼 실제 진행도를 표시합니다.
            // (참고: playerCurrentValue를 저장했으므로,
            //  "달성형" 미션은 0/10이 아닌 9/10 같은 중간 상태가 없을 수 있습니다.)
            missionProgressText.text = $"{currentProgress} / {required}";

            if (FindCheckTxt != null)
                FindCheckTxt.text = "Progress";
        }

        // ⭐️ [끝] 여기까지가 수정된 로직입니다. ⭐️


        // --- (이하는 기존 아이콘 설정 로직) ---

        string spriteKey = "";
        if (mission.clearCondition.TargetType == Utill_Eum.missionClearCondition_Target.Area)
        {
            spriteKey = $"Icon_NewZone";
            missionTargetIcon.sprite = ResourcesPoolingManager.Instance.GetSprite($"Icon_{mission.clearCondition.TargetType}");
        }
        else if (mission.clearCondition.TargetType == Utill_Eum.missionClearCondition_Target.Worker)
        {
            switch (mission.clearCondition.Type)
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
            spriteKey = $"Icon_{mission.clearCondition.TargetType}";
        }
        missionTargetIcon.sprite = ResourcesPoolingManager.Instance.GetSprite(spriteKey);
    }

    private void OnCompleteButtonClicked()
    {
        // 1. 이 슬롯의 진행도 확인 (매니저가 가진 실제 값)
        int currentProgress = MissionManager.Instance.GetMissionProgress(_missionData.id);

       
        if (currentProgress < _missionData.clearCondition.RequiredCount)
        {
            Debug.LogWarning($"[MissionSlotUI] 완료 버튼 클릭: 미션이 '완료(미청구)' 상태가 아닙니다. (Progress: {currentProgress})");
            return;
        }

        // 3. 이 슬롯이 현재 *활성* 미션인지 확인
        if (_missionData.id == MissionManager.Instance.CurrentActiveMissionData.id)
        {
            // 4. *활성* 미션이므로, '보상지급 + 다음 미션 찾기'를 모두 수행
            MissionManager.Instance.AdvanceToNextMission(completedCheckmarkBtn.gameObject.transform , _parentListUI.transform);
        }
        else
        {
            // 5. *비활성* 미션이므로, '보상만 지급' (다음 미션 찾기 X)
            MissionManager.Instance.ClaimNonActiveReward(_missionData.id , completedCheckmarkBtn.gameObject.transform , _parentListUI.transform);
        }

        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CollectMoney_v3);


       // _parentListUI.SortAndRepositionSlots();
    }

}