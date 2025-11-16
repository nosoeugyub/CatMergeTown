using DG.Tweening;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum;

public class VacuumStrategy : IActionStrategy
{
    public IEnumerator ExecuteAction(EquipmentData data, Transform userTransform, IInteractable target, Action onComplete)
    {
        // 1. 액션을 수행할 주체(Player)의 Carrier 컴포넌트를 가져옵니다.
        if (userTransform.gameObject.layer == LayerMask.NameToLayer("Player") )
        {
            PlayerCarrier carrier = userTransform.GetComponent<PlayerCarrier>();
            PlayerController conteroller = userTransform.GetComponent<PlayerController>();

            ToolComponent toolcomponet = null;

            if (carrier == null)
            {
                Debug.LogError("VacuumStrategy: PlayerCarrier가 없습니다!");
                onComplete?.Invoke();
                yield break;
            }

            // 2. 💡 EquipmentData에서 이 도구의 "모드"를 가져옵니다.
            ActionType mode = data.availableActions;

            toolcomponet = conteroller.Get_CharacterToolCompoment();

            // 3. PlayerInteraction이 탐지한 모든 대상을 순회합니다.
            // A. 대상이 '떨어진 아이템' (ItemPickup)인 경우
            if (target is ItemPickup item)
            {
                // 💡 모드가 '줍기' 또는 '모두'일 때만 실행
                if (mode == ActionType.Gather || mode == ActionType.All)
                {
                    if (carrier.IsAvailableCarry && item.gameObject.activeInHierarchy)
                    {
                        carrier.StartCoroutine(carrier.AddItem(item.gameObject, toolcomponet.Actiontr, null));
                    }
                }
            }
            // B. 대상이 '나무' (FruitTree)인 경우
            else if (target is FruitTree tree)
            {
                // 💡 모드가 '수확(떨구기)' 또는 '모두'일 때만 실행
                if (mode == ActionType.Harvest || mode == ActionType.All)
                {
                    tree.DropFruits();
                }
            }
        }
        else if (userTransform.gameObject.layer == LayerMask.NameToLayer("Worker"))
        {
            PlayerCarrier carrier = userTransform.GetComponent<PlayerCarrier>();
            AIController conteroller = userTransform.GetComponent<AIController>();

            ToolComponent toolcomponet = null;

            if (carrier == null)
            {
                Debug.LogError("VacuumStrategy: AIController가 없습니다!");
                onComplete?.Invoke();
                yield break;
            }

            // 2. 💡 EquipmentData에서 이 도구의 "모드"를 가져옵니다.
            ActionType mode = data.availableActions;

            toolcomponet = conteroller.Get_CharacterToolCompoment();

            // 3. PlayerInteraction이 탐지한 모든 대상을 순회합니다.
            // A. 대상이 '떨어진 아이템' (ItemPickup)인 경우
            if (target is ItemPickup item)
            {
                // 💡 모드가 '줍기' 또는 '모두'일 때만 실행
                if (mode == ActionType.Gather || mode == ActionType.All)
                {
                    if (carrier.IsAvailableCarry && item.gameObject.activeInHierarchy)
                    {
                        carrier.StartCoroutine(carrier.AddItem(item.gameObject, toolcomponet.Actiontr, null));
                    }
                }
            }
            // B. 대상이 '나무' (FruitTree)인 경우
            else if (target is FruitTree tree)
            {
                // 💡 모드가 '수확(떨구기)' 또는 '모두'일 때만 실행
                if (mode == ActionType.Harvest || mode == ActionType.All)
                {
                    tree.DropFruits();
                }
            }
        }
        else
        {
            Debug.LogError("VacuumStrategy: PlayerCarrier가 없습니다!");
            onComplete?.Invoke();
            yield break;
        }

        // 4. 도구의 1회 사용 사이클 시간(쿨타임)만큼 대기합니다.
        // (이래야 PlayerController가 이 코루틴 종료 후 다음 사이클을 시작합니다)
        yield return new WaitForSeconds(data.actionDuration);

        // 5. PlayerController에게 "도구 사용 1사이클 완료" 신호를 보냅니다.
        // (이 onComplete가 PlayerController의 isInteracting을 false로 만듭니다)
        onComplete?.Invoke();
    }
}