using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class TriggerOpenAnimation : MonoBehaviour
{
    [SerializeField] private Transform _transform;
    private Tween _scaleTween;
    private Tween _delayTween;

    private void OnEnable()
    {
        _transform.localScale = Vector3.zero;

        // 이전 트윈이 남아있다면 정리
        _scaleTween?.Kill();
        _delayTween?.Kill();

        _delayTween = DOVirtual.DelayedCall(0.4f, () =>
        {
            if (_transform == null) return; // 💥 파괴된 경우 방지
            _scaleTween = _transform.DOScale(Vector3.one, 0.6f)
                .SetEase(Ease.OutBack);
        });
    }

    private void OnDisable()
    {
        // 비활성화 시 트윈을 전부 정리해서 안전하게
        _scaleTween?.Kill();
        _delayTween?.Kill();
    }
}