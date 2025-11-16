using ALBUSDEV.Sound;
using System.Collections.Generic; // List를 사용하기 위해 추가
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Utill_Eum;

/// <summary>
/// 레벨업 팝업 UI를 관리하고 보상 지급을 처리하는 메인 스크립트
/// </summary>
public class LevelUpUI : MonoBehaviour
{
    [Header("UI 연결")]
    [SerializeField] private TextMeshProUGUI _levelText;
    [SerializeField] private Button _okButton;

    [Header("보상 표시 설정")]
    [SerializeField] private Transform _rewardsParent; // 보상 슬롯들이 생성될 부모 위치 (Layout Group 권장)
    [SerializeField] private RewardSlotUI _rewardSlotPrefab; // 보상 슬롯 UI 프리팹

    // --- 내부 저장용 데이터 ---
    private int _newLevel;
    // (참고) InfoData에 정의된 보상 구조체를 사용한다고 가정합니다.
    // 만약 다르다면 해당 구조체로 변경해주세요.
    private List<(RewardType Type, LargeNumber Amount)> _rewards;

    private void Awake()
    {
        // OK 버튼에 클릭 리스너를 등록합니다.
        if (_okButton != null)
        {
            _okButton.onClick.AddListener(OnOkButtonClicked);
        }
    }

    /// <summary>
    /// 이 팝업 UI를 초기화하고 필요한 데이터를 설정합니다.
    /// 팝업 생성 직후 이 함수를 호출해야 합니다.
    /// </summary>
    /// <param name="level">새롭게 도달한 레벨</param>
    /// <param name="rewards">지급할 보상 목록</param>
    public void Initialize(int level, List<(RewardType Type, LargeNumber Amount)> rewards)
    {
        _okButton.interactable = true;
        _newLevel = level;
        _rewards = rewards;
        
        // 1. 레벨 텍스트 업데이트
        if (_levelText != null)
        {
            _levelText.text = _newLevel.ToString();
        }

        // 2. 기존에 있을지 모를 보상 슬롯들 정리
        foreach (Transform child in _rewardsParent)
        {
            Destroy(child.gameObject);
        }

        // 3. 받은 보상 목록만큼 보상 슬롯 UI 생성
        foreach (var reward in _rewards)
        {
            RewardSlotUI newSlot = Instantiate(_rewardSlotPrefab, _rewardsParent);

            // TODO: reward.Type에 맞는 아이콘 Sprite를 가져오는 로직 필요
            Sprite rewardIcon = Utill_Standard.Get_SpriteNameIcon(reward.Type.ToString());

            newSlot.Setup(rewardIcon, reward.Amount);
        }
    }

    /// <summary>
    /// OK 버튼을 클릭했을 때 호출될 함수
    /// </summary>
    private void OnOkButtonClicked()
    {
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CashRegister_v2);

        // 1. (선택) 버튼 비활성화 (중복 클릭 방지)
        _okButton.interactable = false;

        // 2. UIManager에게 "이 보상 목록(_rewards)을 이 위치(_okButton)에서
        //    시작하는 연출로 지급해줘" 라고 요청합니다.
        UIManager.Instance.PlayRewardAnimationSequence(_rewards, _okButton.transform.position);

        // 3. UIManager에 작업을 위임했으므로, 이 팝업은 즉시 사라집니다.
        // (오브젝트 풀링을 사용하시는 경우)
        ObjectPool.Instance.ReturnObjectToPool(this.gameObject);

    }

}