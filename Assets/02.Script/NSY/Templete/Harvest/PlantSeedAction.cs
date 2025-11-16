// PlantSeedAction.cs
using System.Collections;
using UnityEngine;

public class PlantSeedAction : InteractionAction
{
    private SeedPlot _seedPlot;
    private float _plantingTime = 0.5f; // 씨앗 심는 데 걸리는 시간 (애니메이션 시간 등)

    public PlantSeedAction(SeedPlot seedPlot, float plantingTime = 0.5f)
    {
        _seedPlot = seedPlot;
        _plantingTime = plantingTime;
    }

    public override IEnumerator Execute(GameObject actor)
    {
        this.actor = actor;
        isInterrupted = false;

        // TODO: 플레이어의 '씨앗 심기' 애니메이션 재생
        // actor.GetComponent<Animator>().SetTrigger("Planting");

        Debug.Log("씨앗 심기 시작...");

        float timer = 0f;
        while (timer < _plantingTime)
        {
            // 중단 신호(isInterrupted)가 오면 즉시 코루틴 종료
            if (isInterrupted)
            {
                Debug.Log("씨앗 심기 중단됨");
                yield break;
            }
            timer += Time.deltaTime;
            yield return null;
        }

        // 시간이 다 지나고 중단되지 않았다면 '심기' 완료
        if (!isInterrupted)
        {
            Debug.Log("씨앗 심기 완료!");
            _seedPlot.Plant(); // SeedPlot에 완료 신호 전송
            Complete();        // PlayerController에 완료 신호 전송
        }
    }

    public override void Stop()
    {
        // TODO: 플레이어 '씨앗 심기' 애니메이션 중지
        // if(actor != null)
        // {
        //     actor.GetComponent<Animator>().SetTrigger("Idle");
        // }
        base.Stop();
    }
}