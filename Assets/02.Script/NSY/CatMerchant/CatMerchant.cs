using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AIMovement))] // AIMovement가 필수임을 명시
public class CatMerchant : MonoBehaviour
{
    private AIMovement movementComponent;

    // 상인의 현재 상태 (선택적이지만 관리에 유용)
    private enum State { Spawning, MovingToShop, AtShop, Leaving }
    private State currentState;

    void Awake()
    {
        // AIMovement 컴포넌트를 미리 찾아둡니다.
        movementComponent = GetComponent<AIMovement>();
    }

    // --- 1. [도착 로직] (Manager가 호출) ---
    /// <summary>
    /// CatMerchantManager가 스폰 직후 호출해주는 함수.
    /// </summary>
    /// <param name="arrivalPosition">도착해야 할 위치</param>
    /// <param name="delay">이동 시작 전 대기 시간 (N초)</param>
    public void SetupArrival(Vector3 arrivalPosition, float delay)
    {
        currentState = State.Spawning;
        StartCoroutine(ArriveAtShopCoroutine(arrivalPosition, delay));
    }

    /// <summary>
    /// N초 대기 후, 도착 지점까지 이동을 시작하는 코루틴
    /// </summary>
    private IEnumerator ArriveAtShopCoroutine(Vector3 destination, float delay)
    {
        // 1. N초 대기 (이때 Idle 애니메이션 재생)
        yield return new WaitForSeconds(delay);

        // 2. 이동 시작
        currentState = State.MovingToShop;
        movementComponent.MoveTo(destination); // AIMovement에게 이동 명령

        // 3. 도착할 때까지 기다림
        // AIMovement의 IsArrived 플래그를 체크하는 별도 코루틴 시작
        StartCoroutine(CheckForArrival());
    }

    /// <summary>
    /// AIMovement가 도착했는지 매 프레임 체크하는 코루틴
    /// </summary>
    private IEnumerator CheckForArrival()
    {
        // movementComponent.IsArrived가 true가 될 때까지 기다림
        while (!movementComponent.IsArrived)
        {
            yield return null;
        }

        // 도착 완료!
        OnShopReady();
    }

    /// <summary>
    /// 도착 지점에 도착했을 때 호출되는 함수
    /// </summary>
    private void OnShopReady()
    {
        currentState = State.AtShop;
        Debug.Log("고양이 상인: 영업 위치 도착! 상점 개시.");

        // (선택사항)
        // 여기에 상점 UI와 상호작용할 수 있도록
        // Collider를 켠다거나 하는 로직을 넣으면 좋습니다.
        // ex: GetComponent<CapsuleCollider>().enabled = true;
    }


    // --- 2. [퇴장 로직] (기존 코드) ---
    // (UI의 '나가기' 버튼 등에서 호출)
    public void LeaveShop()
    {
        if (currentState == State.Leaving) return; // 이미 떠나는 중이면 무시

        currentState = State.Leaving;

        // "떠나는 지점" (임의의 먼 곳 또는 지정된 위치)로 이동 명령
        Vector3 leaveSpot = new Vector3(transform.position.x + 100, 0, transform.position.z); // 예시
        movementComponent.MoveTo(leaveSpot);

        // 도착(퇴장)하면 파괴되도록 코루틴 시작
        StartCoroutine(CheckArrivalAndDestroy());
    }

    // (지난번에 만든 퇴장 확인용 코루틴)
    private IEnumerator CheckArrivalAndDestroy()
    {
        // AIMovement가 '도착'(IsArrived)했다고 할 때까지 매 프레임 기다림
        while (!movementComponent.IsArrived)
        {
            yield return null;
        }

        // 도착(퇴장)이 완료되면
        Debug.Log("고양이 상인 퇴장 완료.");
        CatMerchantManager.Instance.OnMerchantDeparted(); // 매니저에게 알림

        // 오브젝트 풀을 사용하므로 Destroy 대신 SetActive(false) 또는 풀 반납 처리
        // Destroy(gameObject); // <-- 오브젝트 풀 사용 시 주석 처리
        gameObject.SetActive(false); // ObjectPool.instance.ReturnObjectToPool(...) 등
    }
}