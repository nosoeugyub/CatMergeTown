using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 체력 UI(적) - BossHPUIController에 의해 관리됨
/// </summary>
public class HealthUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image healthBarFill;
    [SerializeField] private Image healthBarBackground;
    [SerializeField] private TextMeshProUGUI bossNameText;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private Image bossIcon;

    [Header("Animation Settings")]
    [SerializeField] private float fillSpeed = 5f; // Lerp 속도
    [SerializeField] private bool smoothHealthBar = true;

    [Header("Display Settings")]
    [SerializeField] private bool showHealthNumbers = true;
    [SerializeField] private bool showPercentage = false;
    [Tooltip("{0}은 현재 체력, {1}은 최대 체력입니다.")]
    [SerializeField] private string healthFormat = "{0:0} / {1:0}"; // 소수점 제거 포맷

    [Header("Color Settings")]
    [SerializeField] private bool useHealthColorGradient = true;
    [SerializeField]
    private Gradient healthColorGradient = new Gradient()
    {
        colorKeys = new GradientColorKey[]
        {
            new GradientColorKey(Color.red, 0f),
            new GradientColorKey(Color.yellow, 0.5f),
            new GradientColorKey(Color.green, 1f)
        }
    };

    // 내부 변수
    private float _currentHealth;
    private float _maxHealth;
    private float _targetFillAmount;

    /// <summary>
    /// [1] 초기화: BossHPUIController에서 풀에서 꺼낼 때 호출
    /// </summary>
    public void Initialize(string name, float maxHp)
    {
        // 1. 이름 설정
        if (bossNameText != null)
            bossNameText.text = name;

        // 2. 체력 데이터 설정
        _maxHealth = maxHp;
        _currentHealth = maxHp;
        _targetFillAmount = 1.0f;

        // 3. UI 즉시 초기화 (애니메이션 없이 꽉 찬 상태로 시작)
        if (healthBarFill != null)
        {
            healthBarFill.fillAmount = 1.0f;
            UpdateColor(1.0f);
        }

        UpdateText();
    }

    /// <summary>
    /// [2] 갱신: 보스가 데미지를 입었을 때 호출
    /// </summary>
    public void UpdateHealth(float currentHp)
    {
        _currentHealth = currentHp;

        // 음수 방지 및 비율 계산
        _currentHealth = Mathf.Max(0, _currentHealth);

        if (_maxHealth > 0)
        {
            _targetFillAmount = _currentHealth / _maxHealth;
        }
        else
        {
            _targetFillAmount = 0;
        }

        // 텍스트는 즉시 갱신 (게이지는 Update에서 부드럽게)
        UpdateText();
    }

    private void Update()
    {
        if (healthBarFill == null) return;

        // 부드러운 게이지 처리
        if (smoothHealthBar)
        {
            // 현재 fillAmount를 목표치까지 부드럽게 이동
            healthBarFill.fillAmount = Mathf.Lerp(healthBarFill.fillAmount, _targetFillAmount, Time.deltaTime * fillSpeed);
        }
        else
        {
            healthBarFill.fillAmount = _targetFillAmount;
        }

        // 색상 업데이트 (현재 fillAmount 기준)
        UpdateColor(healthBarFill.fillAmount);
    }

    private void UpdateText()
    {
        if (healthText == null || !showHealthNumbers) return;

        if (showPercentage)
        {
            // 퍼센트 표시 (예: 85%)
            float percent = (_maxHealth > 0) ? (_currentHealth / _maxHealth * 100f) : 0;
            healthText.text = $"{percent:0}%";
        }
        else
        {
            // 숫자 표시 (예: 850 / 1000)
            // 문자열 보간($)과 포맷팅 사용
            healthText.text = string.Format(healthFormat, _currentHealth, _maxHealth);
        }
    }

    private void UpdateColor(float fillAmount)
    {
        if (useHealthColorGradient && healthBarFill != null)
        {
            // Gradient.Evaluate는 0~1 사이의 값으로 색상을 가져옴
            healthBarFill.color = healthColorGradient.Evaluate(fillAmount);
        }
    }

    // 오브젝트 풀로 돌아갈 때(비활성화) 초기화가 필요한 경우 사용
    private void OnDisable()
    {
        // 혹시 모를 잔여 애니메이션 초기화가 필요하다면 여기에 작성
        _targetFillAmount = 1f;
    }
}