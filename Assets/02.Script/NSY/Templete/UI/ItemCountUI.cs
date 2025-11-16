using TMPro;
using UnityEngine;

public class ItemCountUI : MonoBehaviour
{
    public enum StackCountUIState
    {
        None,
        Counting,
        Max,
    }

    [SerializeField] private TextMeshProUGUI _currentCount;
    [SerializeField] private TextMeshProUGUI _maxCount;
    [SerializeField] private GameObject _maxObject;
    [SerializeField] private GameObject _countObject;

    private StackCountUIState _state;

    private void Awake()
    {
        _state = StackCountUIState.None;
        TurnOffUI();
    }

    private void ChangeState(StackCountUIState state)
    {
        if (_state == state) return;

        _state = state;

        switch (state)
        {
            case StackCountUIState.None: TurnOffUI(); break;
            case StackCountUIState.Counting: TurnOnCountIcon(); break;
            case StackCountUIState.Max: TurnOnMaxIcon(); break;
        }
    }

    public void OnValueChanged(int stackCount, int maxCount)
    {
        if (stackCount >= maxCount)
        {
            ChangeState(StackCountUIState.Max);
        }
        else if (stackCount <= 0)
        {
            ChangeState(StackCountUIState.None);
        }
        else
        {
            ChangeState(StackCountUIState.Counting);
            _currentCount.text = $"{stackCount}";
            _maxCount.text = $"{maxCount}";
        }
    }

    private void TurnOnMaxIcon()
    {
        _maxObject.SetActive(true);
        _countObject.SetActive(false);
    }

    private void TurnOnCountIcon()
    {
        _maxObject.SetActive(false);
        _countObject.SetActive(true);
    }

    private void TurnOffUI()
    {
        _maxObject.SetActive(false);
        _countObject.SetActive(false);
    }
}
