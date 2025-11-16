using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//막대기로직
public class RodStrategy : IActionStrategy
{
    public IEnumerator ExecuteAction(EquipmentData data, Transform userTransform, Collider[] hitColliders, int numFound, Action onComplete)
    {
        Debug.Log("막대기 수확 연출 및 드롭 명령 시작!");

        for (int i = 0; i < numFound; i++)
        {
            Collider hit = hitColliders[i];

            if (hit.TryGetComponent(out FruitTree tree))
            {
                // 💡 막대기의 고유 동작: 나무에 Harvest 명령 (열매 드롭)
      
            }
        }
        // 막대기의 고유 동작 시간만큼 대기 (연출 시간)
        yield return new WaitForSeconds(data.actionDuration);
        onComplete?.Invoke();
    }

    public IEnumerator ExecuteAction(EquipmentData data, Transform userTransform, IInteractable targets, Action onComplete)
    {
        throw new NotImplementedException();
    }
}