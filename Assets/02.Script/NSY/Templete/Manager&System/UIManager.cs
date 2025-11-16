using ALBUSDEV; // Singleton<T>가 여기 있다고 가정
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

/// <summary>
/// 돈, 젬 아이콘 위치 등 공용 UI 요소에 대한 참조를 관리하는 싱글톤
/// </summary>
public class UIManager : Singleton<UIManager>
{
    [Header("공용 UI 참조")]
    [Tooltip("돈 재화가 날아갈 목적지 (돈 아이콘 Transform)")]
    [SerializeField] private Transform _moneyIconTransform;
    public Transform MoneyIconTransform => _moneyIconTransform;
    public Transform ExpIconTransform;




    /// <summary>
    /// 레벨업 보상 연출을 재생하고, 연출이 끝나면 실제 보상을 지급합니다.
    /// LevelUpUI 팝업이 이 함수를 호출하고 바로 사라집니다.
    /// </summary>
    /// <param name="rewards">지급할 보상 목록</param>
    /// <param name="startPosition">연출이 시작될 화면 위치 (예: OK 버튼 위치)</param>
    public async void PlayRewardAnimationSequence(
        List<(RewardType Type, LargeNumber Amount)> rewards,
        Vector3 startPosition)
    {
        if (rewards == null || rewards.Count == 0) return;

      

        // 2. 모든 보상을 순차적으로 또는 동시에 연출
        foreach (var reward in rewards)
        {
            Transform targetTransform = null;
            string particleType = "";

            // 보상 타입에 따라 목표 지점(아이콘)과 파티클 결정
            switch (reward.Type)
            {
                case RewardType.Money:
                    targetTransform = MoneyIconTransform;
                    particleType = Utill_String.Money; // 돈 파티클
                    break;
                case RewardType.Gem:
                    //targetTransform = GemIconTransform; // UIManager에 GemIconTransform이 있다고 가정
                    //particleType = Utill_String.Gem; // 젬 파티클
                    break;
                    // TODO: 경험치(Exp) 등 다른 보상 타입 추가
            }

            if (targetTransform == null) continue; // 연출 목표가 없으면 건너뛰기

            string rewardiconstring = reward.Type.ToString();
            // 3. 비동기(await)로 연출 재생
            await Utill_Tween.FlyToMoneyIcon(
                15,                         // 파티클 갯수
                this.transform, // 부모 위치
                this.transform, // 시작 위치 (더미 오브젝트)
                targetTransform,            // 목표 위치 (돈/젬 아이콘)
                rewardiconstring,
                onComplete: () =>
                {
                    // 연출 완료 시 목표 아이콘 스케일 복구
                    if (targetTransform != null)
                    {
                        targetTransform.localScale = Vector3.one;
                    }
                }
            );
        }

        // 5. [중요] 모든 연출이 끝난 후, 실제 보상을 지급합니다.
        GiveActualRewards(rewards);
    }

    /// <summary>
    /// [헬퍼] 실제 재화를 지급하는 로직
    /// </summary>
    private void GiveActualRewards(List<(RewardType Type, LargeNumber Amount)> rewards)
    {
        foreach (var reward in rewards)
        {
            switch (reward.Type)
            {
                case RewardType.Money:
                    CurrencyManager.Instance.AddCurrency(CurrencyType.Money, reward.Amount);
                    break;
                case RewardType.Gem:
                   // CurrencyManager.Instance.AddCurrency(CurrencyType.Gem, reward.Amount);
                    break;
                case RewardType.SpecialItem:
                    // TODO: 인벤토리 시스템에 아이템 추가
                    break;
            }
        }
    }


    public void OnClickUISettingBtn()
    {
        var ui = ObjectPool.instance.GetObjectFromPool("UI_Settings");
        ui.SetActive(true);
    }

    string _key = "MoneyTxt";

    public void SetPopUpUI(Vector3 _pos, LargeNumber _value)
    {
        GameObject _ui = ObjectPool.instance.GetObjectFromPool(_key);
        UIPopUpMoney _money = ObjectPool.Instance.FindComponent<UIPopUpMoney>(_ui);
        _money.UIMonneySetting(_pos, _value);
    }
}
