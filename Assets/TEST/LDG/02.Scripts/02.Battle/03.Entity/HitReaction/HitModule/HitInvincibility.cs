using Cysharp.Threading.Tasks;
using System;
using System.Collections;
using System.Threading;
using UnityEngine;

public class HitInvincibility : MonoBehaviour
{
    // 값(float) 대신 값을 가져오는 방법(Func)을 저장
    private Func<float> _durationGetter;

    [Header("Settings")]
    [SerializeField] private bool useVisualFeedback = true;
    [SerializeField] private float blinkInterval = 0.1f;

    // 내부 상태
    private float _currentTimer = 0f;
    public bool IsInvincible => _currentTimer > 0f;

    private Renderer[] _renderers;

    // UniTask 제어를 위한 취소 토큰 소스
    private CancellationTokenSource _blinkCts;

    private void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>();
    }

    private void Update()
    {
        // 타이머 로직은 Update에서 정확하게 프레임 단위로 처리
        if (_currentTimer > 0f)
        {
            _currentTimer -= Time.deltaTime;

            if (_currentTimer <= 0f)
            {
                OnInvincibilityEnd();
            }
        }
    }

    private void OnDisable()
    {
        // 오브젝트가 꺼질 때 안전하게 취소 및 정리
        CancelBlinkTask();
        _currentTimer = 0f;
        SetRenderersEnabled(true);
    }

    // --- 외부 공개 메서드 ---

    public void Initialize(Func<float> durationGetterSource)
    {
        _durationGetter = durationGetterSource;
    }

    public void TriggerOnHit()
    {
        // 연결된 Getter가 없으면 기본값 0.5초
        float duration = _durationGetter != null ? _durationGetter.Invoke() : 0.5f;
        StartInvincibility(duration);
    }

    public void ForceInvincibility(float duration)
    {
        StartInvincibility(duration);
    }

    // --- 내부 로직 ---

    private void StartInvincibility(float duration)
    {
        // 기존 남은 시간보다 길 때만 갱신
        if (duration > _currentTimer)
        {
            _currentTimer = duration;

            // 시각 효과 시작 (이미 실행 중이면 취소하고 재시작하지 않고 유지해도 되지만, 깔끔하게 재시작)
            if (useVisualFeedback)
            {
                // 기존 깜빡임이 돌고 있다면 취소
                CancelBlinkTask();

                // 새로운 토큰 생성 및 실행
                _blinkCts = new CancellationTokenSource();
                BlinkRoutineAsync(_blinkCts.Token).Forget();
            }
        }
    }

    private void OnInvincibilityEnd()
    {
        _currentTimer = 0f;

        // 깜빡임 중지 및 리소스 정리
        CancelBlinkTask();
        SetRenderersEnabled(true);
    }

    // --- UniTask 변환된 깜빡임 로직 ---

    private async UniTaskVoid BlinkRoutineAsync(CancellationToken token)
    {
        // 밀리세컨드 단위 변환 (UniTask.Delay 최적화를 위해)
        int delayMs = (int)(blinkInterval * 1000);

        try
        {
            // 타이머가 살아있는 동안 반복
            while (_currentTimer > 0f)
            {
                // 1. 끄기
                SetRenderersEnabled(false);
                // Delay는 CancellationToken을 받아야 중도 취소 가능
                await UniTask.Delay(delayMs, cancellationToken: token);

                // 2. 켜기
                SetRenderersEnabled(true);
                await UniTask.Delay(delayMs, cancellationToken: token);
            }
        }
        catch (OperationCanceledException)
        {
            // 토큰이 취소되었을 때 발생하는 예외 (정상적인 흐름이므로 무시)
        }
        finally
        {
            // 작업이 끝나거나 취소되었을 때 확실하게 켜주기 (안전장치)
            SetRenderersEnabled(true);
        }
    }

    private void CancelBlinkTask()
    {
        if (_blinkCts != null)
        {
            _blinkCts.Cancel();
            _blinkCts.Dispose();
            _blinkCts = null;
        }
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (_renderers == null) return;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null) _renderers[i].enabled = enabled;
        }
    }
}