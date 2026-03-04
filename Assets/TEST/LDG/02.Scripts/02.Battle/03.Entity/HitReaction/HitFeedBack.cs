using DG.Tweening;
using UnityEngine;
using UnityEngine.AI;
using static GlobalEnum;

//피격 텍스트는 상시 보유하고 있어야함
[RequireComponent(typeof(HitText))] 
public class HitFeedBack : MonoBehaviour, IHitEffectReceiver
{
    [Header("Modules")]
    [SerializeField] private HitFlash flashModule;
    [SerializeField] private HitKnockback knockbackModule;
    [SerializeField] private HitText textModule;
    [SerializeField] private HitParticle particleModule;

    // 현재 실행 중인 이펙트의 우선순위 기록
    private HitEffectPriority _currentPriority = HitEffectPriority.None; // None은 0이나 가장 낮은 값 가정

    private void Awake()
    {
        if(flashModule == null)     flashModule = GetComponent<HitFlash>();
        if(knockbackModule == null) knockbackModule = GetComponent<HitKnockback>();
        if(textModule == null)      textModule = GetComponent<HitText>();
        if(particleModule == null)   particleModule = GetComponent<HitParticle>();
    }

    private void OnEnable()
    {
        _currentPriority = HitEffectPriority.None;
    }

    public void ApplyHitEffect(HitContext context)
    {
        // 1. 데미지 텍스트는 우선순위와 상관없이 항상 뜹니다 (일반적인 게임 로직)
        if (textModule != null)
            textModule.ShowDamageText(context.damage);

        // 2. 우선순위 체크: 더 중요한 연출이 실행 중이면 무시
        if (!CanOverride(context.effectData.priority))
            return;

        // 우선순위 갱신
        _currentPriority = context.effectData.priority;

        // 3. 각 모듈 실행
        if (flashModule != null)
            flashModule.Play(context.effectData);

        if (knockbackModule != null)
            knockbackModule.Play(context.effectData, transform.forward); // 피격 방향 필요 시 수정 가능

        if (particleModule != null)
        {
            particleModule.Play(context.effectData, context.hitPoint);
        }
    }

    private bool CanOverride(HitEffectPriority incoming)
    {
        // 들어오는 우선순위가 현재보다 같거나 높아야 교체 가능
        return incoming >= _currentPriority;
    }

    // 연출이 끝났을 때 우선순위를 초기화하는 메서드가 필요하다면 추가 가능
    // 혹은 단순히 시간이 지나면 낮은 우선순위도 받을 수 있게 할지 결정 필요
    public void ResetPriority()
    {
        _currentPriority = HitEffectPriority.None;
    }

}
