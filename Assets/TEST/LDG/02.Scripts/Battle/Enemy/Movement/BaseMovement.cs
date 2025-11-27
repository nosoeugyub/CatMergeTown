using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public abstract class BaseEnemyMovement : MonoBehaviour
{
    protected NavMeshAgent _agent;
    protected Animator _animator;
    protected Rigidbody _rb; // 선택적 사용 (근거리에만 필수)

    [Header("Base Settings")]
    [SerializeField] protected string speedParameterName = "Speed";
    [SerializeField] protected float animationSmoothTime = 0.1f;

    protected float _currentAnimationSpeed;
    protected float _animationVelocity;

    protected virtual void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _animator = GetComponentInChildren<Animator>();
        _rb = GetComponent<Rigidbody>(); // 없을 수도 있음 (null 체크 필요)
    }

    protected virtual void Update()
    {
        UpdateAnimation();
    }

    // 자식들이 각자 방식대로 구현해야 할 추상 메서드
    public abstract void SetDestination(Vector3 targetPos);
    public abstract void Stop();

    // 근거리 적을 위한 추가 메서드 (원거리는 무시하거나 비워둠)
    public virtual void SetTacticalTarget(Transform target, bool canAttack) { }

    protected void UpdateAnimation()
    {
        if (_animator == null) return;

        // 실제 속도 구하기 (Rigidbody가 있으면 RB속도, 없으면 Agent속도 사용)
        float currentVelocity = (_rb != null && !_rb.isKinematic) ? _rb.velocity.magnitude : _agent.velocity.magnitude;
        float maxSpeed = _agent.speed > 0 ? _agent.speed : 4f;

        // SmoothDamp로 부드럽게 변경
        _currentAnimationSpeed = Mathf.SmoothDamp(
            _currentAnimationSpeed,
            currentVelocity,
            ref _animationVelocity,
            animationSmoothTime
        );

        _animator.SetFloat(speedParameterName, _currentAnimationSpeed / maxSpeed);
    }
}