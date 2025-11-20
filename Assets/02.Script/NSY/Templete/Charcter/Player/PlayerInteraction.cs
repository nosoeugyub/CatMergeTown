using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class PlayerInteraction : MonoBehaviour
{
    private Character owner;
    private List<IInteractable> interactablesInRange = new List<IInteractable>();
    private List<IInteractable> _validInteractables = new List<IInteractable>();

    // 1. 상호작용 범위를 결정하는 콜라이더 참조
    [Header("Interaction Range Settings")]
    [Tooltip("상호작용 범위를 담당하는 SphereCollider")]
    [SerializeField] private CapsuleCollider interactionTrigger;
    // 2. 기본 범위를 저장할 변수
    private float baseInteractionRadius = 1;

    private void Awake()
    {
        owner = GetComponent<Character>();
    }

    private void Start()
    {
        StartCoroutine(UpdateValidInteractablesRoutine(0.1f)); // 0.1초마다 실행
    }

    private IEnumerator UpdateValidInteractablesRoutine(float interval)
    {
        while (true)
        {
            yield return new WaitForSeconds(interval);

            CleanUpInteractablesList();
            _validInteractables.Clear();
            foreach (var interactable in interactablesInRange)
            {
                // 여전히 여기서 new HarvestAction()이 생성됨 (GC 부하 유발)
                if (interactable.GetAction() != null)
                {
                    _validInteractables.Add(interactable);
                }
            }
        }
    }

    public IInteractable GetBestInteractable()
    {
        if (_validInteractables.Count == 0) return null;

        IInteractable bestTarget = null;
        int highestPriority = int.MinValue;
        float bestDistance = float.MaxValue;

        var groupedByPriority = _validInteractables.GroupBy(x => x.Priority).OrderByDescending(g => g.Key);

        foreach (var group in groupedByPriority)
        {
            bestTarget = null;
            bestDistance = float.MaxValue;

            foreach (var interactable in group)
            {
                // 💡 1. 실행 가능성 필터링을 위해 GetAction() 호출 (GC 부하 유발)
                InteractionAction action = interactable.GetAction();
                if (action == null) continue;

                bool canStartAction = false;

                if (action is PickupAction)
                {
                    // 💡 수정: 쿨다운이 없으므로 항상 true
                    canStartAction = true;
                }
                else if (interactable is FruitTree) // HarvestAction (그룹 수확 트리거)
                {
                    // Harvest: 이동 중에도 시작 가능 (PlayerController 로직에 의해)
                    canStartAction = true;
                }
                else
                {
                    // 기타 모든 액션: 이동 중이 아닐 때만 시작 가능
                }

                // 2. 실제로 시작할 수 있는 Action만 우선순위 및 거리 비교를 진행합니다.
                if (canStartAction)
                {
                    float distance = Vector3.Distance(owner.transform.position, (interactable as MonoBehaviour).transform.position);

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestTarget = interactable;
                    }
                }
            }

            // 3. 현재 우선순위 그룹에서 실행 가능한 타겟을 찾았다면 반환
            if (bestTarget != null)
            {
                return bestTarget;
            }
        }

        return null;
    }

    public List<IInteractable> GetValidInteractablesInRange()
    {
        return _validInteractables;
    }

    private void CleanUpInteractablesList()
    {
        for (int i = interactablesInRange.Count - 1; i >= 0; i--)
        {
            if ((interactablesInRange[i] as MonoBehaviour) == null || !(interactablesInRange[i] as MonoBehaviour).gameObject.activeInHierarchy)
            {
                interactablesInRange.RemoveAt(i);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<IInteractable>(out var interactable) && !interactablesInRange.Contains(interactable))
        {
            interactablesInRange.Add(interactable);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<IInteractable>(out var interactable))
        {
            interactablesInRange.Remove(interactable);
        }
    }

    /// <summary>
    /// 장착된 도구에 따라 상호작용 범위를 조절합니다.
    /// </summary>
    /// <param name="tool">새로 장착한 도구 (없으면 null)</param>
    public void UpdateInteractionRange(IPlayerable tool)
    {
        if (interactionTrigger == null) return;

        if (tool != null && tool.InteractionRange > 0)
        {
            // 도구가 커스텀 범위를 가지고 있다면 해당 범위로 설정
            interactionTrigger.radius = tool.InteractionRange;
        }
        else
        {
            // 도구가 없거나 커스텀 범위가 0 이하면 기본 범위로 복원
            interactionTrigger.radius = baseInteractionRadius;
        }
    }
}