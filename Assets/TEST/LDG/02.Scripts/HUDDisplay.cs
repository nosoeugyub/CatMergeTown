using System;
using TMPro;
using UnityEngine;

public class HUDDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText; //현재 남은 시간 타이머
    [SerializeField] private TextMeshProUGUI playerCurrentHp;

    private void OnEnable()
    {
        
    }

    private void Update()
    {
        // GameManager가 싱글톤이라면 이렇게 값만 읽어오는 게 가장 효율적
        float lefttime = BattleManager.Instance.GetLeftTime();
        TimeSpan time = TimeSpan.FromSeconds(lefttime);
        timerText.text = $"{time.Minutes:D2} : {time.Seconds:D2}";
    }




}