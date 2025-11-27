using UnityEngine;
using UnityEngine.AI;
using static Utill_Standard;


//기존의 AI무브먼트 클래스에서 네비 매쉬 기능을 비활성화 활성화를 좀 더 자유롭게 사용가능하도록 설정하고
//근거리의 적들이 Steering Behaviour 동작을 수행할 수 있도록 물리로 이동하도록 기능을 좀 수정한 무브먼트 클래스 입니다.
//다만 계산이 많이 필요하기 때문에 모든 적에 넣기에는 무리가 있기 때문에 최적화가 필요하며 현재는 특정 상태의 적들만 계산을 실행해주고 나머지는 네비매쉬로만 이동을 시킬 예정입니다.

[RequireComponent(typeof(Rigidbody))]
public class SteeringMovement : BaseEnemyMovement
{
    [Header("Speed Settings")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float rotationSpeed = 10f;

    [SerializeField] private float orbitDistanceThreshold = 2.0f; //해당 거리보다 더 가까우면 튕겨냄(뒤로감)



    protected override void Awake()
    {
        base.Awake();

        // 1. 자동 이동 비활성화 (수동 제어)
        _agent.updatePosition = false;
        _agent.updateRotation = false;

        _rb.isKinematic = false;
        _rb.useGravity = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate; // 부드러운 이동
    }

    private void OnEnable()
    {
        _rb.velocity = vector3zero;
        _rb.angularVelocity = vector3zero;

        if (_agent.Warp(transform.position))
        {
            _agent.isStopped = false;
            _agent.updatePosition = false;
            _agent.updateRotation = false;
        }
    }

    public override void SetDestination(Vector3 targetPos)
    {
        // 네비매쉬 경로는 계속 갱신해주어야 SteeringTarget을 알 수 있음
        if (_agent.isOnNavMesh)
        {
            Debug.Log(targetPos + " , 현재위치 : " + transform.position );
            _agent.SetDestination(targetPos);
        }
    }
    public override void Stop()
    {
        _agent.isStopped = true;
        _rb.velocity = vector3zero;
    }

    public override void SetTacticalTarget(Transform target, bool canAttack)
    {

        _agent.nextPosition = transform.position;

        RigidBodyMove(CalculatedMoveDirection(target, canAttack).normalized);
    }



    public Vector3 CalculatedMoveDirection(Transform target, bool canAttack)
    {
        //if (!_agent.isOnNavMesh || _agent.pathPending ||
        //!_agent.hasPath || float.IsInfinity(_agent.destination.x))
        //{
        //    Debug.Log("문제");
        //    return vector3zero; // 계산이 안 끝났으면 움직이지 않음
        //}


        if (target != null)
        {
            //네비매쉬 방향
            Vector3 pathDirection = (target.transform.position - transform.position).normalized;
            //Debug.Log(_agent.steeringTarget);


            
            //계산한 방향(포물선 이동)
            Vector3 steeringDirection = CalculateSteeringDirection(target, canAttack);

            Vector3 weightVelocity; //최종 방향

            if(canAttack)
            {
                //공격 가능 상태의 적 네비매쉬 기반 이동
                weightVelocity = (pathDirection * 2f) + (steeringDirection * 0.2f);
            }
            else
            {
                //공격 대기 상태의 적 물리적으로 이동
                weightVelocity = (pathDirection * 0.5f) + (steeringDirection * 1.5f);
            }


            return weightVelocity;

        }

        return vector3zero;

    }

    private Vector3 CalculateSteeringDirection(Transform target, bool canAttack)
    {
        // 1. 내 구역의 이상적인 목표 위치 (예: 플레이어의 왼쪽)
        Vector3 idealPos = target.position;

        // 2. 목표까지의 직선 벡터 (기존 Seek)
        Vector3 toIdeal = (idealPos - transform.position).normalized;

        // 플레이어 기준 나의 현재 방향
        Vector3 toPlayer = (target.position - transform.position);
        float distToPlayer = toPlayer.magnitude;
        Vector3 dirToPlayer = toPlayer / distToPlayer;

        // 플레이어 기준 목표 지점의 방향
        Vector3 dirToIdealFromPlayer = (idealPos - target.position).normalized;

        // 나와 목표 지점 사이의 각도 차이 (내적)
        // 1.0에 가까우면 같은 방향, -1.0에 가까우면 반대 방향(플레이어 건너편)
        float angleDot = Vector3.Dot(dirToPlayer, -dirToIdealFromPlayer);


        float effectiveThreshold;

        if (canAttack)
        {
            if (distToPlayer < orbitDistanceThreshold-1)
                return Vector3.zero;

            return toPlayer.normalized;
        }
        else
        {
            // [대기자] 설정된 거리(3m) 근처에 오면 회전하여 접근 차단
            effectiveThreshold = orbitDistanceThreshold;
        }


        // [조건] 내가 목표 지점과 멀리 떨어져 있거나(반대편), 플레이어와 너무 가까우면 -> 회전 힘 적용
        if (angleDot < 0.8f || distToPlayer < orbitDistanceThreshold)
        {
            // 1. 회전 축(Up)을 기준으로 접선 벡터(Tangent) 구하기
            // (플레이어 주위를 도는 방향)
            Vector3 tangentDir = Vector3.Cross(dirToPlayer, Vector3.up).normalized;

            // 2. 왼쪽으로 돌지 오른쪽으로 돌지 결정
            // 목표 지점이 내 오른쪽에 있으면 오른쪽(1), 아니면 왼쪽(-1)
            // (내 위치에서 목표 위치로 가는 방향과 접선 벡터의 내적으로 판별)
            float turnDirection = Vector3.Dot(toIdeal, tangentDir) > 0 ? 1f : -1f;

            // 3. 최종 회전 벡터 (접선 방향 * 회전 방향)
            Vector3 orbitForce = tangentDir * turnDirection;

            // 공격자는 회전 힘을 약하게(0.5), 대기자는 강하게(0.8) 적용
            float strength = canAttack ? 0.5f : 0.8f;

            // 기존 직선 힘(toIdeal)과 회전 힘(orbitForce)을 섞음 (Slerp)
            // 플레이어와 가까울수록 회전 힘을 더 강하게 줌
            float blendFactor = Mathf.Clamp01((effectiveThreshold - distToPlayer) / effectiveThreshold);

            // 직선으로 가려는 힘 + 옆으로 돌려는 힘 합성
            return Vector3.Slerp(toIdeal, orbitForce, blendFactor * strength).normalized;
        }

        return toIdeal;
    }

    public void RigidBodyMove(Vector3 direction)
    {
        Vector3 lookDirection = direction;
        lookDirection.y = 0;

        if (lookDirection.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.fixedDeltaTime * rotationSpeed);
        }

        Vector3 targetVelocity = direction * moveSpeed;
        targetVelocity.y = _rb.velocity.y;

        _rb.velocity = targetVelocity;


    }

}