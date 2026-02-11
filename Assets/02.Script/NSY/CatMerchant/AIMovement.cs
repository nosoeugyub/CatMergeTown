using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class AIMovement : MonoBehaviour
{
    private NavMeshAgent agent;
    [SerializeField] private Animator animator; // 1. 애니메이터 참조 (Inspector에서 할당)

    public bool IsArrived { get; private set; }

    [SerializeField]
    private Vector3 currentDestination;

    [Header("애니메이션 설정")]
    [Tooltip("애니메이터의 속도 파라미터 이름")]
    [SerializeField] private string speedParameterName = "Speed";

    [Tooltip("애니메이션 속도 변경이 얼마나 부드러울지 (값이 작을수록 빠름)")]
    [SerializeField] private float animationSmoothTime = 0.1f; // 0.1초 정도의 스무딩

    // SmoothDamp가 사용하는 내부 변수들
    private float currentAnimationSpeed; // 현재 애니메이터에 전달 중인 값
    private float animationVelocity;     // SmoothDamp가 속도를 계산하기 위해 사용하는 ref 변수

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        IsArrived = true;
    }

    void Start()
    {
        agent.Warp(transform.position);
    }

    void Update()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh)
        {
            return;
        }

        // --- 1. 도착 로직 수정 ---
        // IsArrived 플래그는 "도착 중" 또는 "도착 완료" 상태를 의미합니다.
        // agent.isStopped = true; 를 즉시 호출하지 않는 것이 중요합니다.
        if (!IsArrived)
        {
            // 목적지에 가까워졌는지(autoBraking이 작동할 영역인지) 체크
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
            {
                // 도착 상태로 전환. 
                // 이제 NavMeshAgent가 autoBraking으로 스스로 속도를 줄이기 시작합니다.
                IsArrived = true;
            }
        }

        // --- 2. 애니메이션 업데이트 (매 프레임) ---
        // 도착 로직이 수정되었기 때문에, 에이전트의 속도(agent.velocity.magnitude)가
        // 목적지 근처에서 자동으로 '천천히' 줄어들게 됩니다.
        UpdateAnimator();
    }

    /// <summary>
    /// NavMeshAgent의 현재 속도를 부드럽게(SmoothDamp) 처리하여 Animator에 전달
    /// </summary>
    private void UpdateAnimator()
    {
        if (animator == null) return;

        // 1. 목표 속도: 에이전트의 현재 실제 속도 (0 ~ agent.speed)
        float targetSpeed = agent.velocity.magnitude;

        // 2. 스무딩 처리 (요청사항: "천천히 내려가게")
        // currentAnimationSpeed 값을 targetSpeed 값으로 부드럽게 변경합니다.
        currentAnimationSpeed = Mathf.SmoothDamp(
            currentAnimationSpeed, // 현재 값
            targetSpeed,           // 목표 값
            ref animationVelocity, // SmoothDamp가 내부 계산에 사용하는 변수 (참조 전달)
            animationSmoothTime    // 목표에 도달하는 데 걸리는 시간
        );

        // 3. 정규화 및 애니메이터에 전달
        // (agent.speed가 0이거나 비활성화 시 0으로 나누기 방지)
        float maxSpeed = agent.speed > 0 ? agent.speed : 1f;

        // 0~1 사이 값으로 정규화 (Blend Tree 0, 0.5, 1에 맞춤)
        float normalizedSpeed = currentAnimationSpeed / maxSpeed;

        // 애니메이터에 최종 스무딩된 값(0~1)을 전달
        animator.SetFloat(speedParameterName, normalizedSpeed);
    }

    public void MoveTo(Vector3 destination)
    {
        if (agent.isActiveAndEnabled && agent.isOnNavMesh)
        {

            IsArrived = false; // "도착" 상태 해제 (이동 시작)
            agent.isStopped = false; // 에이전트 활성화 (멈췄던 상태라면 풀어줌)
            agent.destination = destination;
            currentDestination = destination;
        }
        else
        {
            agent.Warp(transform.position);
        }
    }

    public void Stop()
    {
        agent.isStopped = true; // 에이전트 즉시 정지 (강제 정지)
        IsArrived = true; // "도착" 상태로 강제 전환
        agent.ResetPath(); // 목적지 클리어
        // UpdateAnimator()가 다음 프레임에 속도 0을 감지하고 천천히 멈추게 함
    }

    public void ChangeSpeed(float targetSpeed)
    {
        agent.speed = targetSpeed;

        // 속도에 비례해서 가속도도 함께 조절 (예: 속도의 2배)
        // 이렇게 하면 속도가 빨라질 때 움직임도 같이 빠릿해집니다.
        agent.acceleration = targetSpeed * 2f;
    }


}