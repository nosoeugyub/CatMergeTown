//using UnityEngine;
//using UnityEngine.AI;

//public class NavMeshSeparation : MonoBehaviour
//{
//    [Header("Settings")]
//    public float separationRadius = 1.2f;
//    public float separationForce = 2.0f;
//    public LayerMask enemyLayer; // 적 레이어 설정 필요

//    [Header("Components")]
//    [SerializeField] private NavMeshAgent agent;
//    [SerializeField] private Renderer enemyRenderer;

//    private static readonly Collider[] neighborResults = new Collider[5]; // 성능을 위해 최대 5개만 검사

//    private void OnEnable()
//    {
//        // 적들끼리 서로 비키는 우선순위를 랜덤하게 주어 겹침을 원천적으로 완화
//        if (agent != null)
//            agent.avoidancePriority = Random.Range(30, 60);
//    }

//    private void Awake()
//    {
//        if (agent == null) agent = GetComponent<NavMeshAgent>();
//        enemyRenderer = GetComponentInChildren<Renderer>();

//        enemyLayer = LayerMask.NameToLayer("Enemy");

//    }

//    private void FixedUpdate()
//    {
//        // 1. 화면에 보이지 않으면 연산 중단
//        if (enemyRenderer == null || !enemyRenderer.isVisible) return;

//        ApplyNavMeshSeparation();
//    }

//    private void ApplyNavMeshSeparation()
//    {
//        Vector3 separationDir = Vector3.zero;

//        // 2. 주변 적 탐색 (GC 할당 없는 NonAlloc 방식)
//        int numNeighbors = Physics.OverlapSphereNonAlloc(transform.position, separationRadius, neighborResults, enemyLayer);

//        for (int i = 0; i < numNeighbors; i++)
//        {
//            Collider neighbor = neighborResults[i];
//            if (neighbor.gameObject == gameObject) continue;

//            Vector3 diff = transform.position - neighbor.transform.position;
//            float distance = diff.magnitude;

//            if (distance > 0 && distance < separationRadius)
//            {
//                // 거리가 가까울수록 더 강하게 밀어내도록 가중치 계산
//                separationDir += diff.normalized / distance;
//            }
//        }

//        // 3. NavMeshAgent.Move를 사용하여 안전하게 밀어내기 적용
//        if (separationDir != Vector3.zero)
//        {
//            // 에이전트의 현재 경로 이동과는 별개로 '밀어내기' 벡터만큼만 이동시킴
//            // deltaTime을 곱해 부드럽게 적용
//            Vector3 moveDelta = separationDir.normalized * separationForce * Time.deltaTime;

//            // NavMeshAgent.Move는 에이전트가 NavMesh 영역 밖으로 나가지 않게 보정해줍니다.
//            agent.Move(moveDelta);
//        }
//    }

//    // 오브젝트 풀링을 사용하는 경우 가시성 이벤트 최적화
//    private void OnBecameVisible() { enabled = true; }
//    private void OnBecameInvisible() { enabled = false; }
//}