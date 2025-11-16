using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

[CreateAssetMenu(fileName = "NewUpgradeData", menuName = "Upgrade/Upgrade Data")]
public class UpgradeData : ScriptableObject
{
    public JuiceType juicetype;
    public FacilityKey BuildingType;

    [Header("업그레이디 이름")]
    public string Name;

    [Header("업그레이드 카드 이미지")]
    public Sprite Upgrade_Cardimage;

    [Header("업그레이드 과일 이미지")]
    public Sprite Upgrade_Fruitimage;

    [Header("건물 기본 정보")]
    [Tooltip("건물의 고유 ID (코드에서 건물을 식별하는 데 사용)")]
    public string BuildingID;
    [Tooltip("건물 이름 (UI 표시용)")]
    public string BuildingName;

    [Header("업그레이드 목록")]
    [Tooltip("건물에 적용되는 모든 업그레이드 항목 목록")]
    public List<UpgradeItem> UpgradeList = new List<UpgradeItem>();

    [Header("현재 해당 오브젝트가 머무는 스테이지 ")]
    public int CurrentStageLevel = 0;


    // 특정 키를 가진 업그레이드 항목을 쉽게 찾는 메서드
    public UpgradeItem GetUpgradeItem(Utill_Eum.UpgradeItemType key)
    {
        UpgradeItem upgradeitem = null;
        upgradeitem = UpgradeList.Find(item => item.Key == key);

        return upgradeitem;

    }

    /// <summary>
    ///특정 업그레이드 항목의 다음 레벨 예상 값을 계산하여 반환합니다.
    /// </summary>
    public UpgradeItem GetNextUpgradeItem(Utill_Eum.UpgradeItemType key, bool save)
    {
        // 1. 원본 목록에서 해당 UpgradeItem을 찾습니다.
        UpgradeItem currentItem = GetUpgradeItem(key);

        if (currentItem == null)
        {
            Debug.LogError($"[UpgradeData] GetNextUpgradeItem: {key}에 해당하는 아이템을 찾을 수 없습니다.");
            return null;
        }

        // 2. 원본을 복제합니다.
        UpgradeItem nextItem = currentItem.Clone();

        nextItem.LevelUp(save);
        
        // 4. 다음 레벨의 정보가 계산된 복제본을 반환합니다.
        return nextItem;
    }

    /// <summary>
    /// 현재 UpgradeList에 있는 모든 항목에 대해 다음 레벨의 효과 값(CurrentValue)을 계산하여 반환합니다.
    /// (이 함수는 GetNextUpgradeItem이 수정되어 자동으로 올바르게 작동합니다.)
    /// </summary>
    public Dictionary<Utill_Eum.UpgradeItemType, double> GetNextLevelValues()
    {
        Dictionary<Utill_Eum.UpgradeItemType, double> nextValues = new Dictionary<Utill_Eum.UpgradeItemType, double>();

        foreach (var currentItem in UpgradeList)
        {
            // 수정된 GetNextUpgradeItem을 호출합니다.
            UpgradeItem nextItem = GetNextUpgradeItem(currentItem.Key, false);

            if (nextItem != null)
            {
                nextValues.Add(nextItem.Key, nextItem.CurrentValue);
            }
        }
        return nextValues;
    }

    /// <summary>
    /// (수정됨) 업그레이드가 성공했을 때, UpgradeList 내부의 데이터를 실제 다음 레벨 값으로 갱신합니다.
    /// </summary>
    public void ApplyUpgrade(Utill_Eum.UpgradeItemType key)
    {
        // 1. 원본 항목을 찾습니다. (인덱스가 아닌 객체 참조)
        UpgradeItem itemToUpgrade = GetUpgradeItem(key);

        if (itemToUpgrade == null)
        {
            Debug.LogError($"[UpgradeData] ApplyUpgrade: {key}에 해당하는 아이템을 찾을 수 없습니다.");
            return;
        }

        // 2. 미션 매니저에 리포트 (이 로직은 동일합니다)
        missionClearCondition_Target MissionTargetType = missionClearCondition_Target.Lemon;
        switch (juicetype)
        {
            // (switch-case 내용은 생략... 기존 코드와 동일)
            case JuiceType.None:
                MissionTargetType = missionClearCondition_Target.Apple;
                break;
            case JuiceType.Apple:
                MissionTargetType = missionClearCondition_Target.Apple;
                break;
            case JuiceType.Strawberry:
                MissionTargetType = missionClearCondition_Target.Strawberry;
                break;
            case JuiceType.Blueberry:
                MissionTargetType = missionClearCondition_Target.Blueberry;
                break;
            case JuiceType.Lemon:
                MissionTargetType = missionClearCondition_Target.Lemon;
                break;
            case JuiceType.Coconut:
                MissionTargetType = missionClearCondition_Target.Coconut;
                break;
        }
        
        itemToUpgrade.LevelUp(true);
        GameEventManager.ReportAction(
            MissionClearConditionType.Upgrade,
            MissionTargetType,
            itemToUpgrade.Level
        );


    }

    /// <summary>
    // (이 함수는 기존과 동일하게 잘 작동합니다.)
    /// </summary>
    public bool CanUpgrade(Utill_Eum.UpgradeItemType key)
    {
        UpgradeItem currentItem = GetUpgradeItem(key);

        if (currentItem == null)
        {
            Debug.LogError($"[UpgradeData] CanUpgrade: {key}에 해당하는 아이템을 찾을 수 없습니다.");
            return false;
        }

        return currentItem.Level < currentItem.MaxLevel;
    }
}