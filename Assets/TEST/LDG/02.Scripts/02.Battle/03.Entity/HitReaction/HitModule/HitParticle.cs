using UnityEngine;

public class HitParticle : MonoBehaviour
{
    //주어진 피격 상태에 따른 파티클 효과 재생을 담당하는 컴포넌트

    //어떤 파티클을 적용할건지 데이터로 참조할 수 있도록 설정(매개변수)
    public void Play(HitEffectData data, Vector3 pos)
    {
        //data내의 파티클 타입을 가져와서 파티클을 관리하는 시스템에 해당 타입을 전달해 파티클 효과를 현재 위치에 재생하도록 요청

        BattleEventBus.Instance.Publish(new HitEffectEvent
        {
            particleType = data.particleType,
            position = pos
        });

    }

}