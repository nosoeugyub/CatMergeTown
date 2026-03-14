using UnityEngine;
using DG.Tweening;

public abstract class UIEffectBase : MonoBehaviour
{
    [Header("Base Settings")]
    [SerializeField] protected RectTransform rectTransform;
    [SerializeField] protected Animator animator;

    /// <summary>
    /// 연출 시작 전 위치나 상태를 초기화합니다.
    /// </summary>
    public abstract void Prepare();

    /// <summary>
    /// 실제 DOTween 시퀀스를 생성하여 반환합니다.
    /// </summary>
    public abstract Sequence GetEffectSequence();

    // 공통적으로 사용하는 초기화 로직이 있다면 여기에 추가 가능
    protected virtual void Awake()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        if (animator == null)
            animator = GetComponent<Animator>();
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // 애니메이터가 시간에 영향을 받지 않도록 설정
    }

    protected float GetAnimationLength(string stateName)
    {
        if (animator == null) return 0f;

        // 현재 애니메이터에 등록된 클립들을 순회하며 길이를 찾음
        RuntimeAnimatorController ac = animator.runtimeAnimatorController;
        foreach (AnimationClip clip in ac.animationClips)
        {
            if (clip.name.Contains(stateName)) // 클립 이름에 'Apply'가 포함되어 있다면
            {
                return clip.length;
            }
        }
        return 0f;
    }



}