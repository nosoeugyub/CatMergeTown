using DG.Tweening;
using System;
using UnityEngine;

/// <summary>
/// 주스 제작 베이직 연출
/// </summary>
public class JuiceMakerBasicCraftProduction : JuiceCraftProduction
{
    public override void StartProduction(GameObject fruit)
    {
        if (fruit == null)
        {
            return;
        }

        // 주스에 사용될 재료 오브젝트를 0.2초간 사이즈를 줄이고, Destroy합니다.
        fruit.transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack).
            OnComplete(() =>
            {
                Destroy(fruit);
            });
    }


    public override void StopProduction(Action onComplete = null)
    {
        // 전달받은 Action이 있다면 실행해줍니다.
        // 기본적으로 JuiceMaker에 AddJuice를 실행합니다.
        onComplete?.Invoke();
    }
}
