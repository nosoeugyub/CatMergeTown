// Scripts/Triggers/Actions/DepositItemsAction.cs
using UnityEngine;
using System.Collections;

public class DepositItemsAction : TriggerAction
{
    public float depositInterval = 0.1f;
    private bool isDepositing = false;
    private Coroutine _coroutine;

    public override void Execute(GameObject activator)
    {
        if (isDepositing) return;

        // 플레이어 또는 일꾼인지 확인
        if (activator.layer == LayerMask.NameToLayer("Player") || activator.layer == LayerMask.NameToLayer("Worker"))
        {
            var carrier = activator.GetComponent<PlayerCarrier>();
            var juiceMaker = GetComponentInParent<JuiceMaker>();

            if (carrier == null || juiceMaker == null) return;

            // 1. 캐리어에 필요한 과일이 있는지 확인
            // 2. [추가] 제작대에 과일을 더 넣을 공간이 있는지 확인 (juiceMaker.IsFruitBufferFull 프로퍼티 필요)
            if (carrier.HasItem(juiceMaker.RequiredFruit) && !juiceMaker.IsFruitBufferFull)
            {
                if (_coroutine != null) StopCoroutine(_coroutine);
                _coroutine = StartCoroutine(DepositRoutine(carrier, juiceMaker));
            }
        }
    }

    private IEnumerator DepositRoutine(PlayerCarrier carrier, JuiceMaker juiceMaker)
    {
        isDepositing = true;

        // 반복 조건: 캐리어에 과일이 있고 AND 제작대에 공간이 있을 때
        while (carrier.HasItem(juiceMaker.RequiredFruit) && !juiceMaker.IsFruitBufferFull)
        {
            // 1. 캐리어에서 과일 꺼내기 (재화 차감 등은 PopItem 내부에서 처리됨)
            GameObject item = carrier.PopItem(juiceMaker.RequiredFruit);

            if (item != null)
            {
                // 2. 과일 활성화 및 초기화
                item.SetActive(true);
                item.transform.localScale = Utill_Standard.vector3one;
                // 3. 제작대에 과일 투입 코루틴 시작
                juiceMaker.StartCoroutine(juiceMaker.AddFruit(item));
            }
            else
            {
                // 예기치 않게 아이템을 못 꺼낸 경우 중단
                break;
            }

            yield return new WaitForSeconds(depositInterval);
        }

        isDepositing = false;
        _coroutine = null;
    }

    public override void Stop(GameObject activator)
    {
        if (_coroutine != null)
        {
            StopCoroutine(_coroutine);
            _coroutine = null;
        }
        isDepositing = false;
    }
}