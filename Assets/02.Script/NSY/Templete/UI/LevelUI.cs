using DB;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
public class LevelUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI _levelText;
    [SerializeField] private Image _expSlider;
    [SerializeField] private TextMeshProUGUI _expText;

    // UI가 활성화될 때 이벤트 구독
    private void OnEnable()
    {
        InfoData.OnLevelUp += HandleLevelUp;
        InfoData.OnExpChanged += HandleExpChanged;

        // 켜질 때 현재 상태로 UI 즉시 초기화
        InitializeUI();
    }

    // UI가 비활성화될 때 이벤트 구독 해제
    private void OnDisable()
    {
        InfoData.OnLevelUp -= HandleLevelUp;
        InfoData.OnExpChanged -= HandleExpChanged;
    }

    // 게임 시작 시 현재 DB 데이터로 UI 초기화
    private void InitializeUI()
    {
        // 1. 저장된 레벨을 가져옵니다. (DataManager.User.Level)
        int currentLevel = InfoData.Get_UserLevel();


        // 2. 저장된 경험치를 가져옵니다. (DataManager.User.Exp)
        int currentExp = DataManager.User.Exp;

        // 3. 현재 레벨(저장된 레벨) 기준으로 최대 경험치를 계산합니다.
        int maxExp = InfoData.ReturnToMaxExp();

        // 4. UI에 값을 적용합니다.
        UpdateLevelText(currentLevel);
        UpdateExpBar(currentExp, maxExp);
    }

    // 레벨업 이벤트가 발생했을 때
    private void HandleLevelUp(int newLevel)
    {
        //레벨업 프리펩 생성
        UpdateLevelText(newLevel);
        // 레벨업 시 경험치 바도 갱신 (최대치가 바뀌었으므로)
        int currentExp = DataManager.User.Exp;
        int maxExp = InfoData.ReturnToMaxExp();
        UpdateExpBar(currentExp, maxExp);
    }

    // 경험치 변경 이벤트가 발생했을 때
    private void HandleExpChanged(int currentExp, int maxExp)
    {
        UpdateExpBar(currentExp, maxExp);
    }

    // 레벨 텍스트 업데이트
    private void UpdateLevelText(int level)
    {
        if (_levelText != null)
            _levelText.text = level.ToString();
    }

    // 경험치 바(슬라이더) 및 텍스트 업데이트
    private void UpdateExpBar(int current, int max)
    {
        if (_expSlider != null)
        {
            // 최대치가 0이 되는 것을 방지
            if (max == 0) max = 1;

            // [🚀 핵심 수정] fillAmount를 즉시 설정하는 대신,
            // 0.3초 동안 목표 값까지 부드럽게 애니메이션합니다.
            _expSlider.DOFillAmount((float)current / max, 0.3f).SetEase(Ease.OutQuad);
        }

        if (_expText != null)
        {
            _expText.text = $"{current} / {max}";
        }
    }
}
