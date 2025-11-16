using ALBUSDEV;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class Utill_Standard : MonoBehaviour
{
    public static readonly WaitForSeconds WaitForSec0_1 = new WaitForSeconds(0.1f);
    public static readonly WaitForSeconds WaitForSec0_2 = new WaitForSeconds(0.2f);
    public static readonly WaitForSeconds WaitForSec0_3 = new WaitForSeconds(0.3f);
    public static readonly WaitForSeconds WaitForSec0_4 = new WaitForSeconds(0.4f);
    public static readonly WaitForSeconds WaitForSec0_5 = new WaitForSeconds(0.5f);
    public static readonly WaitForSeconds WaitForSec0_6 = new WaitForSeconds(0.6f);
    public static readonly WaitForSeconds WaitForSec0_7 = new WaitForSeconds(0.7f);
    public static readonly WaitForSeconds WaitForSec1 = new WaitForSeconds(1f);

    public static readonly Vector3 vector3one = Vector3.one;
    public static readonly Vector3 vector3zero = Vector3.zero;

    public static readonly Vector2 vector2one = Vector2.one;
    public static readonly Vector2 vector2zero = Vector2.zero;



    public static Sprite Get_SpriteNameIcon(string Name , bool _noicon = false)
    {
        string icon = "Icon_";

        Sprite tempsprite = null;

        if (_noicon== false)
        {
            tempsprite = ResourcesPoolingManager.Instance.GetSprite(icon + Name);
        }
        else
        {
            tempsprite = ResourcesPoolingManager.Instance.GetSprite(Name);
        }
        return tempsprite;
    }

    //재화 계산을위한 pooltype변환
    public static readonly Dictionary<PoolType, CurrencyType> _poolToCurrencyMap = new Dictionary<PoolType, CurrencyType>
{
    { PoolType.Apple, CurrencyType.Apple },
    { PoolType.Strawberry, CurrencyType.Strawberry },
    { PoolType.Blueberry, CurrencyType.Blueberry },
    { PoolType.Lemon, CurrencyType.Lemon },
    { PoolType.Coconut, CurrencyType.Coconut },
    { PoolType.AppleJuice, CurrencyType.AppleJuice },
    { PoolType.StrawberryJuice, CurrencyType.StrawberryJuice },
    { PoolType.BlueberryJuice, CurrencyType.BlueberryJuice },
    { PoolType.CoconutJuice, CurrencyType.CoconutJuice },
    { PoolType.LemonJucie, CurrencyType.LemonJuice } 
};

    public static readonly Dictionary<missionClearCondition_Target, PoolType> _poolToMissionMap = new Dictionary<missionClearCondition_Target, PoolType>
{
    { missionClearCondition_Target.Apple, PoolType.AppleJuice },
    { missionClearCondition_Target.Strawberry, PoolType.StrawberryJuice },
    { missionClearCondition_Target.Blueberry, PoolType.BlueberryJuice },
    { missionClearCondition_Target.Lemon, PoolType.LemonJucie },
    { missionClearCondition_Target.Coconut, PoolType.CoconutJuice },

};



}
