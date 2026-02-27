using UnityEngine;
using UnityEngine.AI;

public class HitKnockback : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private NavMeshAgent agent;

    private float _timer;
    private bool _isKnockedBack;

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (agent == null) agent = GetComponent<NavMeshAgent>();
    }

    //private void OnDisable() => StopKnockback();

    public void Play(HitEffectData data, Vector3 hitDirection)
    {
        // 넉백 데이터가 없거나 0이면 실행 안 함
        if (data.knockbackForce <= 0) return;

        _timer = data.knockbackDuration;

        // 상태 전환: NavMesh 끄기 -> 물리 켜기
        if (agent != null) agent.enabled = false;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero; // 기존 힘 초기화

            // 넉백 방향 계산 (자신이 보는 방향의 반대 or 타격의 반대 등 상황에 맞춰 조정)
            // 여기서는 원본 코드대로 자신의 뒤쪽으로 설정
            Vector3 forceDir = -transform.forward;
            rb.AddForce(forceDir * data.knockbackForce, ForceMode.Impulse);
        }

        _isKnockedBack = true;
    }

    private void Update()
    {
        if (!_isKnockedBack) return;

        _timer -= Time.deltaTime;

        if (_timer <= 0f)
        {
            StopKnockback();
        }
    }

    private void StopKnockback()
    {
        _isKnockedBack = false;

        // 물리 끄기
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // NavMesh 복귀
        if (agent != null)
        {
            // 가까운 NavMesh 위치 찾기
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                agent.enabled = true;
                agent.Warp(hit.position);
            }
            else
            {
                // 못 찾았을 때의 예외처리 (강제 활성화)
                agent.enabled = true;
            }
        }

        // 컨트롤러에게 "나 넉백 끝났어"라고 알려주면 더 완벽함 (우선순위 초기화 등)
        // GetComponent<HitReactionController>()?.ResetPriority(); 
    }
}