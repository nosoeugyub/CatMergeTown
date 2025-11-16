using UnityEngine;
using TMPro; // TextMeshPro 사용 시
using static Utill_Eum;

public class TutorialUIManager : MonoBehaviour
{
    public GameObject tutorialTextPanel;
    public TextMeshProUGUI tutorialTitle;

    // ⭐️ [추가] 진행도 텍스트의 원본 서식 (예: "Seeds: {0} / {1}")
    private string _progressTextFormat = null;

    void Start()
    {
        // 튜토리얼 시작 시 UI 업데이트
        TutorialManager.OnTutorialStarted += UpdateTutorialUI;
        // 튜토리얼 종료 시 UI 숨김
        TutorialManager.OnAllTutorialsCompleted += HideTutorialUI;

        // ⭐️  씨앗 심기 진행도 이벤트 구독
        GameEventManager.OnSeedProgressUpdated += UpdateProgressText;

        // 시작할 때는 숨김
        if (tutorialTextPanel != null)
            tutorialTextPanel.SetActive(false);
    }

    void OnDisable()
    {
        TutorialManager.OnTutorialStarted -= UpdateTutorialUI;
        TutorialManager.OnAllTutorialsCompleted -= HideTutorialUI;

        // ⭐️ [추가] 씨앗 심기 진행도 이벤트 구독 해제
        GameEventManager.OnSeedProgressUpdated -= UpdateProgressText;
    }

    // ⭐️ [변경] 튜토리얼 UI 업데이트 (서식 지정자 확인)
    private void UpdateTutorialUI(TutorialData data)
    {
        if (tutorialTextPanel == null || tutorialTitle == null) return;

        // ⭐️ 새 튜토리얼이 시작되면 항상 진행도 서식을 초기화
        _progressTextFormat = null;

        if (data.TutorialStartOptions != null && data.TutorialStartOptions.Contains(StartOptionType.TextMove))
        {
            string title = data.TitleEN; // (또는 data.TitleKR)

            // ⭐️ 텍스트에 "{0}"과 "{1}"이 포함되어 있는지 확인
            if (title.Contains("{0}") && title.Contains("{1}"))
            {
                // ⭐️ 이 튜토리얼은 "진행도" 튜토리얼임!
                _progressTextFormat = title; // 원본 서식을 저장


              
                int goal = 0;
                if (data.Action == TutorialAction.Seeds)
                {
                    goal = TutorialManager.Instance.SEED_TUTORIAL_GOAL;
                }
                else
                {
                    goal = TutorialManager.Instance.HARVEST_TUTORIAL_GOAL;
                }
                tutorialTitle.text = string.Format(_progressTextFormat, 0, goal);
            }
            else
            {
                // ⭐️ 일반 튜토리얼 (진행도 없음)
                tutorialTitle.text = title;
            }

            tutorialTextPanel.SetActive(true);
        }
        else
        {
            tutorialTextPanel.SetActive(false);
        }
    }

    /// <summary>
    /// ⭐️ [신규] 씨앗 심기 진행도 이벤트(OnSeedProgressUpdated)를 수신했을 때 호출됩니다.
    /// </summary>
    private void UpdateProgressText(int current, int total)
    {
        // ⭐️ 현재 튜토리얼이 "진행도" 튜토리얼일 때만 텍스트 업데이트
        if (!string.IsNullOrEmpty(_progressTextFormat))
        {
            tutorialTitle.text = string.Format(_progressTextFormat, current, total);
        }
    }


    private void HideTutorialUI()
    {
        if (tutorialTextPanel != null)
            tutorialTextPanel.SetActive(false);

        // ⭐️ 튜토리얼이 끝나면 서식도 초기화
        _progressTextFormat = null;
    }
}