using UnityEngine;

[ExecuteAlways]
public class WorkerMovePath : MonoBehaviour
{
    [SerializeField] private Transform[] _paths;
    [SerializeField] private float sphereRadius = 0.2f;
    [SerializeField] private float boxSize = 0.35f;

    private void OnDrawGizmos()
    {
        if (_paths == null || _paths.Length < 2)
            return;

        // 경로 라인
        Gizmos.color = Color.yellow;
        for (int i = 0; i < _paths.Length - 1; i++)
        {
            if (_paths[i] != null && _paths[i + 1] != null)
                Gizmos.DrawLine(_paths[i].position, _paths[i + 1].position);
        }

        // 노드 표시
        for (int i = 0; i < _paths.Length; i++)
        {
            Transform point = _paths[i];
            if (point == null) continue;

            if (i == 0)
            {
                Gizmos.color = Color.green; // 시작
                Gizmos.DrawCube(point.position, Vector3.one * boxSize);
            }
            else if (i == _paths.Length - 1)
            {
                Gizmos.color = Color.red; // 끝
                Gizmos.DrawCube(point.position, Vector3.one * boxSize);
            }
            else
            {
                Gizmos.color = Color.white; // 중간
                Gizmos.DrawSphere(point.position, sphereRadius);
            }
        }
    }
}
