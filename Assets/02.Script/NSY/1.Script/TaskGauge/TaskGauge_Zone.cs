using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class TaskGauge_Zone : TaskGauge
{
    [SerializeField] private Image FruitImg;
    [SerializeField] private TextMeshProUGUI Timer; // ← TextMeshPro로 통일 (TextMeshProUGUI 권장)

    private Action _finalCompletionAction;
    private float _totalTime;
    private float _elapsedTime;
    private bool _isRunning = false;

    private string _fruitName;

    private void Update()
    {
        if (_isRunning)
        {
            _elapsedTime += Time.deltaTime;

            float remaining = Mathf.Max(0, _totalTime - _elapsedTime);
            UpdateTimerText(remaining);

            // 남은 시간이 0 이하이면 정지 (혹시 base쪽 코루틴이 멈추지 않으면 안전장치)
            if (remaining <= 0f)
                _isRunning = false;
        }
    }

    /// <summary>
    /// 게이지 초기화 및 시작 (밭 / 주스 제작용)
    /// </summary>
    public Coroutine Initialize(string fruitName, float second, Action onComplete, Transform parent = null)
    {
        _finalCompletionAction = onComplete;
        _fruitName = fruitName;

        // 과일 아이콘 세팅 
        FruitImg.sprite = Utill_Standard.Get_SpriteNameIcon(fruitName);

        // 초기 타이머 표기
        _totalTime = second;
        _elapsedTime = 0f;
        _isRunning = true;
        UpdateTimerText(second);

        // TaskGauge의 원래 게이지 시작
        return base.Initialize(second, OnGaugeCompleteWithFruitUpdate, parent);
    }

    /// <summary>
    /// 게이지 완료 시 호출되는 내부 콜백
    /// </summary>
    private void OnGaugeCompleteWithFruitUpdate()
    {
        _isRunning = false;
        UpdateTimerText(0);

        _finalCompletionAction?.Invoke();
    }

    /// <summary>
    /// 남은 시간 표기를 시/분/초 단위로 갱신
    /// </summary>
    private void UpdateTimerText(float remainingTime)
    {
        int hours = Mathf.FloorToInt(remainingTime / 3600f);
        int minutes = Mathf.FloorToInt((remainingTime % 3600f) / 60f);
        int seconds = Mathf.FloorToInt(remainingTime % 60f);

        if (Timer != null)
        {
            if (hours > 0)
                Timer.text = $"{hours:D2}H {minutes:D2}M {seconds:D2}S";
            else if (minutes > 0)
                Timer.text = $"{minutes:D2}M {seconds:D2}S";
            else
                Timer.text = $"{seconds:D2}S";
        }
    }

    private void OnDisable()
    {
        
    }

    private void OnEnable()
    {
        
    }
}
