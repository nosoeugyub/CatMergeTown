using UnityEngine;

[System.Serializable]
public class ActiveMission
{
    public Mission missionData { get; private set; }
    public int currentProgress { get; private set; }
    // private MissionClearCondition condition; // missionData 안에 이미 있으므로 불필요

    public ActiveMission(Mission missionData)
    {
        this.missionData = missionData;
        this.currentProgress = 0; // 생성 시 기본값
    }

    /// <summary>
    /// MissionManager가 계산한 실제 진행도를 이 객체에 덮어씁니다.
    /// (UI로 전달하기 위한 목적)
    /// </summary>
    public void SetProgress(int progress)
    {
        this.currentProgress = progress;

        // (선택적) MissionManager가 이미 계산했겠지만, 
        // UI 표시용으로 상한선(Max)을 넘지 않도록 여기서 한 번 더 보정해주는 것이 안전합니다.
        if (missionData != null && missionData.clearCondition != null)
        {
            this.currentProgress = Mathf.Min(progress, missionData.clearCondition.RequiredCount);
        }
    }


}