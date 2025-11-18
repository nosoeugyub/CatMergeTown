using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;


public class tttttttttttttttttttttttttttttt : MonoBehaviour
{
    private NavMeshAgent _agent;
    private float _moveSpeed;

    private Character _character;
    private Coroutine _coroutine;

    public bool IsMove => _agent != null && _agent.isStopped == false;

    private void Awake()
    {
        _character = GetComponent<Character>();
        _agent = GetComponent<NavMeshAgent>();
        _moveSpeed = _character.moveSpeed;
    }

    public void StopMove()
    {
        if (_coroutine != null) StopCoroutine(_coroutine);
        _coroutine = null;
        _agent.isStopped = true;
    }

    public void Move(Vector3 destination, Action OnComplete = null)
    {
        if (_coroutine != null) StopCoroutine(_coroutine);
        _coroutine = StartCoroutine(MoveTo(destination, OnComplete: OnComplete));
    }
    public void SetMoveSpeed(float speed)
    {
        _moveSpeed = speed;
        _agent.speed = _moveSpeed;
    }

    /// <summary>
    /// NavMeshAgent를 이용한 이동 함수
    /// (InteractionAction에서 이 함수를 호출해서 이동 제어)
    /// </summary>
    private IEnumerator MoveTo(Vector3 destination, float stopDistance = 0.02f, Action OnComplete = null)
    {
        _agent.isStopped = false;
        _agent.SetDestination(destination);
        _agent.speed = _moveSpeed;

        // Path 계산 대기
        yield return new WaitUntil(() => !_agent.pathPending);

        if (_agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            Debug.LogWarning("Invalid path to destination!");
            _agent.isStopped = true;
            OnComplete?.Invoke();
            yield break;
        }

        // 목적지까지 이동
        while (true)
        {
            if (_agent == null || !_agent.isActiveAndEnabled || !_agent.isOnNavMesh)
                break;

            // 도착 여부 체크
            if (!_agent.pathPending && _agent.remainingDistance <= stopDistance)
                break;

            yield return null; // 한 프레임 기다리면서 자연스럽게 이동
        }

        _agent.isStopped = true;
        OnComplete?.Invoke();
    }

    /// <summary>
    /// NavMeshAgent가 목적지에 도달했는지 확인
    /// </summary>
    /// <returns>도착 여부</returns>
    private bool HasReachedDestination()
    {
        // 만약을 대비해 여기서도 한 번 더 체크
        if (_agent == null || !_agent.isOnNavMesh)
        {
            return true; // 이동할 수 없는 상태이므로, 도착한 것으로 간주하여 루프를 끝냅니다.
        }

        // 기존 도착 판정 로직
        return !_agent.pathPending &&
               _agent.remainingDistance <= _agent.stoppingDistance &&
               (!_agent.hasPath || _agent.velocity.sqrMagnitude == 0f);
    }
}
