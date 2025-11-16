using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 레벨업 UI 내 단일 보상 슬롯을 제어하는 스크립트
/// </summary>
public class RewardSlotUI : MonoBehaviour
{
    [SerializeField] private Image _rewardIcon;
    [SerializeField] private TextMeshProUGUI _rewardAmountText;

    /// <summary>
    /// 이 보상 슬롯의 UI를 설정합니다.
    /// </summary>
    /// <param name="icon">표시할 아이콘 스프라이트</param>
    /// <param name="amount">표시할 보상 수량</param>
    public void Setup(Sprite icon, LargeNumber amount)
    {
        if (_rewardIcon != null)
        {
            _rewardIcon.sprite = icon;
        }
        if (_rewardAmountText != null)
        {
            _rewardAmountText.text = amount.ToString();
        }
    }
}