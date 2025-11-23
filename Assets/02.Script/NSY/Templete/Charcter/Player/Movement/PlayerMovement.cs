using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private Transform mainCameraTransform; // 카메라가 없다면 Camera.main을 쓰도록 처리 가능

    private NavMeshAgent _navMeshAgent;
    private Character _character; // 캐릭터 스탯(이동속도 등)을 가진 클래스라고 가정

    // 외부에서 상태 확인용
    public bool IsMoving { get; private set; }
    private const float MOVEMENT_THRESHOLD = 0.001f; // 이동 판정 임계값

    private void Awake()
    {
        _character = GetComponent<Character>();
        _navMeshAgent = GetComponent<NavMeshAgent>();

        // 카메라가 할당 안 되어 있으면 메인 카메라 찾기
        if (mainCameraTransform == null && Camera.main != null)
        {
            mainCameraTransform = Camera.main.transform;
        }

        InitAgentSettings();
    }

    private void InitAgentSettings()
    {
        if (_navMeshAgent == null) return;

        _navMeshAgent.updateRotation = false; // 회전은 우리가 직접 제어 (Joystick 느낌)
        _navMeshAgent.acceleration = 100f;
        _navMeshAgent.angularSpeed = 360f;
        _navMeshAgent.autoBraking = true;
    }

    // 입력 핸들러에서 매 프레임 호출하거나, Update에서 호출될 메서드
    public void Move(Vector2 inputDirection)
    {
        if (_navMeshAgent == null || !_navMeshAgent.isOnNavMesh) return;

        // 1. 속도 계산 (무거운 짐이 있는지 체크)
        float currentSpeed = _character.moveSpeed; // CalculateCurrentSpeed();
        _navMeshAgent.speed = currentSpeed;

        // 2. 이동 방향 계산 (카메라 기준)
        Vector3 moveDir = CalculateMoveDirection(inputDirection);

        // 3. 실제 이동 및 회전 적용
        if (moveDir.sqrMagnitude > MOVEMENT_THRESHOLD)
        {
            _navMeshAgent.velocity = moveDir * currentSpeed;

            // 부드러운 회전
            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 15f);

            IsMoving = true;
        }
        else
        {
            StopMoving();
        }
    }

    private float CalculateCurrentSpeed()
    {
        // 기본 속도 가져오기
        float speed = _character != null ? _character.moveSpeed : 5f;

        // [리팩토링 포인트] 인벤토리 검사 로직을 함수로 분리
        // CurrencyManager가 싱글톤이고 접근 비용이 싸다고 가정하지만,
        // 가능하다면 이벤트 방식(아이템 먹었을 때만 갱신)으로 바꾸는 게 성능상 더 좋습니다.
        if (CheckIfInventoryFull())
        {
            return 3f; // 짐이 많으면 속도 고정
        }

        return speed;
    }

    // 인벤토리 가득 찼는지 확인하는 로직 (별도 분리)
    private bool CheckIfInventoryFull()
    {
        // CurrencyManager가 없으면 false 반환 (에러 방지)
        if (CurrencyManager.Instance == null) return false;

        int maxItemCount = 50;
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();

        // Value가 float/double일 수 있으므로 int 캐스팅
        return (int)number.Value >= maxItemCount;
    }

    private Vector3 CalculateMoveDirection(Vector2 input)
    {
        if (mainCameraTransform == null) return new Vector3(input.x, 0, input.y).normalized;

        // 카메라가 바라보는 방향 기준으로 입력값 변환
        Vector3 cameraForward = mainCameraTransform.forward;
        Vector3 cameraRight = mainCameraTransform.right;

        cameraForward.y = 0;
        cameraRight.y = 0; 

        cameraForward.Normalize();
        cameraRight.Normalize();

        return (cameraForward * input.y + cameraRight * input.x).normalized;
    }

    public void StopMoving()
    {
        if (_navMeshAgent != null && _navMeshAgent.isOnNavMesh)
        {
            _navMeshAgent.velocity = Vector3.zero;
            // ResetPath는 목적지 이동(Click to move)이 아닐 경우 굳이 안 불러도 되지만, 확실히 멈추려면 유지
            _navMeshAgent.ResetPath();
        }
        IsMoving = false;
    }
}