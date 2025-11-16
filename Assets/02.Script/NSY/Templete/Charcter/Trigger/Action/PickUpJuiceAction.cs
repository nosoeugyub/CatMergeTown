// PickUpJuiceAction.cs (수정본)
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Utill_Eum;

public class PickUpJuiceAction : TriggerAction
{
    [SerializeField] private DisplayStand _displayStand;
    [SerializeField] private LineController _lineController;

    private bool _isTakingJuice = false;

    public override void Execute(GameObject activator)
    {
        if (!activator.TryGetComponent(out CustomerController controller))
        {
            return;
        }

        if (_isTakingJuice == true) return;
        var frontCharacters = _lineController.GetFrontCharacters();
        bool result = false;
        foreach (var character in frontCharacters)
        {
            if (character.gameObject == activator)
            {
                result = true;
                break;
            }
        }
        if (!result) return;

        GameObject juice = _displayStand.TakeJuiceForCustomer();
        if (juice != null)
        {
            controller.StartCoroutine(ReceiveAndJoinNextLineRoutine(controller, juice));
        }
        ;
    }

    public override void Stop(GameObject activator)
    {
        //throw new System.NotImplementedException();
    }

    /// <summary>
    /// 주스를 받는 연출을 실행하고, 연출이 끝나면 계산대 줄에 서도록 하는 관리자 코루틴
    /// </summary>
    private IEnumerator ReceiveAndJoinNextLineRoutine(CustomerController controller, GameObject juice)
    {
        _isTakingJuice = true;
        yield return new WaitUntil(() => controller.IsMove == false);

        // 1. CustomerController의 ReceiveItem 연출(코루틴)이 완전히 끝날 때까지 기다립니다.
        yield return controller.ReceiveItem(juice);
        //주스 가격처리
        LargeNumber price = _displayStand.HandleSale(controller);
        controller.Init_Pay(price);

        //_lineController.Leave(controller);
        // ★ 3. 진열대 줄에서 나가는 경로를 따라 이동
        Transform[] exitPath = _lineController.GetExitPath(controller);

        _lineController.Leave(controller);

        _isTakingJuice = false;

        if (exitPath != null && exitPath.Length > 0)
        {
            yield return controller.MoveAlongPath(exitPath);
        }

        // 2. ReceiveItem이 끝난 후, 콜백처럼 실행될 로직을 여기에 작성합니다.
        Debug.Log($"{controller.name}이(가) 주스 받기 완료, 계산대 줄로 이동 시작.");
        var salesCounter = CraftManager.Instance.GetSalesCounter();
        if (salesCounter == null)
        {
            Debug.LogError($":::: 판매대가 검색되지 않았습니다.");
            yield break;
        }

        salesCounter.Join(controller);

        //var data = Facility.FacilityData.FirstOrDefault(kv => kv.Key.Contains(FacilityKey.SellCounter.ToString()));
        //if (data.Value != null) // 안전장치: SellCounter를 찾았는지 확인
        //{
        //    data.Value.lineController.Join(controller);
        //}
        //else
        //{
        //    Debug.LogError("SellCounter를 찾을 수 없습니다!");
        //}
    }
}