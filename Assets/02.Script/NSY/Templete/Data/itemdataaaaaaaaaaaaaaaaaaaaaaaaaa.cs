using UnityEngine;
using static Utill_Eum;



public abstract class itemdataaaaaaaaaaaaaaaaaaaaaaaaaa  : ScriptableObject
{
    [Header("Common Data")]
    public string itemName;
    public Sprite icon;
    public PoolType prefabType;
    

    [Header("스태킹 정보")]
    public ItemCategory categories;

    //판매가 
    private float _Price;
    public float Price
    {
        get { return _Price; }
        set { _Price = value; }
    }
}
