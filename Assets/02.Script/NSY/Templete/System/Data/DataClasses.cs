using Newtonsoft.Json;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class DataClasses
{
    
}


/// <summary>
/// 저장되는 모든 데이터의 기본 클래스.
/// 데이터가 변경될 때 알림을 보낼 수 있도록 OnValueChanged 이벤트를 포함한다.
/// </summary>
public abstract class DBClass
{
    /// <summary>
    /// 데이터 값이 변경되었을 때 호출되는 이벤트.
    /// 저장 시스템(SavedData 등)에서 이 이벤트를 구독해 자동 저장 등을 처리한다.
    /// </summary>
    [JsonIgnore]
    public System.Action OnValueChanged;

    /// <summary>
    /// 데이터가 변경되었음을 알리는 메서드.
    /// 상속받은 클래스에서 값이 바뀔 때 호출해야 한다.
    /// </summary>
    protected void NotifyChanged()
    {
        OnValueChanged?.Invoke();
    }
}

/// <summary>
/// 게임 내 스테이지를 구분하는 열거형.
/// </summary>
public enum Stage: int
{
    Test_blue02,
    TTest,
}

/// <summary>
/// 저장되는 데이터의 종류를 구분하기 위한 열거형.
/// LocalDatabase, SavedData 등에서 파일 이름 또는 키로 사용된다.
/// </summary>
public enum DataCollection
{
    User, 
    Tutorial,
    StageMission,
}

/// <summary>
/// 사용자 데이터를 관리하는 클래스.
/// 선택된 스테이지 정보를 가지고 있으며, 변경 시 알림을 보낸다.
/// </summary>
public class User: DBClass
{
    //유저의 현재 레벨
    private int _level;
    public int Level
    {
        get
        {
            return _level;
        }
        set
        {
            _level = value;
            NotifyChanged();
        }
    }


    //현재 경험치 
    private int _exp;
    public int Exp
    {
        get
        {
            return _exp;
        }
        set
        {
            _exp = value;
            NotifyChanged();
        }
    }


    // 현재 선택된 스테이지.
    private Stage selectedStage;
    public Stage SelectedStage 
    {
        get => selectedStage;
        set
        {
            if (selectedStage != value)
            {
                selectedStage = value;
                NotifyChanged();
            }
        }
    }

    private double moneyValue;
    private int moneyIndex;

    public double MoneyValue
    {
        get => moneyValue;
        set => moneyValue = value;
    }
    public int MoneyIndex
    {
        get => moneyIndex;
        set => moneyIndex = value;
    }

    private int tutorialCount;
    public int TutorialCount
    {
        get => tutorialCount;
        set
        {
            tutorialCount = value;
            NotifyChanged();
        }
    }

    public void SetMoney(double value, int unitIndex)
    {
        moneyValue = value;
        moneyIndex = unitIndex;

        NotifyChanged();
    }
    //private int _money;
    //public int Money
    //{
    //    get => _money;
    //    set
    //    {
    //        _money = value;
    //        NotifyChanged();
    //    }
    //}
}

public class StageMission: DBClass
{
    private int _currentMissionGroupID;
    public int CurrentMissionGroupID
    {
        get
        {
            return _currentMissionGroupID;
        }
        set
        {
            _currentMissionGroupID = value;
            NotifyChanged();
        }
    }

    private int _activeMissionElementID;
    public int ActiveMissionElementID
    {
        get => _activeMissionElementID;
        set
        {
            _activeMissionElementID = value;
            NotifyChanged();
        }
    }

    //유저의 미션 데이터 (저자용)
    private Dictionary<int, int> mission_Dic;

    public Dictionary<int, int> Mission_Dic
    {
        get
        {
            return mission_Dic;
        }
        set
        {
            mission_Dic = value;
            NotifyChanged();
        }
    }

    private Dictionary<string, int> upgradeLevel;
    public Dictionary<string, int> UpgradeLevel
    {
        get => upgradeLevel;
        set
        {
            upgradeLevel = value;
            NotifyChanged();
        }
    }

    public void UpgradeAdd(string key, int level)
    {
        if (upgradeLevel.ContainsKey(key)) return;
        upgradeLevel.Add(key, level);
        NotifyChanged();
    }

    public void ChangeLevel(string key, int level)
    {
        if (upgradeLevel.ContainsKey(key) == false) return;
        upgradeLevel[key] = level;

        NotifyChanged();
    }
    //private Dictionary<string, int> _progressTrigger;
    //public Dictionary<string, int> ProgressTrigger => _progressTrigger;

    //public void UpdateProgressTrigger(string key, int elapsedMoney)
    //{
    //    if (_progressTrigger.ContainsKey(key) == false)
    //    {
    //        return;
    //    }

    //    _progressTrigger[key] = elapsedMoney;
    //}

    //public void ForcedUpdate()
    //{
    //    NotifyChanged();
    //}

    private List<string> _completedTriggers;
    public List<string> CompletedTriggers
    {
        get => _completedTriggers;
        set => _completedTriggers = value;
    }

    public void AddCompleteTrigger(string key)
    {
        if (_completedTriggers.Contains(key)) return;
        _completedTriggers.Add(key);

        NotifyChanged();
    }
}

/// <summary>
/// 튜토리얼 데이터를 관리하는 클래스.
/// 진행 횟수를 저장하고, 변경 시 알림을 보낸다.
/// </summary>
public class Tutorial: DBClass
{
    // 튜토리얼 진행 횟수.
    private int tutorialCount;
    public int TutorialCount
    {
        get => tutorialCount;
        set
        {
            if (tutorialCount != value)
            {
                tutorialCount = value;
                NotifyChanged();
            }
        }
    }
}


/// <summary>
/// 다국어(Localization) 데이터를 표현하는 클래스.
/// 각 num(키)에 해당하는 여러 언어 문자열 배열을 가진다.
/// </summary>
public class LocalizationData
{
    public int num;
    public string[] localization;
}



/// <summary>
/// 미션 클리어 시 획득할 수 있는 보상 타입
/// </summary>
public enum MissionRewardType
{
    Exp,        // 경험치
    Money,      // 1차 재화
    Item,       // 아이템
}

/// <summary>
/// 미션에 대응되는 행동이 있으면 언제 실행시킬지의 타입
/// </summary>
public enum MissionActivateType
{
    OnMissionStart,     // 미션이 시작될때
}

/// <summary>
/// 미션 클리어 리워드를 정의하는 클래스
/// 미션 그룹에도 사용되고, 미션 자체에도 사용됨
/// </summary>
[System.Serializable]
public class MissionClearReward
{
    public MissionRewardType rewardType;        // 미션 보상 타입
    public LargeNumber rewardAmount;                    // 보상 개수
}

/// <summary>
/// 미션 클리어 조건을 정의하는 클래스
/// </summary>
[System.Serializable]
public class MissionClearCondition
{
    public Utill_Eum.missionClearCondition_Target TargetType;
    public MissionClearConditionType Type;
    public int RequiredCount;
}

[System.Serializable]
public class MissionActivate
{
    public MissionActivateType Type;
    public string target;
}

[System.Serializable]
public class Mission
{
    public int id;
    public string[] missionName; //미션이름
    public MissionClearCondition clearCondition;
    public MissionActivate activate;
    public List<MissionClearReward> reward;
}

[System.Serializable]
public class MissionGroup
{
    public List<Mission> missions;
    public List<MissionClearReward> reward;
}