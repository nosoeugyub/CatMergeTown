using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// NavMeshObstacle이 Object Pool에서 재활성화될 때,
/// Carving이 누락되는 문제를 방지하기 위한 헬퍼.
/// OnEnable 시 1프레임 대기 후 Obstacle을 강제로 갱신합니다.
/// </summary>
[RequireComponent(typeof(NavMeshObstacle))]
public class NavMeshObstacleCarveRefresher : MonoBehaviour
{
    private NavMeshObstacle _obstacle;
    private Coroutine _refreshRoutine;
    private float _waitingCount = 1f;

    private void Awake()
    {
        _obstacle = GetComponent<NavMeshObstacle>();
        _obstacle.enabled = false;
    }

    private void OnEnable()
    {
        // 혹시 이전 코루틴이 남아있다면 중단
        if (_refreshRoutine != null)
            StopCoroutine(_refreshRoutine);

        _refreshRoutine = StartCoroutine(RefreshCarvingNextFrame());
    }

    private IEnumerator RefreshCarvingNextFrame()
    {
        yield return new WaitForSeconds(_waitingCount);
        yield return null; // 1프레임 대기
        if (_obstacle == null) yield break;

        // NavMeshObstacle 강제 리프레시
        _obstacle.enabled = false;
        _obstacle.enabled = true;

        _refreshRoutine = null;
    }
}
