using static GlobalEnum;

public static class FMODParameter
{

    //무기타입에 따른 무기 효과음 관련 파라미터의 레이블(string) 반환
    public static string ToWeaponTypeLabel(WeaponType weaponType)
    {
        return weaponType switch
        {
            WeaponType.Melee => "Melee",
            WeaponType.Ranged => "Ranged",
            WeaponType.AoE => "AoE",
            WeaponType.Buff => "Buff",
            _ => "None",
        };

    }
}