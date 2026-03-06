using System.Collections.Generic;

// 아이템 데이터를 검색하고 관리하는 전담 클래스
public class ItemRepository
{
    public readonly Dictionary<int, BattleItemData> _itemDataDic = new Dictionary<int, BattleItemData>();

    public ItemRepository(BattleItemDataList itemDataList)
    {
        // 생성 시점에 딕셔너리 빌드
        foreach (var data in itemDataList.Datas)
        {
            if (!_itemDataDic.ContainsKey(data.ID))
            {
                _itemDataDic.Add(data.ID, data);
            }
        }
    }

    public BattleItemData GetItem(int id)
    {
        _itemDataDic.TryGetValue(id, out var data);
        return data;
    }
}