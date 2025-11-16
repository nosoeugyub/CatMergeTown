using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class AIInteraction : MonoBehaviour
{
    private List<IInteractable> interactablesInRange = new List<IInteractable>();
    private Character _owner;

    private void Awake()
    {
        _owner = GetComponent<Character>();
    }

    /// <summary>
    /// 현재 상호작용 가능한 가장 좋은 대상을 찾습니다.
    /// 1순위: Priority(우선순위)가 높은 순서
    /// 2순위: 거리가 가까운 순서
    /// </summary>
    public IInteractable GetBestInteractable()
    {
        CleanUpInteractablesList(); // 리스트 정리 함수 호출
        if (interactablesInRange.Count == 0) return null;

        return interactablesInRange
            .Where(x => x.GetAction() != null)
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => Vector3.Distance(_owner.transform.position, (x as MonoBehaviour).transform.position))
            .FirstOrDefault();
    }

    /// <summary>
    /// 리스트를 거꾸로 순회하며 null이거나 비활성화된 항목을 안전하게 제거합니다.
    /// </summary>
    private void CleanUpInteractablesList()
    {

        // 리스트를 뒤에서부터 앞으로 순회해야, 제거 시 인덱스가 꼬이지 않습니다.
        for (int i = interactablesInRange.Count - 1; i >= 0; i--)
        {
            // (item as MonoBehaviour) == null 체크는 파괴된 오브젝트(fake null)와 진짜 null을 모두 걸러냅니다.
            if ((interactablesInRange[i] as MonoBehaviour) == null || !(interactablesInRange[i] as MonoBehaviour).gameObject.activeInHierarchy)
            {
                interactablesInRange.RemoveAt(i);
            }
        }
    }

    public List<IInteractable> GetValidInteractablesInRange()
    {
        CleanUpInteractablesList(); // 리스트 정리 함수 호출
        if (interactablesInRange.Count == 0) return new List<IInteractable>();

        return interactablesInRange
            .Where(x => x.GetAction() != null)
            .ToList();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<IInteractable>(out var interactable))
        {
            if (!interactablesInRange.Contains(interactable))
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
}
