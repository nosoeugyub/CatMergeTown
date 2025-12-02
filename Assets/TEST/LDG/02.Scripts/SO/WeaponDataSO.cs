using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewWeaponData", menuName = "BattleData/Weapon Data")]
public class WeaponDataSO : ScriptableObject
{
    [field: Header("기본 정보")]
    [field: SerializeField] public string WeaponName { get; private set; } // 무기 이름
    [field: SerializeField] public Sprite Icon { get; private set; } //무기 아이콘
    [field: SerializeField] public string ProjectileName { get; private set; } //투사체 이름

    [field: Header("진화 정보")]
    [field: SerializeField] public WeaponDataSO EvolutionWeapon { get; private set; }

    [field: Header("레벨별 성장 스탯")]
    [SerializeField] private List<WeaponStat> statsPerLevel;

    public int MaxLevel => statsPerLevel != null ? statsPerLevel.Count : 0;

    public WeaponStat GetStat(int level =0)
    {
        if (statsPerLevel == null || statsPerLevel.Count == 0) return null;
        int index = Mathf.Clamp(level, 0, statsPerLevel.Count - 1);
        return statsPerLevel[index];
    }
}