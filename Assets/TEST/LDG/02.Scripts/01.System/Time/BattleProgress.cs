
using UnityEngine;

[System.Serializable]
[RegisterService(priority: 1)]
public class BattleProgress
{
    [Header("Session Settings")]
    [SerializeField] private float targetSessionMinutes = 15.0f; // 기준 목표 시간

    [Header("Experience Settings")]
    [SerializeField] private float baseExp = 10.0f;
    [SerializeField] private float expGrowthPerMinute = 2.5f;

    [Header("Enemy Stat Multipliers")]
    [SerializeField] private float hpGrowthCurve = 1.5f;
    [SerializeField] private float damageGrowthCurve = 1.5f;

    private float _elapsedTime = 0.0f;
    // --- 기본 시간 정보 ---

    public float TotalTime_s => targetSessionMinutes * 60f;

    public float ElapsedTime => _elapsedTime;
    public float TotalMinutes => _elapsedTime / 60.0f;

    public BattleProgress()
    {
        _elapsedTime = 0f;
    }


    public void UpdateTime(float deltaTime)
    {
        _elapsedTime += deltaTime;
    }

    public float GetCurrentBaseExp()
    {
        //1분 전까지는 기본 Exp로 받고 이후부터는 30초마다 증가된 값을 적용받음
        if (TotalMinutes < 1f) return baseExp;

        float steppedMinutes = Mathf.Floor(TotalMinutes / 0.5f) * 0.5f;
        return baseExp + (steppedMinutes * expGrowthPerMinute);
    }

    // --- 스탯 배율 계산 (예: 체력 배율) ---
    /// <summary>
    /// 시간에 따른 적 스탯 배율을 반환합니다. (진행도에 따른 가중치)
    /// </summary>
    public float GetStatMultiplier(float growthFactor = 1.5f)
    {
        // 1분 미만일 때는 배율 1.0 유지
        if (TotalMinutes < 1f) return 1f;

        // 1. 1분을 제외한 나머지 시간 계산
        float extraTime = TotalMinutes - 1f;

        // 2. 0.5분(30초) 단위로 '내림' 처리 (계단 생성)
        // 예: 1.4분 -> 0.0분 증가 | 1.5분 -> 0.5분 증가
        float steppedExtra = Mathf.Floor(extraTime / 0.5f) * 0.5f;

        // 3. 최종 유효 시간 적용 (기본 1분 + 계단식 추가 시간)
        float effectiveMinutes = 1f + steppedExtra;

        return growthFactor * effectiveMinutes;
    }




}