#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CreateAssetMenu(fileName = "BattleItemDataList", menuName = "BattleData/DataList")]
public class BattleItemDataList : ScriptableObject
{
    private const string DataFolderPath = "Assets/TEST/LDG/07.SO/ItemData/Player/WeaponData";
    //private const string DatabasePath = "Assets/TEST/LDG/07.SO/ItemData/BattleItemDatas.asset";

    [SerializeField] public List<BattleItemData> Datas = new List<BattleItemData>();


    [ContextMenu("Data Refresh")]
    public void RefreshData()
    {
        Datas.Clear();
        string[] guids = AssetDatabase.FindAssets("t:BattleItemData", new[] { DataFolderPath });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            BattleItemData item = AssetDatabase.LoadAssetAtPath<BattleItemData>(path);
            if (item != null)
            {
                Datas.Add(item);
            }
        }

        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();
    }
}

#endif