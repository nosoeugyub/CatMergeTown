using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FruitBox : MonoBehaviour
{
    [SerializeField] private int _maxCount;
    [SerializeField] private Transform[] _positions;
    private int _currentCount;

    private List<GameObject> _stack = new();

    public bool IsAvailableCarry => _currentCount < _maxCount;
    public int CurrentCount => _currentCount;
    public int MaxCount => _maxCount;

    private bool _isPop = false;

    [SerializeField] private ItemCountUI _itemCountUI;
    private Action<int, int> OnItemCountChanged;

    public void Initialize()
    {
        _stack = new();
        if (_itemCountUI != null)
        {
            OnItemCountChanged = _itemCountUI.OnValueChanged;
            UpdateUI();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        //if (other.gameObject.layer == LayerMask.NameToLayer("Worker"))
        //{
        //    if (other.TryGetComponent(out Worker worker) == false)
        //    {
        //        return;
        //    }

        //    if (worker.CurrentWorkType == WorkType.Harvest)
        //    {
        //        var component = worker.GetComponent<WorkerCarrier>();
        //        int count = component.CurrentItemCount;
        //        for(int i = 0; i<count; i++)
        //        {
        //            var item = component.PopItem(Utill_Eum.ItemCategory.RawMaterial);
        //            AddItem(item);
        //        }
        //    }
        //    else if (worker.CurrentWorkType == WorkType.FruitTransit)
        //    {
        //        PopItem(other.gameObject);
        //    }
        //}

        /*else*/ if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            if (other.TryGetComponent(out PlayerCarrier playerCarrier) == false)
            {
                return;
            }

            StartCoroutine(PopItem(other.gameObject));
        }
    }

    public IEnumerator AddItem(GameObject itemObject)
    {
        //yield return new WaitUntil(() => _isPop == false);
        if (_currentCount < _positions.Length)
        {
            var targetTrf = _positions[_currentCount];
            itemObject.transform.SetParent(targetTrf);
            itemObject.transform.SetLocalPositionAndRotation(Utill_Standard.vector3zero, Quaternion.identity);
            itemObject.transform.localPosition = Utill_Standard.vector3one;
        }

        _stack.Add(itemObject);
        _currentCount++;
        UpdateUI();

        yield return null;
    }

    private void UpdateUI()
    {
        OnItemCountChanged?.Invoke(_currentCount, _maxCount);
    }

    public IEnumerator PopItem(GameObject interactor)
    {
        //_isPop = true;

        // 플레이어 일때
        if (interactor.layer == LayerMask.NameToLayer("Player") || interactor.layer == LayerMask.NameToLayer("Worker"))
        {
            var playerCarrier = interactor.GetComponent<PlayerCarrier>();
            int count = _currentCount;
            for (int i = 0; i < count; i++)
            {
                var target = _stack[i];
                yield return StartCoroutine(playerCarrier.AddItem(target));
            }
            _stack.Clear();
        }

        _currentCount = 0;
        UpdateUI();
        //_isPop = false;
    }

    private Transporter _transporter;

    public bool IsAssignable => _transporter == null;
    public bool AssignWorker(Transporter transporter)
    {
        if (IsAssignable == false) return false;

        _transporter = transporter;
    
        return true;
    }

    public bool UnassignWorker(Transporter transporter)
    {
        if (IsAssignable == true || _transporter != transporter) return false;
        _transporter = null;
        return true;
    }

}
