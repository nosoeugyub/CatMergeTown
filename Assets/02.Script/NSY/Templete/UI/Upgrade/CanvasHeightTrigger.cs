using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(Collider))]
public class CanvasHeightTrigger_DOTween : MonoBehaviour
{
    [Header("조절 대상 Canvas RectTransform")]
    [SerializeField] private RectTransform _targetCanvas;

    [Header("트리거 시 변경할 높이값")]
    [SerializeField] private float _targetHeight = 300f;

    [Header("트윈 지속 시간")]
    [SerializeField] private float _tweenDuration = 0.4f;

    [Header("플레이어 레이어 이름")]
    [SerializeField] private string _playerLayerName = "Player";

    private float _originalHeight;
    private Tweener _heightTweener;
    private bool _isInside = false;
    private GameObject _currentTarget;

    private int _playerLayer;

    private void Awake()
    {
        _playerLayer = LayerMask.NameToLayer(_playerLayerName);

        if (_targetCanvas != null)
            _originalHeight = _targetCanvas.sizeDelta.y;
        else
            Debug.LogWarning($"[{name}] Target Canvas가 지정되지 않았습니다.");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer != _playerLayer)
            return;

        if (_isInside || _targetCanvas == null)
            return;

        _isInside = true;
        _currentTarget = other.gameObject;

        TweenToHeight(_targetHeight);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.layer != _playerLayer)
            return;

        if (!_isInside || other.gameObject != _currentTarget)
            return;

        _isInside = false;
        RestoreHeight();
    }

    private void OnDisable()
    {
        // 💡 트리거가 비활성화될 때도 자동 복귀
        if (_isInside)
        {
            _isInside = false;
            RestoreHeight();
        }
    }

    private void TweenToHeight(float targetHeight)
    {
        if (_heightTweener != null && _heightTweener.IsActive())
            _heightTweener.Kill();

        float startHeight = _targetCanvas.sizeDelta.y;
        _heightTweener = DOVirtual.Float(startHeight, targetHeight, _tweenDuration, (h) =>
        {
            Vector2 size = _targetCanvas.sizeDelta;
            size.y = h;
            _targetCanvas.sizeDelta = size;
        }).SetEase(Ease.OutQuad);
    }

    private void RestoreHeight()
    {
        if (_targetCanvas == null)
            return;

        TweenToHeight(_originalHeight);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
        Collider col = GetComponent<Collider>();
        if (col != null)
            Gizmos.DrawCube(col.bounds.center, col.bounds.size);
    }
#endif
}
