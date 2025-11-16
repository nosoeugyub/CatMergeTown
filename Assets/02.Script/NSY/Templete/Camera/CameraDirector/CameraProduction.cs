using System;
using UnityEngine;

public abstract class CameraProduction : MonoBehaviour
{
    [SerializeField] private int _priority = 0; // 높을수록 우선순위 높음

    protected bool _isProducing = false; // 현재 연출이 재생 중인지
    protected bool _isCompleted = false; // 연출이 정상적으로 완료되었는지
    protected Camera _camera;

    public int Priority => _priority;
    public bool IsProducing => _isProducing;
    public bool IsCompleted => _isCompleted;

    // 연출이 자연스럽게 완료되었을 때 Director에게 알리는 이벤트
    public event Action<CameraProduction> OnProductionCompleted;
    // 연출이 강제 종료되었을 때 (예: 더 높은 우선순위 진입 또는 영역 이탈) Director에게 알리는 이벤트
    public event Action<CameraProduction> OnProductionForceStopped;

    // Director가 연출 시작 시 호출하는 메서드
    public void StartProduction(Camera mainCamera)
    {
        if (_isProducing)
        {
            Debug.LogWarning($"[{GetType().Name}] Already producing!");
            return;
        }

        _camera = mainCamera;
        _isProducing = true;
        _isCompleted = false;

        OnStartProduction();
    }

    // Director 또는 다른 연출에 의해 중단될 때 호출되는 메서드
    public void StopProduction(bool forced)
    {
        if (!_isProducing)
        {
            return;
        }

        _isProducing = false;

        OnStopProduction(forced);

        // 강제 종료인 경우만 이벤트 발생
        if (forced)
        {
            OnProductionForceStopped?.Invoke(this);
        }
    }

    // 자식 클래스가 연출을 끝냈다고 Director에게 알리기 위해 호출하는 메서드
    protected void CompleteProduction()
    {
        if (!_isProducing)
        {
            return;
        }

        _isCompleted = true;
        _isProducing = false;

        OnProductionCompleted?.Invoke(this);
    }

    // 자식 클래스에서 구현
    protected abstract void OnStartProduction();
    protected abstract void OnStopProduction(bool forced);

    // 선택적 구현
    public virtual void PauseProduction() { }
    public virtual void ResumeProduction() { }
}