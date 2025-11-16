using System;
using System.Collections.Generic;
using UnityEngine;

public class CameraDirectorExecutor : MonoBehaviour
{
    private Camera _mainCamera;
    private List<CameraProduction> _productions; // 우선순위에 따라 정렬된, 대기 중인 카메라 연출 목록 (큐)
    private CameraProduction _currentProduction; // 현재 재생 중인 카메라 연출
    private HashSet<CameraProduction> _registeredProductions; // 현재 트리거 영역 내에 진입한 Production 목록 (중복 및 유효성 확인용)


    void Start()
    {
        _mainCamera = Camera.main;
        _productions = new List<CameraProduction>();
        _registeredProductions = new HashSet<CameraProduction>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out CameraProduction production))
        {
            return;
        }

        // 이미 등록된 프로덕션은 무시
        if (_registeredProductions.Contains(production))
        {
            return;
        }

        _registeredProductions.Add(production);

        // 우선순위에 따라 List 내 삽입 위치 결정 (높은 Priority일수록 앞)
        int insertIndex = FindInsertIndex(production);
        _productions.Insert(insertIndex, production);

        // 연출 완료/강제 종료 시 호출될 핸들러 구독
        production.OnProductionCompleted += HandleProductionCompleted;
        production.OnProductionForceStopped += HandleProductionForceStopped;

        // 더 높은 우선순위가 들어왔으면 현재 연출 중단하고 새 것 시작
        if (insertIndex == 0 && _currentProduction != null)
        {
            _currentProduction.StopProduction(true);
            _currentProduction = null;
        }

        // 현재 재생 중인 게 없으면 바로 시작
        if (_currentProduction == null && _productions.Count > 0)
        {
            StartNextProduction();
        }
    }

    // 삽입할 위치를 찾는 헬퍼 함수 (우선순위 기반 정렬 유지)
    private int FindInsertIndex(CameraProduction production)
    {
        // 우선순위가 높을수록 앞에 삽입
        for (int i = 0; i < _productions.Count; i++)
        {
            if (production.Priority > _productions[i].Priority)
            {
                return i; // 현재 프로덕션보다 낮은 우선순위의 프로덕션을 찾으면 그 앞에 삽입
            }
        }
        return _productions.Count; // 가장 낮은 우선순위면 맨 뒤
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.TryGetComponent(out CameraProduction production))
        {
            return;
        }

        if (!_registeredProductions.Contains(production))
        {
            return;
        }

        _registeredProductions.Remove(production);

        // 이벤트 구독 해제
        production.OnProductionCompleted -= HandleProductionCompleted;
        production.OnProductionForceStopped -= HandleProductionForceStopped;

        // 현재 재생 중이면 강제 종료
        if (_currentProduction == production)
        {
            production.StopProduction(true);
            _currentProduction = null;
            _productions.Remove(production);

            // 다음 프로덕션 시작
            if (_productions.Count > 0)
            {
                StartNextProduction();
            }
        }
        else
        {
            // 대기 중이면 그냥 제거
            _productions.Remove(production);
        }
    }

    private void StartNextProduction()
    {
        if (_productions.Count == 0 || _mainCamera == null)
        {
            return;
        }

        // 큐의 첫 번째 연출을 현재 연출로 설정
        _currentProduction = _productions[0];

        try
        {
            // 실제 연출 시작
            _currentProduction.StartProduction(_mainCamera);
        }
        catch (Exception e)
        {
            Debug.LogError($"[CameraDirectorExecutor] Failed to start production: {e.Message}");
            // 예외 발생 시 해당 연출을 건너뛰고 다음 연출을 시도
            HandleProductionCompleted(_currentProduction);
        }
    }

    // 연출이 자체적으로 완료되었을 때 호출되는 콜백
    private void HandleProductionCompleted(CameraProduction production)
    {
        // 현재 재생 중인 연출이 맞는지 확인
        if (production != _currentProduction)
        {
            return;
        }

        CleanupProduction(production); // 현재 연출 정리 및 큐에서 제거

        // 다음 프로덕션 시작
        if (_productions.Count > 0)
        {
            StartNextProduction();
        }
    }

    // 연출이 강제 중단되었을 때 호출되는 콜백 (예: 더 높은 우선순위 진입)
    private void HandleProductionForceStopped(CameraProduction production)
    {
        // 현재 재생 중인 연출이 맞는지 
        if (production != _currentProduction)
        {
            return;
        }

        CleanupProduction(production); // 현재 연출 정리 및 큐에서 제거
                                       // 강제 중단 시에는 다음 프로덕션을 시작하지 않음. 
                                       // 왜냐하면 강제 중단은 보통 'OnTriggerEnter'에서 더 높은 우선순위가 시작할 때 발생하며, 
                                       // 해당 로직에서 이미 새 연출을 시작했거나 할 것이기 때문.
                                       // 또는 'OnTriggerExit'에서 처리되어 다음 연출을 시작했을 수 있음.
    }

    // 연출 완료/중단 후 공통 정리 로직
    private void CleanupProduction(CameraProduction production)
    {
        _currentProduction = null; // 현재 연출 해제
        // 이 Production이 큐의 맨 앞에 있지 않을 수도 있으므로 Remove 사용 (Index 0이 아닐 수 있음)
        _productions.Remove(production);
        _registeredProductions.Remove(production); // 등록 목록에서도 제거

        // 이벤트 구독 해제 (Cleanup 시점에 해제하여 안전성 확보)
        production.OnProductionCompleted -= HandleProductionCompleted;
        production.OnProductionForceStopped -= HandleProductionForceStopped;
    }

    private void OnDestroy()
    {
        if (_registeredProductions == null) return;
        // 모든 구독 해제
        foreach (var production in _registeredProductions)
        {
            if (production != null)
            {
                production.OnProductionCompleted -= HandleProductionCompleted;
                production.OnProductionForceStopped -= HandleProductionForceStopped;
            }
        }
    }

#if UNITY_EDITOR
    // 디버그용
    public int GetQueueCount() => _productions.Count;
    public bool IsPlaying() => _currentProduction != null;
#endif

}
