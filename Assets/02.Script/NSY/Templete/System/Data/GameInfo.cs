using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public static class GameInfo
{
    // ========== Localization 데이터 저장 리스트 ==========
    public static List<LocalizationData> localizationDatas = new List<LocalizationData>();
    public static Dictionary<int, MissionGroup> missionDatas = new(); // 1 스테이지 미션
    public static Dictionary<int, TutorialData> tutorialDatas = new();

    //유저 데이터 세팅
    public static void SetSetting(CSVParse.DataBase _database, CSV _val)
    {
        // 전달받은 데이터리스트의 행 수만큼 반복실행
        for (int i = 0; i < _database._dataList.Count(); i++)
        {
            switch (_val)
            {
                case CSV.Stage1_Mission:
                    InjectionMissionData(_database, i);
                    break;
                // 전달받은 데이터가 CSV면
                case CSV.Localization:
                    InjectionLocalizationData(_database, i);
                    break;
                case CSV.Tutorial:
                    InjectionTutorialData(_database, i);
                    break;
            }
        }
    }

    private static void InjectionTutorialData(CSVParse.DataBase database, int rowIndex)
    {
        TutorialData tutorialData = new();

        int count = tutorialDatas.Count;

        tutorialData.TutorialNumber = count;
        tutorialData.TitleKR = database.Get(rowIndex, "TitleKR");
        tutorialData.TitleEN = database.Get(rowIndex, "TitleEN");
        
        string tutorialConditionKey = database.Get(rowIndex, "TutorialCondition");
        if (Enum.TryParse(tutorialConditionKey, out TutorialCondition condition) == false)
        {
            Debug.LogError($":::: tutorialCondition Key = {tutorialConditionKey} is error");
            return;
        }
        tutorialData.Condition = condition;

        string tutorialActionKey = database.Get(rowIndex, "TutorialAction");
        if (Enum.TryParse(tutorialActionKey, out TutorialAction tutorialAction) == false)
        {
            Debug.LogError($":::: tutorialActionKey Key = {tutorialActionKey} is error");
            return;
        }
        tutorialData.Action = tutorialAction;

        string tutorialClearAction = database.Get(rowIndex, "TutorialClearAction");
        var clearActions = tutorialClearAction.Split("_");
        int clearActionCount = clearActions.Length;
        tutorialData.ClearActions = new();
        for(int i = 0; i<clearActionCount; i++)
        {
            if (Enum.TryParse(clearActions[i], out TutorialClearActionType clearActionType) == false)
            {
                Debug.LogError($":::: clearActions[${i}] Key = {clearActions[i]} is error");
                return;
            }
            tutorialData.ClearActions.Add(clearActionType);
        }

        string rewardTypeKey = database.Get(rowIndex, "RewardType");
        if (Enum.TryParse(rewardTypeKey, out RewardType rewardType) == false)
        {
            Debug.LogError($":::: rewardTypeKey = {rewardTypeKey} is error");
            return;
        }
        tutorialData.RewardType = rewardType;

        tutorialData.RewardCount = int.Parse(database.Get(rowIndex, "RewardCount"));

        List<StartOptionType> options = new();

        var camMoveKey = bool.Parse(database.Get(rowIndex, "CamMove"));
        if (camMoveKey == true)
        {
            options.Add(StartOptionType.CamMove);
        }

        var spawnArrow = bool.Parse(database.Get(rowIndex, "SpawnArrow"));
        if (spawnArrow == true)
        {
            options.Add(StartOptionType.SpawnArrow);
        }

        if (string.IsNullOrEmpty(tutorialData.TitleKR) == false && string.IsNullOrEmpty(tutorialData.TitleEN) == false)
        {
            options.Add(StartOptionType.TextMove);
        }
        tutorialData.TutorialStartOptions = options;

        tutorialDatas.Add(count, tutorialData);
    }

    private static void InjectionMissionData(CSVParse.DataBase database, int rowIndex)
    {
        int missionGroupId = int.Parse(database.Get(rowIndex, "missionGroupId"));
        int missionElementId = int.Parse(database.Get(rowIndex, "missionElementId"));
        
        string kor = database.Get(rowIndex, "missionName_KOR");
        string eng = database.Get(rowIndex, "missionName_ENG");

        Mission mission = new();
        mission.id = missionElementId;
        mission.missionName = new string[2];
        mission.missionName[(int)Language._KOR] = kor;
        mission.missionName[(int)Language._ENG] = eng;
        MissionClearCondition clearCondition = new();

        // ⬇️ [수정] 3개의 열을 각각 읽어옵니다.
        string target = database.Get(rowIndex, "missionClearCondition_Target");
        string behavior = database.Get(rowIndex, "missionClearCondition_Behavior");
        string countStr = database.Get(rowIndex, "missionClearCondition_Count");

        // ⬇️ [수정] 쪼개는(Split) 로직 대신, 각각의 문자열을 파싱합니다.
        if (Enum.TryParse(target, out Utill_Eum.missionClearCondition_Target juiceType) == false)
        {
            UnityEngine.Debug.LogError($"juice type is not matched. {target}");
            return;
        }
        if (Enum.TryParse(behavior, out Utill_Eum.MissionClearConditionType conditionType) == false)
        {
            UnityEngine.Debug.LogError($"condtion type is not matched. {behavior}");
            return;
        }
        if (int.TryParse(countStr, out int count) == false)
        {
            UnityEngine.Debug.LogError($"condtion count is not int. {countStr}");
            return;
        }

        clearCondition.TargetType = juiceType;
        clearCondition.Type = conditionType;
        clearCondition.RequiredCount = count;
        mission.clearCondition = clearCondition;


        var activateData = database.Get(rowIndex, "ActionTriggerType");
        if (activateData.Equals("null") == false)
        {
            MissionActivate activate = new();
            if (Enum.TryParse(activateData, out MissionActivateType activateType) == false)
            {
                UnityEngine.Debug.LogError($"activateType is not matched. {activateData}");
                return;
            }

            activate.Type = activateType;
            activate.target = database.Get(rowIndex, "ActionTarget");
        }

        List<MissionClearReward> clearRewards = new();
        for(int i = 1; i < 2; i++)
        {
            var rewardTypeData = database.Get(rowIndex, $"missionRewardType{i}");
            var rewardValueData = database.Get(rowIndex, $"missionRewardValue{i}");

            MissionClearReward missionClearReward = new();

            if (Enum.TryParse(rewardTypeData, out MissionRewardType rewardType) == false)
            {
                UnityEngine.Debug.LogError($"rewrad type is not matched. {rewardTypeData}");
                return;
            }

            missionClearReward.rewardType = rewardType;
            missionClearReward.rewardAmount = new LargeNumber(int.Parse(rewardValueData));

            clearRewards.Add(missionClearReward);
        }


        if (missionDatas.ContainsKey(missionGroupId) == false)
        {
            missionDatas.Add(missionGroupId, new());
        }
        missionDatas[missionGroupId].missions ??= new();
        missionDatas[missionGroupId].reward = clearRewards;
        mission.reward = clearRewards;

        missionDatas[missionGroupId].missions.Add(mission);

        var data = int.Parse(database.Get(rowIndex, "missionGroupClearReward"));
        if (data != -1)
        {
            MissionClearReward groupMissionClearReward = new();
            groupMissionClearReward.rewardType = MissionRewardType.Money;
            groupMissionClearReward.rewardAmount = new LargeNumber(data);

            missionDatas[missionGroupId].reward.Add(groupMissionClearReward);
        }
    }

    // 다국어 지원 데이터 주입
    private static void InjectionLocalizationData(CSVParse.DataBase database, int rowIndex)
    {
        // 새로운 LocalizationData 생성
        LocalizationData localizationData = new LocalizationData();

        // Enum의 길이 계산 (한 번만 수행)
        int languageCount = Enum.GetValues(typeof(Language)).Length;

        localizationData.num = rowIndex;
        localizationData.localization = new string[languageCount];

        // 각 언어에 대해 데이터 추출
        for (int j = 0; j < languageCount; j++)
        {
            localizationData.localization[j] = database.Get(rowIndex, $"{(Language)j}");
            var data = database.Get(rowIndex, $"{(Language)j}");
        }

        // 리스트에 추가
        localizationDatas.Add(localizationData);
    }
}