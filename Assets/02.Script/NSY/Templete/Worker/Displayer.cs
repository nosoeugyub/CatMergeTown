using System.Collections;
using UnityEngine;

public class Displayer : Worker
{
    private DisplayStand _targetDisplayStand;
    private JuiceMaker _targetJuiceMaker;

    protected override void PostInitialize()
    {
        int id = 0;
        switch (_juiceType)
        {
            case Utill_Eum.JuiceType.Strawberry: id = 0; break;
            case Utill_Eum.JuiceType.Blueberry: id = 1; break;
            case Utill_Eum.JuiceType.Lemon: id = 2; break;
            case Utill_Eum.JuiceType.Coconut: id = 3; break;
            case Utill_Eum.JuiceType.Apple: id = 4; break;
        }

        var displayStand = CraftManager.Instance.GetDisplayStand((CRAFT_NUMBER)id);
        if (displayStand != null) _targetDisplayStand = displayStand;
        else Debug.LogError($":::: Display is null");

        var juiceMaker = CraftManager.Instance.GetJuiceMaker((CRAFT_NUMBER)id);
        if (juiceMaker != null) _targetJuiceMaker = juiceMaker;
        else Debug.LogError($":::: JuiceMaker is null");

        StartCoroutine(Cor_Ready());

    }

    private bool _continueFlag = false;

    private IEnumerator Cor_Ready()
    {
        while(true)
        {
            _continueFlag = false;
            // 만들어진 주스 개수가 0개보다 많다면
            if (_targetJuiceMaker.CompletedJuiceCount > 0)
            {

                yield return StartCoroutine(MoveToJuiceMaker());
                if (_continueFlag) continue;

                yield return StartCoroutine(PickupToJuiceMaker());
                yield return StartCoroutine(MoveToDisplayStand());
                yield return new WaitUntil(() => _carrier.CurrentItemCount <= 0);
            }

            yield return null;
        }
       
    }

    private IEnumerator PickupToJuiceMaker()
    {
        while(_carrier.IsAvailableCarry == true)
        {
            var item = _targetJuiceMaker.PopJuice();
            if (item == null) yield break;
            yield return _carrier.StartCoroutine(_carrier.AddItem(item));
        }
    }


    private IEnumerator MoveToJuiceMaker()
    {
        Move(_targetJuiceMaker.DisplayWokrerPosition.position);
        while(_movement.IsMove == true)
        {
            if (_targetJuiceMaker.CompletedJuiceCount <= 0)
            {
                _continueFlag = true;
                yield break;
            }
            yield return null;
        }
    }

    private IEnumerator MoveToDisplayStand()
    {
        Move(_targetDisplayStand.DisplayWokrerPosition.position);
        yield return new WaitUntil(() => _movement.IsMove == false);
    }
}
