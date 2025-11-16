using UnityEngine;

[CreateAssetMenu(fileName = "StageData", menuName = "Scriptable Objects/StageData")]
public class StageData : ScriptableObject
{
    public int Stage; // 현재 몇 번째 스테이지인지
    public UpgradeData[] UpgardaAllList;  //현재 스테이지가 가지고있는 모든 업그레이드 데이터 리스트
}
