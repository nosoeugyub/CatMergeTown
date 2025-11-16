using UnityEngine;
using UnityEngine.AI;

public class PlayerMovement : MonoBehaviour
{
    [Header("Dependencies")]
    [SerializeField] private Transform mainCameraTransform;
    private NavMeshAgent navMeshAgent;
    private Character character;

    // 현재 이동 상태 (외부에서 읽기 전용)
    public bool IsMoving { get; private set; }

    // 직전 프레임의 위치를 기록해 실제 이동 여부를 판단
    private Vector3 lastPosition;

    private void Awake()
    {
        character = GetComponent<Character>();
        navMeshAgent = GetComponent<NavMeshAgent>();

        // NavMeshAgent 설정
        if (navMeshAgent != null)
        {
            navMeshAgent.speed = character.moveSpeed;
            navMeshAgent.acceleration = 100f; // 즉각적인 반응
            navMeshAgent.angularSpeed = 360f; // 빠른 회전
            navMeshAgent.stoppingDistance = 0.1f;
            navMeshAgent.autoBraking = true; // 자동 브레이크 활성화
            navMeshAgent.updateRotation = false; // 수동으로 회전 제어
        }

        lastPosition = transform.position;
    }

    private void Update()
    {
        // 실제 이동 여부 체크
        IsMoving = (transform.position - lastPosition).sqrMagnitude > 0.0001f;
        lastPosition = transform.position;

        int _maxItemCount = 50;
        LargeNumber number = CurrencyManager.Instance.GetTotalNonMoneyCurrencyAmount();
        int totalItemCount = (int)number.Value;
        int _currentItemCount = totalItemCount;
        _currentItemCount = Mathf.Clamp(_currentItemCount, 0, _maxItemCount);
        if (_currentItemCount >= _maxItemCount) //가득찼으면
        {
            character.Set_Spped(3);
            return;
        }
    }

    public void HandleMovement(Vector2 input)
    {
        if (navMeshAgent == null || !navMeshAgent.isOnNavMesh)
            return;

        // 카메라 기준 이동 방향 계산
        Vector3 moveDirection = mainCameraTransform.forward * input.y + mainCameraTransform.right * input.x;
        moveDirection.y = 0;
        moveDirection.Normalize();

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            // NavMeshAgent를 직접 속도로 제어 (조이스틱 방식)
            navMeshAgent.velocity = moveDirection * character.moveSpeed;

            // 캐릭터 회전
            transform.rotation = Quaternion.LookRotation(moveDirection);
        }
        else
        {
            // 입력이 없으면 즉시 정지
            navMeshAgent.velocity = Vector3.zero;
            navMeshAgent.ResetPath(); // 경로 초기화
        }
    }

    public void StopMoving()
    {
        if (navMeshAgent != null && navMeshAgent.isOnNavMesh)
        {
            navMeshAgent.velocity = Vector3.zero;
            navMeshAgent.ResetPath();
        }
    }
}