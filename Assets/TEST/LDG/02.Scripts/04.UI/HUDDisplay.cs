using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HUDDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText; //현재 남은 시간 타이머
    [SerializeField] private TextMeshProUGUI playerCurrentHp;
    [SerializeField] private Image expViewer;

    private LevelSystem levelSystem;

    public void Init(LevelSystem levelSystem)
    {
        this.levelSystem = levelSystem;
    }

    private void OnEnable()
    {
        levelSystem.OnExpChanged += IncreaseValue;
    }

    private void OnDisable()
    {
        levelSystem.OnExpChanged -= IncreaseValue;
    }

    private void Update()
    {
        // GameManager가 싱글톤이라면 이렇게 값만 읽어오는 게 가장 효율적
        float lefttime = BattleManager.Instance.GetLeftTime();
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