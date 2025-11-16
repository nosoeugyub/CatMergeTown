using DB; // DataManager가 있는 네임스페이스
using System; // Tuple을 사용하기 위해 추가
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;


public class InfoData
{

    // --- 이벤트 선언 ---
    /// <summary>
    /// 경험치가 변경될 때 호출됩니다. (현재 경험치, 최대 경험치)
    /// </summary>
    public static event Action<int, int> OnExpChanged;

    /// <summary>
    /// 레벨업 했을 때 호출됩니다. (새 레벨)
    /// </summary>
    public static event Action<int> OnLevelUp;




    // 유저의 현재 레벨 반환
    public static int Get_UserLevel()
    {
        if (DataManager.User.Level <= 0)
        {
            DataManager.User.Level = 1;
        }

        return DataManager.User.Level;
    }

    // 레벨에 대한 Max경험치 반환 (수정 필요)
    public static int ReturnToMaxExp()
    {
        int templevel = Get_UserLevel();

        int value = 0;
        switch (templevel)
        {
            case 1:
                value = 11;
                break;
            case 2:
                value = 14;
                break;
            case 3:
                value = 28;
                break;
            case 4:
                value = 35;
                break;
            case 5:
                value = 50;
                break;
         
        }
        return value;
    }

    // 경험치 얻기
    public static void AddExp(int _exp)
    {
        if (_exp <= 0) return; // 0 이하의 경험치 획득은 무시

        int currentExp = DataManager.User.Exp;
        int maxExp = ReturnToMaxExp();
        int newExp = currentExp + _exp;

        Debug.Log($"[InfoData] 경험치 획득: {_exp}. 현재: {currentExp}/{maxExp} -> {newExp}/{maxExp}");

        // while 루프는 한 번에 여러 레벨을 올릴 수 있도록 합니다.
        while (newExp >= maxExp)
        {
            // 1. 레벨업 처리 (ApplyLevelUp 내부에서 OnLevelUp 이벤트 호출됨)
            ApplyLevelUp();

            // 2. [🚀 핵심 수정]
            //    레벨업에 사용된 경험치(maxExp)만큼 newExp에서 차감합니다.
            newExp -= maxExp;

            // 3. (다음 루프를 위해) 새 레벨의 maxExp를 가져옵니다.
            maxExp = ReturnToMaxExp();

            // 4. (선택적) 레벨업 직후 상태를 바로 로그로 확인
            Debug.Log($"[InfoData] 레벨 업! 남은 경험치: {newExp}. 다음 최대 경험치: {maxExp}");
        }

        // 5. 최종 경험치 저장 (루프가 끝나면 newExp는 남은 경험치가 됩니다)
        DataManager.User.Exp = newExp;

        // 6. [🚀 핵심 수정]
        //    모든 레벨업 처리가 끝난 '최종' 상태를 이벤트로 한번만 호출합니다.

        OnExpChanged?.Invoke(newExp, maxExp);
    }

    // 레벨업 로직
    public static void ApplyLevelUp()
    {
        // 1. 레벨 증가
        DataManager.User.Level += 1;

        // --- 이벤트 호출 ---
        OnLevelUp?.Invoke(DataManager.User.Level);

        // 레벨업 보상 정보 가져오기
        var rewardInfo = GetLevelUpReward(DataManager.User.Level);

        // 팝업 생성 및 데이터 전달
        ShowLevelUpPopup(DataManager.User.Level, rewardInfo);

        // 3. 레벨업 보상 획득 및 적용
        var reward = GetLevelUpReward(DataManager.User.Level);
        if (reward != null)
        {
            GiveReward(reward.Value.Item1, reward.Value.Item2); // 튜플 값 전달
            Debug.Log($"[InfoData] 레벨업 보상 지급: {reward.Value.Item1}, {reward.Value.Item2}개");
        }

        
    }

    //// 팝업을 생성하는 헬퍼 함수
    private static void ShowLevelUpPopup(int newLevel, (RewardType Type, LargeNumber Amount)? reward)
    {
        // TODO: 리소스 폴더나 에셋번들에서 레벨업 UI 프리팹을 불러와야 합니다.
        GameObject levelUpObj = ObjectPool.Instance.GetObjectFromPool(Utill_String.LevelUpUI);
        levelUpObj.gameObject.SetActive(true);

        LevelUpUI levelUpPrefab = levelUpObj.GetComponent<LevelUpUI>();

        if (levelUpPrefab != null)
        {
            // 보상 데이터를 List 형태로 변환
            var rewards = new List<(RewardType, LargeNumber)>();
            if (reward.HasValue)
            {
                rewards.Add(reward.Value);
            }
            // 생성된 팝업에 레벨과 보상 정보 전달
            levelUpPrefab.Initialize(newLevel, rewards);
        }
    }

    /// <summary>
    /// 레벨업에 대한 보상 반환 튜플 형식 (보상 타입, 갯수)
    /// </summary>
    /// <returns>보상이 있으면 (RewardType, amount) 튜플, 없으면 null</returns>
    public static (RewardType Type, LargeNumber Amount)? GetLevelUpReward(int newLevel)
    {
        // 요청하신 레벨별 보상을 switch 문으로 정의합니다.
        switch (newLevel)
        {
            case 2:
                // 2렙 달성: 300원
                return (RewardType.Money, new LargeNumber(300L));
            case 3:
                // 3렙 달성: 175,000원
                return (RewardType.Money, new LargeNumber(175000L));
            case 4:
                // 4렙 달성: 10,000,000원
                return (RewardType.Money, new LargeNumber(10000000L));
            case 5:
                // 5렙 달성: 2,863,620,539원 (int 범위를 초과하므로 'L'을 붙여 long으로 처리)
                return (RewardType.Money, new LargeNumber(2863620539L));
        }

        // TODO: 여기에 5레벨 이후의 다른 보상 데이터를 추가할 수 있습니다.
        // 예:
        // if (newLevel % 5 == 0)
        // {
        //    return (RewardType.Gem, new LargeNumber(10)); 
        // }

        return null; // 해당 레벨에 보상이 없으면 null 반환
       
    }

    /// <summary>
    /// [헬퍼] 보상을 실제로 지급하는 함수 (임시 구현)
    /// </summary>
    private static void GiveReward(RewardType type, LargeNumber amount)
    {
        // TODO: 실제 보상 지급 로직 구현 (예: 재화 매니저 호출)
        switch (type)
        {
            case RewardType.Money:
                // 기존: // GamePlayData.Gold.AddCurrency(amount);
                // 변경:
                CurrencyManager.Instance.AddCurrency(CurrencyType.Money, amount);
                Debug.Log($"골드 {amount} 지급");
                break;

            case RewardType.Gem:
                // 기존: // GamePlayData.Gem.AddCurrency(amount);
                // 변경: (CurrencyType에 Gem이 있다고 가정)
                //CurrencyManager.Instance.AddCurrency(CurrencyType.Gem, amount);
                Debug.Log($"보석 {amount} 지급");
                break;

            case RewardType.SpecialItem:
                // InventoryManager.Instance.AddItem("SpecialItemID", amount);
                Debug.Log($"특별 아이템 {amount} 지급");
                break;
        }
    }

   
}