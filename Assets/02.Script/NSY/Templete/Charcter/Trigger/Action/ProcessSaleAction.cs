using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ALBUSDEV;
using UnityEngine.UI;
using DG.Tweening;

public class ProcessSaleAction : TriggerAction
{
    [SerializeField] private SalesCounter _salesCounter;
    [SerializeField] private MoneySpawner _moneySpawner;
    [Tooltip("결제에 걸리는 시간")]
    public float processingTime = 1f;

    private class ActivatorState
    {
        public CustomerController Customer;
        public Coroutine Coroutine;
        public TaskGauge Gauge;
        public bool IsCompleting;
    }

    private readonly Dictionary<GameObject, ActivatorState> _activatorStates = new();
    private readonly HashSet<CustomerController> _processingCustomers = new();

    private void Awake()
    {
        originalHeight = _triggerImageTrf.sizeDelta.y;
    }

    public override void Execute(GameObject activator)
    {
        // 상태 확인 및 정리
        if (_activatorStates.TryGetValue(activator, out var state))
        {
            if (state.IsCompleting) return;

            if (state.Customer != null &&
                state.Coroutine != null &&
                _processingCustomers.Contains(state.Customer))
                return;

            ForceCleanup(activator);
        }

        // 최신 손님 리스트
        var availableCustomers = _salesCounter.GetAllFrontCustomers();

        // 처리 가능한 손님 찾기
        CustomerController nextCustomer = null;
        foreach (var customer in availableCustomers)
        {
            if (_processingCustomers.Contains(customer))
            {
                continue;
            }

            nextCustomer = customer;
            break;
        }

        if (nextCustomer == null)
        {
            return;
        }

        // 원자적으로 상태 생성 및 예약
        _processingCustomers.Add(nextCustomer);

        var newState = new ActivatorState
        {
            Customer = nextCustomer,
            IsCompleting = false
        };
        _activatorStates[activator] = newState;

        // 코루틴 시작
        newState.Coroutine = StartCoroutine(Cor_WaitForSales(nextCustomer, activator, newState));
    }

    private IEnumerator Cor_WaitForSales(CustomerController customer, GameObject activator, ActivatorState state)
    {
        // 손님이 줄 이동 끝날 때까지 대기
        yield return new WaitUntil(() => customer == null || customer.IsMove == false);

        // 중도에 취소되었는지 확인
        if (!_activatorStates.ContainsKey(activator) || _activatorStates[activator] != state)
        {
            yield break;
        }

        if (customer == null)
        {
            CompleteActivator(activator, state);
            yield break;
        }

        // TaskGauge 가져오기
        var pooledObj = ObjectPool.Instance.GetObjectFromPool(PoolType.TaskGauge.ToString());
        if (!pooledObj.TryGetComponent(out TaskGauge gauge))
        {
            Debug.LogError("TaskGauge is null");
            CompleteActivator(activator, state);
            yield break;
        }

        state.Gauge = gauge;
        gauge.gameObject.SetActive(true);
        yield return null;

        // 다시 한번 유효성 확인
        if (!_activatorStates.ContainsKey(activator) || _activatorStates[activator] != state)
        {
            ObjectPool.Instance.ReturnObjectToPool(gauge.gameObject);
            yield break;
        }

        if (activator.layer == LayerMask.NameToLayer("Worker"))
        {
            activator.GetComponent<Cashier>().Sales();
        }

        // 게이지 애니메이션 실행
        bool callbackExecuted = false;
        yield return gauge.Initialize(processingTime, () =>
        {
            if (callbackExecuted) return;
            callbackExecuted = true;

            if (!_activatorStates.ContainsKey(activator) || _activatorStates[activator] != state)
                return;

            if (customer == null) return;

            // 결제 처리
            customer.Payment(_moneySpawner);
            customer.MoveToLeave(_salesCounter);
            _salesCounter.CompleteCheckout(customer);

            // 정리
            CompleteActivator(activator, state);
            if (activator.layer == LayerMask.NameToLayer("Worker"))
            {
                activator.GetComponent<Cashier>().Idle();
            }

        }, customer.transform);  // activator 위치에 게이지 표시

        // 콜백이 실행되지 않았으면 수동 정리
        if (!callbackExecuted && _activatorStates.ContainsKey(activator) && _activatorStates[activator] == state)
        {
            CompleteActivator(activator, state);
        }
    }

    private void CompleteActivator(GameObject activator, ActivatorState state)
    {
        if (state.IsCompleting) return;
        state.IsCompleting = true;

        if (state.Customer != null)
        {
            _processingCustomers.Remove(state.Customer);
        }

        if (state.Gauge != null)
        {
            state.Gauge.gameObject.SetActive(false);
            ObjectPool.Instance.ReturnObjectToPool(state.Gauge.gameObject);
        }

        _activatorStates.Remove(activator);
    }

    private void ForceCleanup(GameObject activator)
    {
        if (!_activatorStates.TryGetValue(activator, out var state)) return;

        if (state.Coroutine != null)
        {
            StopCoroutine(state.Coroutine);
        }

        CompleteActivator(activator, state);
    }

    public override void Stop(GameObject activator)
    {
        if (!_activatorStates.TryGetValue(activator, out var state)) return;

        if (state.Coroutine != null)
        {
            StopCoroutine(state.Coroutine);
        }

        if (state.Gauge != null)
        {
            state.Gauge.gameObject.SetActive(false);
            ObjectPool.Instance.ReturnObjectToPool(state.Gauge.gameObject);
        }

        if (state.Customer != null)
        {
            _processingCustomers.Remove(state.Customer);
        }

        _activatorStates.Remove(activator);
    }
    private float originalHeight;

    [SerializeField] private RectTransform _triggerImageTrf;
    [SerializeField] private float tweenDuration = 0.3f;
    [SerializeField] private float expandedHeight = 300f;

    private Tween currentTween;

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            if (currentTween != null && currentTween.IsActive()) currentTween.Kill();

            Vector2 newSize = new Vector2(_triggerImageTrf.sizeDelta.x, expandedHeight);
            currentTween = _triggerImageTrf.DOSizeDelta(newSize, tweenDuration).SetEase(Ease.OutQuad);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (currentTween != null && currentTween.IsActive()) currentTween.Kill();

        Vector2 originalSize = new Vector2(_triggerImageTrf.sizeDelta.x, originalHeight);
        currentTween = _triggerImageTrf.DOSizeDelta(originalSize, tweenDuration).SetEase(Ease.InQuad);
    }
}