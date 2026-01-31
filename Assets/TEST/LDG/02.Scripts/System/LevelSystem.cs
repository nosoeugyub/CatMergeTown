using System;
using UnityEngine;
using static GlobalEnum;
using static Utill_Standard;

[System.Serializable]
public class LevelSystem
{
    [Header("Level Settings")]
    [SerializeField] private int currentLevel = 1;
    [SerializeField] private int currentExp = 0; 

    //현재는 인스펙터 창에서 수정 가능하지만 추후 다른 데이터에서 가져와서 적용하기 
    [SerializeField] private int requiredExp = 10; 
    [SerializeField] private int maxLevel = 30;
    [SerializeField] private float expGrowthMultiplier = 1.3f;

    private const int poolSize = 100;

    // 이벤트
    public event Action<int> OnLevelChanged; // 레벨 변경 시 (현재 레벨)
    public event Action<int, int> OnExpChanged; // 경험치 변경 시 (현재, 최대)
    public event Action OnLevelUpSequenceStart; // 보상 선택 시작 (게임 정지 등)
    public event Action OnLevelUpSequenceEnd;   // 보상 선택 종료 (게임 재개)

    public bool CanGetExp { get; private set; } = true;

    public void PreSpawnExpItems()
    {
        for (int i = 0; i < poolSize; i++)
        {
            ObjectPool.Instance.GetObjectFromPool("EXP_ITEM");
        }
    }

    // 몬스터가 죽을 때 호출: LevelManager.Instance.SpawnExp(현재 위치);
    public void SpawnExp(Vector3 position)
    {
        GameObject expObj = ObjectPool.Instance.GetObjectFromPool("EXP_ITEM");
        expObj.gameObject.SetActive(true);
        expObj.transform.position = position;

        // 경험치 아이템 스크립트에 경험치 양 세팅 추후 적용
        //var expItemScript = expObj.GetComponent<ExpItem>();
        //if (expItemScript != null) expItemScript.SetAmount(expAmount);
    }

    // 플레이어가 아이템을 먹었을 때 호출
    public void AddExp(int amount)
    {
        if (!CanGetExp || currentLevel >= maxLevel) return;

        currentExp += amount; //경험치 증가량 아이템 제작 후 해당 방식이 아닌 다른 방식으로 변경하기
        
        while (currentExp >= requiredExp && currentLevel < maxLevel)
        {
            currentExp -= requiredExp;

            SFXSoundInvokeEvent SFXSoundInvokeEvent = new SFXSoundInvokeEvent(SoundType.Player_LevelUp, vector3zero);
            BattleEventBus.Instance.Publish(SFXSoundInvokeEvent);

            LevelUp();
        }

        OnExpChanged?.Invoke(currentExp, requiredExp);
    }

    private void LevelUp()
    {
        currentLevel++;
        requiredExp = Mathf.RoundToInt(requiredExp * expGrowthMultiplier);

        OnLevelChanged?.Invoke(currentLevel);

        // 보상 타임 시작
        StartRewardSequence();
    }

    private void StartRewardSequence()
    {
        CanGetExp = false;
        // 게임 매니저에게 일시정지 요청하거나 UI 띄우기
        OnLevelUpSequenceStart?.Invoke();
    }

    // 보상 선택 완료 버튼 등에서 호출
    public void EndRewardSequence()
    {
        CanGetExp = true;
        OnLevelUpSequenceEnd?.Invoke();
    }
}