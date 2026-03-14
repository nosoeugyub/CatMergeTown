using UnityEngine;
using DG.Tweening;

public class FireWorkEffect : UIEffectBase
{
    
    [Header("Firework Settings")]
    [SerializeField] private Vector2 startPos = new Vector2(0, -500);
    [SerializeField] private Vector2 targetPos = new Vector2(0, 200);
    [SerializeField] private float duration = 0.7f;
    [SerializeField] private Ease moveEase = Ease.OutCubic;

    public override void Prepare()
    {
        // 연출 시작 전 초기화
        rectTransform.DOKill(false);

        rectTransform.anchoredPosition = startPos;
        Debug.Log(rectTransform.anchoredPosition);

        if (animator != null)
        {
            animator.SetTrigger("Wait");
        }
    }

    public override Sequence GetEffectSequence()
    {
        Sequence seq = DOTween.Sequence();
        
        // 1. 목표 지점으로 이동
        seq.Append(rectTransform.DOAnchorPos(targetPos, duration).SetEase(moveEase))
           // 2. 도착 즉시 애니메이터 트리거 실행
           .AppendCallback(() =>
           {
               if (animator != null)
                    animator.SetTrigger("Apply");
           });

        float clipLength = GetAnimationLength("FireWork");
        seq.AppendInterval(clipLength);

        return seq
            .SetUpdate(UpdateType.Normal, true) //UnscaledTime으로 업데이트(시간 영향 X)
            .SetLink(gameObject);
    }
}