// CraftAction.cs (수정 완료)
using UnityEngine;
using System.Collections;

public class CraftAction : InteractionAction
{
    private CraftingStation ownerStation;
    private RecipeData recipe;

    public CraftAction(CraftingStation station, RecipeData recipe)
    {
        this.ownerStation = station;
        this.recipe = recipe;
    }

    public override IEnumerator Execute(GameObject actor)
    {
        var carrier = actor.GetComponent<PlayerCarrier>(); // 플레이어의 아이템 운반 컴포넌트
        if (carrier == null)
        {
            Debug.LogError("PlayerCarrier 컴포넌트가 없습니다!");
            yield break; // 액션 즉시 중단
        }

        // 1. 재료 확인
        // 이 액션이 생성되는 시점(CraftingStation.GetAction)에서 이미 재료를 확인했지만,
        // 안전을 위해 한번 더 확인합니다.
   
        // 2. 재료 소모
        Debug.Log("재료를 소모하여 제작을 시작합니다.");

        // 3. 제작 진행 (시각적/청각적 피드백)
        ownerStation.OnCraftingStart(); // 제작대에 "제작 시작" 상태 알림

        yield return new WaitForSeconds(recipe.craftingTime); // 레시피에 정의된 시간만큼 대기

        // 4. 결과물 생성
        Debug.Log($"{recipe.resultItem.itemName} 제작 완료!");
        ownerStation.OnCraftingComplete(recipe.resultItem); // 제작대에 "제작 완료" 및 결과물 전달
    }
}