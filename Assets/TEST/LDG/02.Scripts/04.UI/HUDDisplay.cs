using System;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HUDDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText; //현재 남은 시간 타이머
    [SerializeField] private TextMeshProUGUI playerCurrentHp;
    [SerializeField] private Image expViewer;

    private LevelSystem _levelSystem;
    private IBattleStatus _battleStatus;
    private bool _isInitialized = false; // 초기화 여부 확인

    public void Init(LevelSystem levelSystem, IBattleStatus battleStatus)
    {
        _levelSystem = levelSystem;
        _battleStatus = battleStatus;

        // 데이터가 들어온 시점에 이벤트 구독
        _levelSystem.OnExpChanged += IncreaseValue;
        _isInitialized = true;
    }

    private void OnDisable()
    {
        if (_levelSystem != null)
            _levelSystem.OnExpChanged -= IncreaseValue;
    }

    private void Update()
    {
        if (!_isInitialized) return;

        float lefttime = _battleStatus.GetLeftTime();
        TimeSpan time = TimeSpan.FromSeconds(lefttime);
        timerText.text = $"{time.Minutes:D2} : {time.Seconds:D2}";
    }

    //레벨시스템에서 현재 획득한 경험치 / 레벨업 경험치 이렇게 나눈 값을 전달해서 이미지 값을 적용
    private void IncreaseValue(LargeNumber currentExp, LargeNumber RequireExp)
    {
        double value = currentExp / RequireExp;
        Debug.Log(value);
        expViewer.fillAmount = (float)value;
    }    


}