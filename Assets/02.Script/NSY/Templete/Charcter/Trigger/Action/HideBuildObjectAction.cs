using DG.Tweening;
using UnityEngine;


//비활성화 된 오브젝트를 활성화하는 action
public class HideBuildObjectAction : TriggerAction
{
    [Header("활성화 시킬 오브젝트")]
    public GameObject buildingPrefab; // 변수 이름을 더 명확하게 변경

    [Header("나타나는 데 걸리는 시간")]
    public float buildDuration = 1f;

    public override void Execute(GameObject activator)
    {
        // 1. 생성할 프리팹이나, 트리거(activator)가 비어있는지 안전하게 확인합니다.
        if (buildingPrefab == null || activator == null)
        {
            Debug.LogError("Building Prefab 또는 Activator가 지정되지 않았습니다!");
            return;
        }

        // 2. 생성될 위치와 회전값을 'activator'(트리거 자신)의 것으로 설정합니다.
        Vector3 spawnPosition = this.gameObject.transform.position;
        Quaternion spawnRotation = this.gameObject.transform.rotation;

        // 3. 지정된 위치와 회전값으로 프리팹의 '복제품(Instance)'을 생성합니다.
        buildingPrefab.SetActive(true);

            // 4. 생성된 복제품(newBuilding)에 애니메이션을 적용합니다.
            // (프리팹의 스케일 값을 기준으로 애니메이션을 실행하는 것이 더 안정적입니다.)
            Vector3 originalScale = buildingPrefab.transform.localScale;
        buildingPrefab.transform.localScale = Vector3.zero;
        buildingPrefab.transform.DOScale(originalScale, buildDuration).SetEase(Ease.OutBounce);

    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }
}
