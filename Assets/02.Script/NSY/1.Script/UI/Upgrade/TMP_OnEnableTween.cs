using UnityEngine;
using DG.Tweening;
using TMPro;

[RequireComponent(typeof(TextMeshProUGUI))]
public class TMP_OnEnableTween : MonoBehaviour
{
    private TextMeshProUGUI _text;
    private Sequence _tweenSequence;

    [Header("Tween Settings")]
    [SerializeField] private float _duration = 1f;
    [SerializeField] private Vector3 _minScale = new Vector3(0.8f, 0.8f, 0.8f);
    [SerializeField] private Ease _easeType = Ease.Linear;

    private void Awake()
    {
        _text = GetComponent<TextMeshProUGUI>();
    }

    private void OnEnable()
    {
        // 이전 시퀀스가 남아있으면 정리
        _tweenSequence?.Kill();
        _tweenSequence = null;

        // 시작 스케일 세팅
        transform.localScale = _minScale;

        // 두트윈 시퀀스 시작
        _tweenSequence = DOTween.Sequence()
            .Append(transform.DOScale(Vector3.one, _duration).SetEase(_easeType))
            .Append(transform.DOScale(_minScale, _duration).SetEase(_easeType))
            .SetLoops(-1, LoopType.Restart);
    }

    private void OnDisable()
    {
        // 비활성화 시 트윈 종료 및 null 처리
        if (_tweenSequence != null)
        {
            _tweenSequence.Kill();
            _tweenSequence = null;
        }

        // 혹시 꺼질 때 스케일 초기화 원하면 아래 한 줄 추가
        // transform.localScale = Vector3.one;
    }
}
