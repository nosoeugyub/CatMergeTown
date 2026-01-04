using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;


[System.Serializable]
public class ItemData
{
    public int id;              // 아이템 고유 ID (저장/로드 시 필수)
    public string itemName;     // 아이템 이름
    public Sprite icon;         // 아이콘 이미지
    public int maxStackAmount;  // 한 슬롯에 몇 개까지 겹쳐지는지 (도구는 1, 씨앗은 99 등)
    public ItemType type;       // 아이템 종류 (장비, 소비, 재료 등)
    [TextArea] public string description;

    public PoolType prefabType;
}



