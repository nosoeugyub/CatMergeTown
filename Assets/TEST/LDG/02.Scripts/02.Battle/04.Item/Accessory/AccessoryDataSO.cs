using UnityEngine;
using RPGStatSystem;

[CreateAssetMenu(menuName = "Item")]
public class AccessoryDataSO : BattleItemData
{
    //사이즈, 

    //장신구 스텟(뭘 증가시킬건지) 아직 데이터 X
    public Stat stat;
    
   

    public override int GetMaxLevel()
    {
        return 0;
    }
}