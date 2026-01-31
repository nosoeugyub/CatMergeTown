using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "NewWeaponData", menuName = "BattleData/Weapon Data")]
public class WeaponDataSO : BattleItemData
{
    [field: SerializeField] public string ProjectileName { get; private set; } //투사체 이름

    [field: Header("진화 정보")]
    [field: SerializeField] public WeaponDataSO EvolutionWeapon { get; private set; }

    [field: Header("피격 시 연출 데이터")]
    [field: SerializeField] public HitEffectData hitEffectData { get; private set; }



    [field: Header("레벨별 성장 스탯")]
    [SerializeField] private List<WeaponStat> statsPerLevel;

    //[field: Header("무기 효과음")]
    //[field: SerializeField] public  EvolutionWeapon { get; private set; }


    public WeaponStat GetStat(int level =0)
    {
        if (statsPerLevel == null || statsPerLevel.Count == 0) return null;
        int index = Mathf.Clamp(level, 0, statsPerLevel.Count - 1);
        return statsPerLevel[index];
    }

    public override int GetMaxLevel()
    {
        return statsPerLevel != null ? statsPerLevel.Count : 0;
    }
}