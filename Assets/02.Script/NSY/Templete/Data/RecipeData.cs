// RecipeData.cs
using UnityEngine;
using System.Collections.Generic;

// ItemData 스크립트가 프로젝트에 있어야 합니다.
public class RecipeData 
{
    [Header("Crafting Recipe")]
    public List<ItemQuantity> requiredItems; // 필요한 재료 목록
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa resultItem;              // 결과물
    public float craftingTime = 3f;          // 제작 시간
}

// 필요한 아이템과 개수를 묶어서 관리하기 위한 작은 클래스
[System.Serializable]
public class ItemQuantity
{
    public itemdataaaaaaaaaaaaaaaaaaaaaaaaaa item;
    public int count;
}