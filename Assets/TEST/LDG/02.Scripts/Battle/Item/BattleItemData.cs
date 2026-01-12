using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public abstract class BattleItemData : ScriptableObject
{
    [field: Header("기본 정보")]
    [field: SerializeField] public int ID { get; private set; } //아이템 ID
    [field: SerializeField] public string Name { get; private set; } //아이템 이름
    [field: SerializeField] public Sprite Icon { get; private set; } //아이템 아이콘
    [field: SerializeField] public string Description { get; private set; } //아이템 설명

    [field: SerializeField] public WeaponType W_Type { get; private set; }

    //이대로 프리팹을 적용할지 안할지는 미정(단순 아이콘만 적용할수도 있음)
    [field: SerializeField] public GameObject itemPrefab { get; private set; } //아이템 프리팹 

    //추후 아이템의 가중치 값 또는 랭크 도입하여 뽑기 확률 변화시켜야함

    public int MaxLevel;

    public abstract int GetMaxLevel();

}

public enum WeaponType
{
    None =0,
    Melee = 1,
    Ranged = 2,
    AoE = 3,
    Buff = 4,
}