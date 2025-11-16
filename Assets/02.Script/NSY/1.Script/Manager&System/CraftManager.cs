using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using ALBUSDEV; // ❗ LINQ를 사용하기 위해 꼭 필요합니다.

public enum CRAFT_TYPE
{
    TreeZone,
    JuiceMaker,
    DisplayStand,
}

public enum CRAFT_NUMBER
{
    SalesCount = 0,
    StrawBerryTreeZone       =100,            // 딸기 영역
    BlueBerryTreeZone        =101,            // 블루베리 영역
    LemonZone                =102,            // 레몬 영역
    CoconumtZone             =103,            // 코코넛 영역
    AppleZone                =104,            // 사과 영역
                                 
    StBerryJuiceMaker        =200,            // 딸기 블랜더
    BlueBerryuiceMaker       =201,            // 블루베리 블랜더
    LemonJuiceMaker          =202,            // 레몬 블랜더
    CoconumJucieMaker        =203,            // 코코넛 블랜더
    AppleJuiceMaker          =204,            // 사과 블랜더
                                 
    STBerryJCDisplayStand    =300,            // 딸기 진열대
    BlueBerryJCDisplayStand  =301,            // 블루베리 진열대
    LemonJCDisplayStand      =302,            // 레몬 진열대
    CoconumtJCDisplayStand   =303,            // 코코넛 진열대
    AppleJCDisplayStand      =304,            // 사과 진열대
}

public class CraftManager : Singleton<CraftManager>
{
    // (인스펙터에서 이 리스트에 모든 건물들을 할당해야 합니다)
    private Dictionary<CRAFT_NUMBER, List<BaseCraft>> _buildedList = new();

    public void AddCraft(BaseCraft _basecraft)
    {
        if (_buildedList.ContainsKey(_basecraft.CraftNumber) == false)
        {
            _buildedList.Add(_basecraft.CraftNumber, new());
        }
        _buildedList[_basecraft.CraftNumber].Add(_basecraft);
    }

    public void ClearDictionary()
    {
        foreach(var element in _buildedList)
        {
            element.Value.Clear();
        }

        _buildedList.Clear();
    }

    /// <summary>
    /// 특정 크래프트에 대해 검색할 트리 존을 리스트로 반환합니다.
    /// </summary>
    /// <param name="craftNumber">제작 건물 번호</param>
    /// <returns>건설된 트리 존 리스트</returns>
    public List<BaseCraft> GetTreeZone(CRAFT_NUMBER craftNumber)
    {
        int craftID = GetId(CRAFT_TYPE.TreeZone, craftNumber);
        if (craftID == -1)
        {
            Debug.LogError($":::: CraftID가 잘못되었습니다. 메서드 종료");
            return  null;
        }

        if (_buildedList.TryGetValue((CRAFT_NUMBER)craftID, out var list))
        {
            return list;
        }

        return null;
    }

    public JuiceMaker GetJuiceMaker(CRAFT_NUMBER craftNumber)
    {
        int craftID = GetId(CRAFT_TYPE.JuiceMaker, craftNumber);
        if (craftID == -1)
        {
            Debug.LogError($":::: CraftID가 잘못되었습니다. 메서드 종료");
            return null;
        }

        if (_buildedList.TryGetValue((CRAFT_NUMBER)craftID, out var list))
        {
            return list.OfType<JuiceMaker>().FirstOrDefault();
        }

        return null;
    }

    public DisplayStand GetDisplayStand(CRAFT_NUMBER craftNumber)
    {
        int craftID = GetId(CRAFT_TYPE.DisplayStand, craftNumber);
        if (craftID == -1)
        {
            Debug.LogError($":::: CraftID가 잘못되었습니다. 메서드 종료");
            return null;
        }

        if (_buildedList.TryGetValue((CRAFT_NUMBER)craftID, out var list))
        {
            return list.OfType<DisplayStand>().FirstOrDefault();
        }

        return null;
    }

    public SalesCounter GetSalesCounter()
    {
        if (_buildedList.TryGetValue((CRAFT_NUMBER)0, out var list))
        {
            return list.OfType<SalesCounter>().FirstOrDefault();
        }
        return null;
    }

    /// <summary>
    /// 제작 건물 번호를 통해 해당 건물과 연계된 건물 번호를 반환하는 메서드
    /// </summary>
    /// <param name="searchType">검색할 건물의 타입</param>
    /// <param name="baseNumber">검색에 사용될 제작 건물 번호</param>
    /// <returns>검색된 제작 존 ID, 실패 시 -1 반환</returns>
    private int GetId(CRAFT_TYPE searchType, CRAFT_NUMBER baseNumber)
    {
        int searchArea = searchType switch
        {
            CRAFT_TYPE.TreeZone => 100,
            CRAFT_TYPE.JuiceMaker => 200,
            CRAFT_TYPE.DisplayStand => 300,
            _ => -1,
        };

        int baseID = (int)baseNumber % 100;
        int craftID = searchArea + baseID;

        return craftID;
    }
}