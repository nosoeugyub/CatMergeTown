using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemDB", menuName = "ItemDataBase")]
public class ItemDataBase : ScriptableObject
{
    [System.Serializable]
    public struct ItemInfo
    {
        public string name;
        public float spawnRate; // 아이템이 등장할 확률 (0.0f ~ 1.0f)
        public bool isDuplicate; // 중복 여부 (true면 중복 허용, false면 중복 불허)
        public int maxCount; // 최대 등장 횟수 (isDuplicate가 true일 때만 유효)
    }

    public List<ItemInfo> itemInfos;

}

