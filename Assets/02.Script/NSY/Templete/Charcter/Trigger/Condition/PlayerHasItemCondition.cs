// PlayerHasItemCondition.cs (업그레이드 버전)
using UnityEngine;
using static Utill_Eum;
// using static Utill_Eum; // Utill_Eum이 ItemCategory를 포함하고 있다면 유지

public class PlayerHasItemCondition : TriggerCondition
{
    [Header("검사할 아이템 속성")]
    [Tooltip("광범위한 카테고리로 검사할 때 사용합니다. (아래 '특정 아이템'이 비어있을 때만 작동)")]
    public ItemCategory categoryToCheck;

    [Tooltip("정확히 일치하는 특정 아이템을 검사할 때 사용합니다. (이곳을 지정하면 우선적으로 적용)")]
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa specificItemToCheck; // <<< 이 변수를 추가!

    public override bool IsMet(GameObject activator)
    {
        if (activator.layer == LayerMask.NameToLayer("Player") || activator.layer == LayerMask.NameToLayer("Worker"))
        {
            var carrier = activator.GetComponent<PlayerCarrier>();
            if (carrier == null)
            {
                return false;
            }

            // 1. '특정 아이템'이 Inspector에 지정되어 있다면,
            if (specificItemToCheck != null)
            {
                // PlayerCarrier가 그 '특정 아이템'을 가지고 있는지 확인합니다.
                bool hasitem = carrier.HasItem(specificItemToCheck);
                return hasitem;
            }
            // 2. '특정 아이템'이 비어있다면 (None),
            else
            {
                // 이전처럼 '카테고리'를 가지고 있는지 확인합니다.
                return carrier.HasItem(categoryToCheck);
            }
        }
        return false;
    }
}