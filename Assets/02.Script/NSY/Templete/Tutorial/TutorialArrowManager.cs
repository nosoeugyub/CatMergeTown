using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Utill_Eum;

public class TutorialArrowManager : MonoBehaviour
{
    public GameObject arrowPrefab; // 화살표 프리팹 (Inspector에서 할당)
    public Transform player;       // 플레이어 (Inspector 또는 Find로 할당)

    [Header("튜토리얼 거리")]
    public float switchDistance = 10f; // 플레이어/목표물 부착 전환 거리

    [Header("플레이어와 화살표의 일정거리")]
    public float followDistance;

    private GameObject currentArrow;
    private TutorialTarget currentTarget;

    [Header("플레이어기준 화살표 위치")]
    public Vector3 ArrowPos;


    public TutorialTarget[] targets;

    public float arrowMoveSpeed = 5f;
    void Start()
    {
        if (player == null)
        {
            // (임시) Player 태그로 플레이어 찾기
            player = GameObject.FindGameObjectWithTag("Player").transform;
        }

        // 튜토리얼이 시작/변경될 때 호출
        TutorialManager.OnTutorialStarted += SetupArrowForTutorial;
        // 모든 튜토리얼이 끝나면 화살표 제거
        TutorialManager.OnAllTutorialsCompleted += ClearArrow;
    }

    void OnDisable()
    {
        TutorialManager.OnTutorialStarted -= SetupArrowForTutorial;
        TutorialManager.OnAllTutorialsCompleted -= ClearArrow;
    }

    private void SetupArrowForTutorial(TutorialData data)
    {
        ClearArrow(); // 이전 화살표가 있다면 제거

        // 현재 튜토리얼이 "SpawnArrow" 옵션을 가지고 있는지 확인
        if (data.TutorialStartOptions != null && data.TutorialStartOptions.Contains(StartOptionType.SpawnArrow))
        {
            // 목표물 찾기 (CameraDirector와 동일한 로직)
            currentTarget = FindTutorialTarget(data.Condition);

            if (currentTarget != null)
            {
                Debug.Log($"[ArrowManager] {currentTarget.Condition}을(를) 가리키는 화살표 생성.");
                currentArrow = Instantiate(arrowPrefab);
                // Update에서 위치/회전 처리 시작
            }
        }
    }

    private void ClearArrow()
    {
        if (currentArrow != null)
        {
            Destroy(currentArrow);
            currentArrow = null;
        }
        currentTarget = null;
    }

    private TutorialTarget FindTutorialTarget(TutorialCondition condition)
    {
        // (CameraDirector의 FindTutorialTarget 메서드와 동일)
        foreach (var target in targets)
        {
            if (target.Condition == condition) return target;
        }
        return null;
    }

    void LateUpdate()
    {
        // 화살표나 타겟, 플레이어가 없으면 아무것도 안 함
        if (currentArrow == null || currentTarget == null || player == null)
        {
            return;
        }

        // ⭐️ 부모-자식 관계를 아예 사용하지 않도록 항상 null로 설정합니다.
        // 이렇게 하면 플레이어의 회전에 절대 영향을 받지 않습니다.
        currentArrow.transform.SetParent(null);

        float distance = Vector3.Distance(player.position, currentTarget.transform.position);

        if (distance > switchDistance)
        {
            // --- 상태 1: 거리가 멀 때 (플레이어 추적) ---

            Vector3 dirToTarget = (currentTarget.transform.position - player.position).normalized;

            // 1. 목표 위치 계산 (플레이어 기준 튜토리얼 방향)
            Vector3 targetWorldPos = player.position + dirToTarget * followDistance + ArrowPos;

            // 2. 🔹 부드럽게 위치 이동 (Slerp 대신 Lerp가 위치 이동에는 더 적합합니다)
            currentArrow.transform.position = Vector3.Lerp(
                currentArrow.transform.position,
                targetWorldPos,
                Time.deltaTime * arrowMoveSpeed
            );

            Quaternion lookRot = Quaternion.LookRotation(dirToTarget, Vector3.up);

            // 쿼터니언 → 오일러 변환 후 X축만 -90으로 교체
            Vector3 euler = lookRot.eulerAngles;
            euler.x = -90f;

            // 다시 쿼터니언으로 변환
            lookRot = Quaternion.Euler(euler);

            currentArrow.transform.rotation = Quaternion.Slerp(
                currentArrow.transform.rotation,
                lookRot,
                Time.deltaTime * arrowMoveSpeed
            );
        }
        else
        {
            // --- 상태 2: 거리가 가까울 때 (목표물 위에 고정) ---

            // 1. 🔹 Y축으로 살짝 위아래로 떠오르게 하는 로직
            float floatHeight = 0.25f;  // 위아래로 움직일 거리 (amplitude)
            float floatSpeed = 2f;    // 진동 속도

            Vector3 targetWorldPos = currentTarget.transform.position +
                                     currentTarget.ArrowSpawnTutorialOffset +
                                     new Vector3(0, Mathf.Sin(Time.time * floatSpeed) * floatHeight, 0);

           

            // 2. 🔹 부드럽게 위치 이동
            // (멀리 있다가 가까워졌을 때 텔레포트하지 않고 부드럽게 이동)
            currentArrow.transform.position = Vector3.Lerp(
                currentArrow.transform.position,
                targetWorldPos,
                Time.deltaTime * arrowMoveSpeed
            );

            // 3. ⭐️ [신규] 목표물을 "아래로" 가리키도록 회전 고정
            // (가까울 때는 항상 아래를 보도록 고정 회전값 설정)
            // (이 각도는 화살표 프리팹의 기본 방향에 따라 90, 0, 0 또는 -90, 0, 0 등일 수 있습니다)
            Quaternion targetRotation = Quaternion.Euler(0f, 90f, 0f); // 예: X축으로 90도 꺾어 아래를 보게 함

            currentArrow.transform.rotation = Quaternion.Slerp(
                currentArrow.transform.rotation,
                targetRotation,
                Time.deltaTime * arrowMoveSpeed
            );
        }
    }
}