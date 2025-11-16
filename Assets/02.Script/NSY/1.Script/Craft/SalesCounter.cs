using System.Collections.Generic;
using UnityEngine;

public class SalesCounter : BaseCraft
{
    [Header("줄 정보")]
    [SerializeField] private List<LineController> _lineControllers;

    private List<CustomerController> _checkOutList;

    public List<CustomerController> GetCheckOutList() => _checkOutList;
    [SerializeField] private List<GameObject> _counterObject;

    [SerializeField] private BoxCollider _collider;

    [SerializeField] private GameObject _canvas;


    private void Awake()
    {
        _checkOutList = new List<CustomerController>();
        RefreshCheckoutList();

        foreach(var counter in _counterObject)
        {
            if (counter != null)
            {
                counter.SetActive(false);
            }
        }

        if (_collider != null)
        {
            _collider.center = new Vector3(-1.75f, 0, .1f);
            _collider.size = new Vector3(2, 1, 2);
        }

        _counterObject[0].SetActive(true);
        _lineControllers[0].enabled = true;
    }

    private int _activatedLineCount = 1;

    public void CanvasOff()
    {
        _canvas.SetActive(false);
    }

    public void ActivateLine()
    {
        _activatedLineCount++;
        if (_activatedLineCount > _lineControllers.Count) _activatedLineCount = _lineControllers.Count;

        if (_activatedLineCount == 2)
        {
            for (int i = 0; i < _lineControllers.Count; i++)
            {
                _lineControllers[i].enabled = i < _activatedLineCount;
            }
            _counterObject[1].SetActive(true);
            _collider.center = new Vector3(-.75f, 0, .1f);
            _collider.size = new Vector3(3.5f, 1, 2);
        }
    }

    public void Join(CustomerController customer)
    {
        if (customer == null || _activatedLineCount == 0) return;

        // 활성화된 줄 중 가장 사람이 적은 줄 선택
        LineController targetLine = _lineControllers[0];
        for (int i = 1; i < _activatedLineCount; i++)
        {
            if (_lineControllers[i].CurrentWaitingCount < targetLine.CurrentWaitingCount)
                targetLine = _lineControllers[i];
        }

        targetLine.Join(customer);
        RefreshCheckoutList();
    }

    private void RefreshCheckoutList()
    {
        _checkOutList.Clear();

        for (int i = 0; i < _activatedLineCount; i++)
        {
            var fronts = _lineControllers[i].GetFrontCharacters();
            _checkOutList.AddRange(fronts);
        }

        // ★ 도착 시간 순으로 정렬
        _checkOutList.Sort((a, b) => a.QueueJoinTime.CompareTo(b.QueueJoinTime));

        Debug.Log($"[SalesCounter] RefreshCheckoutList: {_checkOutList.Count} customers");
        foreach (var c in _checkOutList)
        {
            Debug.Log($"  - {c.name} (JoinTime: {c.QueueJoinTime:F2})");
        }
    }

    /// <summary>
    /// 모든 활성화된 줄의 맨 앞 손님 (도착 순서대로)
    /// </summary>
    public List<CustomerController> GetAllFrontCustomers()
    {
        var list = new List<CustomerController>();

        // ★ 모든 LineController의 모든 Line에서 맨 앞 손님 수집
        for (int i = 0; i < _activatedLineCount; i++)
        {
            var fronts = _lineControllers[i].GetFrontCharacters();
            list.AddRange(fronts);
        }

        // ★ 도착 시간순 정렬
        list.Sort((a, b) => a.QueueJoinTime.CompareTo(b.QueueJoinTime));

        // ★ 디버그: 어떤 순서로 반환되는지 확인
        //Debug.Log($"<color=yellow>GetAllFrontCustomers: {string.Join(", ", list.Select(c => $"{c.name}(t={c.QueueJoinTime:F1})"))} </color>");

        return list;
    }


    public void CompleteCheckout(CustomerController customer)
    {
        if (customer == null) return;

        for (int i = 0; i < _activatedLineCount; i++)
        {
            if (_lineControllers[i].ContainsCustomer(customer))
            {
                _lineControllers[i].Leave(customer);
                break;
            }
        }

        RefreshCheckoutList();
    }


    /// <summary>
    /// 특정 손님이 속한 카운터 줄의 퇴장 경로 반환
    /// </summary>
    public Transform[] GetExitPath(CustomerController customer)
    {
        for (int i = 0; i < _activatedLineCount; i++)
        {
            if (_lineControllers[i].ContainsCustomer(customer))
            {
                return _lineControllers[i].GetExitPath(customer);
            }
        }

        Debug.LogWarning($"{customer.name}이(가) 어떤 카운터 줄에도 속하지 않습니다.");
        return null;
    }
}