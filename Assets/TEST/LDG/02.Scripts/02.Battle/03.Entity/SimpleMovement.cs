using UnityEngine;

//네비매쉬를 이용하여 생기는 문제가 너무 많아 단순한 물리기반 이동으로 작동하는 스크립트입니다.
public class SimpleMovement : MonoBehaviour
{
    [Header("컴포넌트 참조")]
    [SerializeField] private Animator animator;
    private Rigidbody rb;

    [Header("이동 설정")]
    public float moveSpeed = 3.0f;
    public float rotationSpeed = 10f;
    public bool IsArrived { get; private set; } = true;

    [Header("애니메이션 설정")]
    [SerializeField] private string speedParameterName = "Speed";
    [SerializeField] private float animationSmoothTime = 0.1f;
    private float currentAnimationSpeed;
    private float animationVelocity;

    [Header("겹침 방지 (Separation)")]
    [SerializeField] private float separationRadius = 0.8f;
    [SerializeField] private float separationWeight = 1f;
    [SerializeField] private LayerMask enemyLayer;

    private Vector3 targetPosition;
    private bool isStopped = true;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        // 3D 치비 스타일 캐릭터가 넘어지지 않도록 회전 고정 (Y축만 회전 가능)
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.useGravity = true;

        animator = GetComponentInChildren<Animator>();
        enemyLayer = LayerMask.GetMask("Enemy"); // "Enemy" 레이어가 존재한다고 가정
    }

    void FixedUpdate()
    {
        if (isStopped)
        {
            StopMovement();
            return;
        }

        ApplySwarmMovement();
    }

    void Update()
    {
        UpdateAnimator();
    }

    private void ApplySwarmMovement()
    {
        // 1. 플레이어를 향한 방향 벡터
        Vector3 directionToTarget = (targetPosition - transform.position);
        float distance = directionToTarget.magnitude;

        // 도착 체크 (Stopping Distance 역할)
        if (distance < 0.5f)
        {
            IsArrived = true;
            StopMovement();
            return;
        }

        Vector3 moveDir = directionToTarget.normalized;

        // 2. 주변 적들과의 분리 벡터 (겹침 방지)
        Vector3 separationDir = CalculateSeparation();

        // 3. 최종 속도 계산 (이동 + 분리)
        Vector3 combinedDir = (moveDir + separationDir * separationWeight).normalized;
        Vector3 targetVelocity = combinedDir * moveSpeed;

        // Rigidbody 속도 적용 (Y축 값은 중력 유지를 위해 보존)
        rb.velocity = new Vector3(targetVelocity.x, rb.velocity.y, targetVelocity.z);

        // 4. 부드러운 회전
        if (combinedDir != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(new Vector3(combinedDir.x, 0, combinedDir.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * rotationSpeed);
        }

        IsArrived = false;
    }

    private Vector3 CalculateSeparation()
    {
        Vector3 force = Vector3.zero;
        //Collider[] neighbors = Physics.OverlapSphere(transform.position, separationRadius, enemyLayer);

        //foreach (var n in neighbors)
        //{
        //    if (n.gameObject == gameObject) continue;
        //    Vector3 diff = transform.position - n.transform.position;
        //    // 가까울수록 더 강하게 밀쳐냄
        //    force += diff.normalized / (diff.magnitude + 0.1f);
        //}
        return force;
    }

    private void StopMovement()
    {
        // 물리 속도를 부드럽게 줄임 (마찰력 효과)
        //rb.velocity = Vector3.Lerp(rb.velocity, new Vector3(0, rb.velocity.y, 0), Time.fixedDeltaTime * 5f);
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        // 실제 물리 속도를 기반으로 애니메이션 값 계산
        float horizontalSpeed = new Vector3(rb.velocity.x, 0, rb.velocity.z).magnitude;

        currentAnimationSpeed = Mathf.SmoothDamp(
            currentAnimationSpeed,
            horizontalSpeed,
            ref animationVelocity,
            animationSmoothTime
        );

        // moveSpeed를 기준으로 0~1 정규화
        float normalizedSpeed = currentAnimationSpeed / (moveSpeed > 0 ? moveSpeed : 1f);
        animator.SetFloat(speedParameterName, normalizedSpeed);
    }

    #region Public Methods (기존 AIMovement와 동일한 인터페이스)

    public void MoveTo(Vector3 destination)
    {
        targetPosition = destination;
        isStopped = false;
        IsArrived = false;

        rb.isKinematic = false;
    }

    public void Stop()
    {
        isStopped = true;
        IsArrived = true;

        rb.isKinematic = true;
    }

    public void ChangeSpeed(float targetSpeed)
    {
        moveSpeed = targetSpeed;
    }

    #endregion
}