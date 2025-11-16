using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using static Utill_Eum;

public class CustomerSpawnCondition : TriggerCondition
{
    [SerializeField] private FacilityKey _facilityKey;
    [SerializeField] private JuiceType _juiceType;

    public override bool IsMet(GameObject activator)
    {
        string key = $"{_facilityKey}_{_juiceType}";

        // ✅ TryGetValue 사용 (안전한 Dictionary 접근)
        if (!FacilityManager.Instance.FacilityData.TryGetValue(key, out FacilityData data))
        {
            //Debug.Log($":::: {gameObject.name} {key} : 시설 데이터 없음");
            return false;
        }

        // ✅ null 체크 추가
        if (data == null)
        {
            //Debug.LogWarning($":::: {gamekObject.name} {key} : FacilityData가 null");
            return false;
        }

        //Debug.Log($":::: {gameObject.name} {key} : isBuildComplete={data.isBuildComplete}");
        //Debug.Log($":::: {gameObject.name} {key} : lineController != null {data.lineController != null}");

        if (data.lineController != null)
        {
            //Debug.Log($":::: {gameObject.name} {key} : IsMaxCustomer={data.lineController.IsMaxCustomer}");
        }

        // ✅ 모든 조건이 명확하게 true일 때만 반환
        return data.isBuildComplete
            && data.lineController != null
            && !data.lineController.IsMaxCustomer;
    }
}