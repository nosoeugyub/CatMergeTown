// FruitTreeData.cs
using UnityEngine;

[CreateAssetMenu(fileName = "FruitTreeData  Data", menuName = "FruitTreeData Data")]
public class FruitTreeData : itemdataaaaaaaaaaaaaaaaaaaaaaaaaa 
{
    [Header("기본 정보")]
    public string treeName = "과일나무";
    public FruitData fruitToDrop; // 이 나무에서 열리는 과일
    public int minDropCount = 3;  // 최소 드랍 개수
    public int maxDropCount = 5;  // 최대 드랍 개수

    [Header("성장 정보")]
    public float regrowthTime = 10f; // 다시 수확 가능해지기까지 걸리는 시간(초)

    [Header("재배 방식")]
    // 이 나무의 '재배 방식'을 ScriptableObject로 연결합니다. (가장 중요한 부분!)
    public Utill_Eum.HarvestType harvestType;
}