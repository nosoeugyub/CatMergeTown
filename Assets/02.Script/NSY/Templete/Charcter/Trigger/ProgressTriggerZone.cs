using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.Linq;
using static Utill_Eum;

public class ProgressTriggerZone : MonoBehaviour
{
    [Header("진행도 설정")]
    [SerializeField] private double requiredAmount;
    private LargeNumber currentAmount = new LargeNumber(0);
    private bool isCompleted = false;

    [Header("UI 요소")]
    public Image gaugeImage;
    public TextMeshProUGUI progressText;

    [Header("실행 조건")]
    public List<TriggerCondition> conditions;

    [Header("지속 액션 (OnStay)")]
    public SpendMoneyAction progressAction;

    [Header("완료 액션 (OnComplete)")]
    public List<TriggerAction> completeActions;

    public Canvas canvas;

    private LargeNumber _base = new LargeNumber(0);

    private LargeNumber _RequiredAmount;

    private void Start()
    {
        _RequiredAmount = new LargeNumber(requiredAmount);
        currentAmount = new LargeNumber(0);;
        UpdateUI();
    }

    private void OnTriggerStay(Collider other)
    {
        if (isCompleted || other.GetComponent<Character>() == null) return;
        if (other.gameObject == GamePlayData.Player && other.gameObject.GetComponent<PlayerController>().IsTryingToMove())
            return;

        if (conditions.All(c => c.IsMet(other.gameObject)))
        {
            // 돈 소모 진행
            LargeNumber spentAmount = progressAction.ExecuteAndGetAmount(other.gameObject, _RequiredAmount);

            if (spentAmount > _base)
            {
                // 누적
                currentAmount += spentAmount;
                UpdateUI();

                if (currentAmount >= _RequiredAmount && !isCompleted)
                {
                    isCompleted = true;
                    OnComplete(other.gameObject);
                }
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        progressAction.Stop(other.gameObject);
    }

    public void OnComplete(GameObject activator)
    {
        progressAction.Stop(activator);

        foreach (var action in completeActions)
            action.Execute(activator);

        gameObject.SetActive(false);
    }

    private void UpdateUI()
    {
        if (gaugeImage != null)
        {
            // LargeNumber를 float로 변환 (비율)
            float ratio = (float)(currentAmount / _RequiredAmount);
            gaugeImage.fillAmount = Mathf.Clamp01(ratio);
        }

        if (progressText != null)
        {
            LargeNumber remaining = _RequiredAmount - currentAmount;
            progressText.text = remaining.ToShortString(); // 예: 1.23K 형태
        }
    }
}
