using UnityEngine;

// CreateAssetMenu를 사용하지 않고 MonoBehaviour로 직접 사용합니다.
public class PlayerHasSpecificItemCondition : TriggerCondition
{
    [Tooltip("플레이어가 가지고 있어야 하는 정확한 아이템 데이터")]
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa specificItemToCheck;

    public override bool IsMet(GameObject activator)
    {
        if (specificItemToCheck == null)
        {
            Debug.LogWarning("검사할 아이템이 지정되지 않았습니다!");
            return false;
        }

        if (activator.layer == LayerMask.NameToLayer("Player") || activator.layer == LayerMask.NameToLayer("Worker"))
        {
            var carrier = activator.GetComponent<PlayerCarrier>();
            if (carrier != null)
            {
                // PlayerCarrier가 특정 ItemData를 가지고 있는지 확인하는 함수를 호출
                return carrier.HasItem(specificItemToCheck);
            }
        }
        return false;
    }
}