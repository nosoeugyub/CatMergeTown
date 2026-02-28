using UnityEngine;
using DG.Tweening;

public class UIEffectManager : MonoBehaviour
{
    // 관리할 서브 효과들 (인스펙터에서 할당하거나 동적 생성)
    [SerializeField] private UIEffectBase currentEffect;

    [ContextMenu("Test Play")] // 인스펙터 우클릭으로 테스트 가능
    public void PlayRewardEffect()
    {
        if (currentEffect == null) return;

        // 1. 준비
        currentEffect.Prepare();

        // 2. 실행
        currentEffect.GetEffectSequence().Play();
    }
}