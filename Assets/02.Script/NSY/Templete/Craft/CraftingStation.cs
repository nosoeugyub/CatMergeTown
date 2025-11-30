// CraftingStation.cs
using UnityEngine;

public class CraftingStation : MonoBehaviour, IInteractable
{
    [SerializeField] private RecipeData recipe; // 이 제작대가 만들 수 있는 아이템의 레시피

    // 결과물이 놓일 위치
    [SerializeField] private Transform resultSlot;

    private itemdataaaaaaaaaaaaaaaaaaaaaaaaaa resultItemOnStation = null; // 제작대 위에 놓인 결과물
    private bool isCrafting = false;

    // IInteractable 구현
    public int Priority => 10; // 제작대는 우선순위가 높음

    public InteractionAction GetAction()
    {
        // 플레이어가 필요한 재료를 가지고 있고, 제작대가 비어있을 때 -> CraftAction 제공


        // 제작대 위에 결과물이 있을 때 -> PickupAction 제공 (PickupAction은 별도 구현 필요)
        if (resultItemOnStation != null && !isCrafting)
        {
            // return new PickupAction(resultItemOnStation, resultSlot.gameObject);
        }

        return null; // 그 외의 경우에는 상호작용할 액션이 없음
    }

    // CraftAction이 호출할 함수들
    public void OnCraftingStart()
    {
        isCrafting = true;
        // 여기에 제작대 애니메이션, 파티클, 사운드 시작 로직
        Debug.Log($"{name}이(가) 제작을 시작합니다...");
    }

    public void OnCraftingComplete(itemdataaaaaaaaaaaaaaaaaaaaaaaaaa resultItem)
    {
        isCrafting = false;
        resultItemOnStation = resultItem;

        // 결과물 프리팹을 resultSlot 위치에 생성
        //var pooledObj = ObjectPoolManager.Instance.GetPool<ItemHolder>(resultItem.prefabType).Get();
        var pooledObj = ObjectPool.Instance.GetObjectFromPool(resultItem.prefabType.ToString());

        pooledObj.transform.position = resultSlot.position;
        pooledObj.transform.rotation = resultSlot.rotation;

        pooledObj.SetActive(true);
    }

    public bool Interact(GameObject actor)
    {
        throw new System.NotImplementedException();
    }
}

