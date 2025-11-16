// InstantHarvestStrategy.cs
using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

//즉시 수확
public class InstantHarvestStrategy : IHarvestingStrategy
{
    public IEnumerator Harvest(FruitTree ownerTree, GameObject actor)
    {
        Debug.Log($"{ownerTree.name}을(를) 흔들어 수확 연출 시작.");
        // 💡 3. 과일 드롭 연출 시작 (Coroutine으로 실행)
        ownerTree.StartCoroutine(DropAttachedFruitsRoutine(ownerTree));

        // DropAttachedFruitsRoutine의 yield return을 기다립니다.
        yield return DropAttachedFruitsRoutine(ownerTree);
    }

    private IEnumerator DropAttachedFruitsRoutine(FruitTree ownerTree)
    {
        List<GameObject> fruits = ownerTree.GetAttachedFruits();

        // 1. 달린 과일이 남아 있는지 확인합니다.
        // 현재 로직상 FruitTree.HarvestRoutine에서 이미 currentHarvestCount가 검사되지만, 안전하게 확인합니다.
        bool hasFruitToDrop = fruits.Any(f => f.activeInHierarchy);

        if (!hasFruitToDrop) yield break;

        // 2. 나무에 달린 과일 중 하나를 찾아 숨깁니다.
        foreach (var fruit in fruits)
        {
            fruit.gameObject.SetActive(false);
        }
        // 3. DropFruits()를 호출하여 바닥에 떨어지는 연출을 **1회** 실행합니다.
        // DropFruits() 내부에서 currentHarvestCount가 1 감소됩니다.
        ownerTree.DropFruits();

        // 4. 짧은 간격 대기 후 루틴 종료
        yield return new WaitForSeconds(ownerTree.dropInterval);
    }
}