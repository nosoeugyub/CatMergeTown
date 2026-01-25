using UnityEngine;
using System.Collections;
using System;
using Cysharp.Threading.Tasks;
using System.Threading;
using System.Linq.Expressions; // UniTask 네임스페이스 추가

[RequireComponent(typeof(Renderer))]
public class TelegraphVisualizer : MonoBehaviour
{
    private TelegraphData _data;
    private float _timer;
    private Renderer _renderer;

    // 추적 대상들
    private Transform _owner;
    private Transform _aimTarget;

    // 상대값 오프셋
    private Vector3 _relativePosOffset;
    private Quaternion _relativeRotOffset;

    private Action _onCompleteCallback;
    private Action _onReturnToPool; // 풀 반환을 위한 콜백

    CancellationTokenSource _cts;

    private static readonly int ColorProp = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock _propBlock;

    private void Awake()
    {
        _renderer = GetComponentInChildren<Renderer>();
        _propBlock = new MaterialPropertyBlock(); // 메모리 할당 최소화
    }
    private void OnDisable()
    {
        // 비활성화(풀 반환 등) 될 때 반드시 토큰 취소
        CancelAndDisposeToken();
    }


    /// <summary>
    /// 오브젝트 풀에서 꺼낸 후 초기화할 때 호출합니다.
    /// </summary>
    /// <param name="onReturnToPool">종료 시 풀로 반환하는 로직 (예: () => pool.Release(this))</param>
    public void Initialize(TelegraphData data, Vector3 baseRotation, Transform owner = null, Transform aimTarget = null, Action onComplete = null, Action onReturnToPool = null)
    {
        CancelAndDisposeToken();

        _data = data;
        _owner = owner;
        _aimTarget = aimTarget;
        _onCompleteCallback = onComplete;
        _onReturnToPool = onReturnToPool; // 반환 콜백 저장
        _timer = 0f;

        _cts = new CancellationTokenSource();

        // 풀링된 오브젝트는 꺼져있을 수 있으므로 켜주기
        gameObject.SetActive(true);

        // 1. 스케일 적용
        transform.localScale = _data.scale;

        // 2. 위치 설정
        if(data.lookAtTarget && owner != null && aimTarget != null)
        {
            Vector3 center = (owner.position + aimTarget.position) * 0.5f;
            Vector3 finalPosition = center + Vector3.up * _data.yOffset;
            transform.position = finalPosition;
        }
        else if(aimTarget != null)
        {
            transform.position = aimTarget.position;
        }


           

        // 3. 회전 설정
        if (_data.lookAtTarget && _aimTarget != null)
        {
            Quaternion lookRot = GetLookRotation(_aimTarget.position);
            transform.rotation = lookRot * Quaternion.Euler(_data.rotationOffset);
        }
        else
        {
            transform.rotation = Quaternion.Euler(baseRotation);
        }

        // 4. 추적 오프셋 계산
        if (_owner != null)
        {
            _relativePosOffset = _owner.InverseTransformPoint(transform.position);

            if (!_data.trackTarget)
            {
                _relativeRotOffset = Quaternion.Inverse(_owner.rotation) * transform.rotation;
            }
        }

        // 5. 메테리얼 설정 (PropertyBlock 사용)
        ApplyVisualSettings();

        

        // 6. 실행
        ProcessTelegraph().Forget();
    }

    private void ApplyVisualSettings()
    {
        if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
        if (_renderer == null) return;

        // 재사용 시 메테리얼 인스턴스 생성(new Material)을 방지하고 SharedMaterial 사용
        if (_data.overrideMaterial != null)
        {
            _renderer.sharedMaterial = _data.overrideMaterial;
        }

        // 초기 색상 설정 (MaterialPropertyBlock 사용)
        _renderer.GetPropertyBlock(_propBlock);
        if (_data.progressCurve != null && _data.progressCurve.length > 0)
        {
            float startCurveVal = _data.progressCurve.Evaluate(0);
            Color initColor = Color.Lerp(_data.startColor, _data.endColor, startCurveVal);
            _propBlock.SetColor(ColorProp, initColor);
        }
        _renderer.SetPropertyBlock(_propBlock);
    }

    private Quaternion GetLookRotation(Vector3 targetPos)
    {
        Vector3 dir = targetPos - transform.position;
        if (_data.lockYAxis) dir.y = 0;

        if (dir == Vector3.zero) return transform.rotation;
        return Quaternion.LookRotation(dir);
    }

    private async UniTaskVoid ProcessTelegraph()
    {
        // 풀링 환경: Disable되면(풀로 돌아가면) 작업 취소
        var token = _cts.Token;
        try
        {
            while (_timer < _data.duration)
            {
                if (token.IsCancellationRequested) return;

                _timer += Time.deltaTime;
                float progress = _timer / _data.duration;
                float curveValue = _data.progressCurve.Evaluate(progress);

                // 색상 업데이트 (PropertyBlock 사용)
                if (_renderer != null)
                {
                    Color currentColor = Color.Lerp(_data.startColor, _data.endColor, curveValue);

                    _renderer.GetPropertyBlock(_propBlock);
                    _propBlock.SetColor(ColorProp, currentColor);
                    _renderer.SetPropertyBlock(_propBlock);
                }

                //UpdateTransform();

                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            FinishTelegraph();
        }
        catch (OperationCanceledException)
        {
           //풀 반환
        }
        
    }

    private void UpdateTransform()
    {
        if (_owner != null)
        {
            transform.position = _owner.TransformPoint(_relativePosOffset);
        }

        if (_data.lookAtTarget && _data.trackTarget && _aimTarget != null)
        {
            Quaternion lookRot = GetLookRotation(_aimTarget.position);
            transform.rotation = lookRot * Quaternion.Euler(_data.rotationOffset);
        }
        else if (_owner != null)
        {
            transform.rotation = _owner.rotation * _relativeRotOffset;
        }
    }

    private void FinishTelegraph()
    {
        // 공격 판정 콜백
        _onCompleteCallback?.Invoke();

        // 풀 반환 처리
        if (_onReturnToPool != null)
        {
            _onReturnToPool.Invoke(); // 예: pool.Release(this) 호출
        }
        else
        {
            // 콜백이 없으면 단순히 비활성화 (기본적인 풀링 대응)
            gameObject.SetActive(false);
        }
    }

    public void StopTelegraph()
    {
        CancelAndDisposeToken();
        gameObject.SetActive(false);
    }

    private void CancelAndDisposeToken()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = null;
        }
    }
}