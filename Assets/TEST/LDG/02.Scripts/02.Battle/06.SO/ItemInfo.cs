using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemDB", menuName = "ItemDataBase")]
public class ItemDataBase : ScriptableObject
{
    [System.Serializable]
    public struct ItemInfo
    {
        public string name;
        public float startSpawnTime;
        public bool isDuplicate; // 중복 여부 (true면 중복 허용, false면 중복 불허)
    }

    public List<ItemInfo> itemInfos;

}

