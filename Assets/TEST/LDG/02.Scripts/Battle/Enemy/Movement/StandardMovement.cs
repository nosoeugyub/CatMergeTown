using UnityEngine;

// 원거리 적: 가벼운 NavMeshAgent 기본 이동
public class StandardMovement : BaseEnemyMovement
{
    private bool _isArrived = true;

    protected override void Awake()
    {
        base.Awake();
        // 표준 이동 설정
        _agent.updatePosition = true;
        _agent.updateRotation = true;

        // Rigidbody가 있다면 Kinematic으로 설정하여 물리 충돌로 밀려나지 않게 함
        if (_rb != null) _rb.isKinematic = true;
    }

    protected override void Update()
    {
        // 도착 체크 로직
        if (!_isArrived && !_agent.pathPending && _agent.remainingDistance <= _agent.stoppingDistance)
        {
            _isArrived = true;
        }

        base.Update(); // 애니메이션 업데이트
    }

    public override void SetDestination(Vector3 targetPos)
    {
        _isArrived = false;
        _agent.isStopped = false;
        _agent.SetDestination(targetPos);
    }

    public override void Stop()
    {
        _agent.isStopped = true;
        _isArrived = true;
        _agent.ResetPath();
    }
}