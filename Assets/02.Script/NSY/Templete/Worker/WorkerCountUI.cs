using TMPro;
using UnityEngine;

public class WorkerCountUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _currentCount;
    [SerializeField] private TextMeshProUGUI _maxCount;

    [SerializeField] private GameObject _maxUI;
    [SerializeField] private GameObject _countUI;

    private int _current;
    private int _max;

    public void Initialize(int current, int max)
    {
        UpdateCountData(current, max);
    }

    public void UpdateUI(int current, int max)
    {
        UpdateCountData(current, max);
    }

    private void UpdateCountData(int current, int max)
    {
        _current = current;
        _max = max;

        UpdateText();
    }


    private void UpdateText()
    {
        _currentCount.text = $"{_current}";
        _maxCount.text = $"{_max}";

        if (_current == 0)
        {
            _countUI.SetActive(false);
            _maxUI.SetActive(false);
        }
        else
        {
            bool isMax = _current >= _max;
            _countUI.SetActive(!isMax);
            _maxUI.SetActive(isMax);
        }

    }
}
