using UnityEngine;

//주스 만들어 내놓는 트리거
public class JuiceMakerHasJuiceCondition : TriggerCondition
{
    public override bool IsMet(GameObject activator)
    {
        // 이 트리거는 JuiceMaker의 자식이므로, 부모에서 JuiceMaker를 찾을 수 있음
        var juiceMaker = GetComponentInParent<JuiceMaker>();
        return juiceMaker != null && juiceMaker.CompletedJuiceCount > 0;

    }

    private void OnDisable()
    {
        
    }
}