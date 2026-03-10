using UnityEngine;
using UnityEngine.AI;

public class HitKnockback : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private NavMeshAgent agent;

    [Header("Knockback Settings")]
    [Tooltip("기본 넉백 힘에 곱해질 보정 배율")]
    [SerializeField] private float forceMultiplier = 1.5f;

    private float _timer;
    private float _duration;
    private float _knockbackForce;
    private Vector3 _knockbackDirection;
    private bool _isKnockedBack;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (agent == null) agent = GetComponent<NavMeshAgent>();
    }

    public void Play(HitEffectData data, Vector3 hitPoint)
    {
        if (data.knockbackForce <= 0) return;

        // 1. 데이터 설정
        _duration = data.knockbackDuration;
        _timer = 0f;
        _knockbackForce = data.knockbackForce * forceMultiplier;

        // 2. 방향 계산 (공격 지점의 반대 방향)
        Vector3 pushDir = (transform.position - hitPoint).normalized;
        pushDir.y = 0;
        _knockbackDirection = pushDir;

        // 3. 컴포넌트 제어: NavMesh 중단 및 물리 활성화
        if (agent != null) agent.enabled = false;

        if (rb != null)
        {
            rb.isKinematic = false; // 물리 연산 허용
            rb.velocity = Vector3.zero; // 기존 속도 초기화
        }

        _isKnockedBack = true;
    }

    private void FixedUpdate()
    {
        if (!_isKnockedBack) return;

        _timer += Time.fixedDeltaTime;

        if (rb != null)
        {
            // 커브 없이 일정한 속도를 유지합니다.
            // 물리 공식: $$\vec{v} = \vec{direction} \times force$$
            rb.velocity = _knockbackDirection * _knockbackForce;
        }

        // 지속 시간이 지나면 정지
        if (_timer >= _duration)
        {
            StopKnockback();
        }
    }

    private void StopKnockback()
    {
        _isKnockedBack = false;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true; // 다시 키네마틱으로 전환하여 AI 제어 준비
        }

        if (agent != null)
        {
            // 가장 가까운 NavMesh 위로 위치 보정 후 복귀
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            else
            {
                agent.enabled = true;
            }
        }
    }
}