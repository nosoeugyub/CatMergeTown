using System.Collections;
using System.Collections.Generic;
using UnityEngine;


[RequireComponent(typeof(AIMovement))]
public class CatMerchant : MonoBehaviour
{
    private AIMovement movementComponent;

    void Awake()
    {
        movementComponent = GetComponent<AIMovement>();
    }

    // (예시) 상호작용이 끝나고 떠날 때
    public void LeaveShop()
    {
        // "떠나는 지점" (임의의 먼 곳)으로 이동 명령
        Vector3 leaveSpot = new Vector3(100, 0, 100);
        movementComponent.MoveTo(leaveSpot);

        // 코루틴을 사용해 도착하면 파괴되게 할 수 있습니다.
        StartCoroutine(CheckArrivalAndDestroy());
    }

    private IEnumerator CheckArrivalAndDestroy()
    {
        // AIMovement가 '도착'했다고 할 때까지 매 프레임 기다림
        while (!movementComponent.IsArrived)
        {
            yield return null;
        }

        // 도착이 완료되면 (떠나는 지점에)
        Debug.Log("고양이 상인 퇴장 완료.");
        CatMerchantManager.Instance.OnMerchantDeparted(); // 매니저에게 알림
        Destroy(gameObject); // 자신을 파괴
    }
}