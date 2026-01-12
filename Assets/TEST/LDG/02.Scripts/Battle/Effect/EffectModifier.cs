using UnityEngine;


//게임 내 무기마다 고유의 파티클을 가지고 있고 무기의 효과 범위나 유지 시간들이 변동될 수 있기에
//파티클 시스템에서 현재 설정되어있는 시간 또는 사이즈를 쉽게 조절 할 수 있도록 합니다.
public class EffectModifier : MonoBehaviour, IWeaponEffect
{
    [SerializeField] private ParticleSystem currenParticleSystem;

    private void Awake()
    {
        currenParticleSystem = GetComponent<ParticleSystem>();
    }


    /// <summary>
    /// 파티클 내 데이터들의 수치값을 초기화 및 변경
    /// </summary>
    /// <param name="lifeTime"></param>
    /// <param name="range"></param>
    public void InitEffect(float lifeTime, float range)
    {
        if (currenParticleSystem == null) return;

        var main = currenParticleSystem.main;

        main.startLifetime = lifeTime;

        //파티클시스템에서는 지름으로 바로 사용하기 때문에 2배 곱셈
        main.startSize = range *2f;
    }

    public void PlayEffect()
    {
        if (currenParticleSystem == null) return;

        // 팁: 이미 재생 중일 수도 있으니, 
        // 깔끔하게 멈추고(초기화하고) 다시 재생하는 것이 타격감에 좋습니다.
        currenParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        currenParticleSystem.Play();
    }

    public void StopEffect()
    {
        currenParticleSystem.Stop();
    }


}