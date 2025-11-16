// HarvestingStrategy.cs
using System.Collections;
using UnityEngine;

// 모든 재배 방식은 이 클래스를 상속받아야 합니다.
public abstract class HarvestingStrategy : ScriptableObject
{
    [Header("공통 설정")]
    public string strategyName = "기본 재배 방식";

    // 재배 연출을 위한 코루틴입니다.
    // ownerTree: 이 재배를 실행하는 나무 자기 자신
    // actor: 재배를 시도하는 플레이어
    public abstract IEnumerator Harvest(FruitTree ownerTree, GameObject actor);
}