using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Utill_Eum;

public class TaskGauge_JuiceMaker : TaskGauge
{
    [SerializeField] private Image FruitImg;
    [SerializeField] private TextMeshProUGUI Timer; // ← TextMeshPro로 통일 (TextMeshProUGUI 권장)

    private Action _finalCompletionAction;
    private float _totalTime;
    private float _elapsedTime;
    private bool _isRunning = false;



    [SerializeField] private Image FruitJuiceImg;
    //현재 주스 갯수
    [SerializeField] private TextMeshProUGUI FruitCounttxt;
    //블랜더의 주스만드는 갯수 배율 (EX 3이면 과일 3개가 있어야 주스 만들기 작업이 시작됨)
    [SerializeField] private TextMeshProUGUI JuiceValuetxt;
    //주스 보유 갯수를 나타내는 ui
    [SerializeField] private TextMeshProUGUI JuiceCounttxt;

    private string _fruitName;

    // --- 내부 상태 변수 ---
    private CurrencyType _juiceType; // 이 기계가 추적할 주스 타입
    private int _requiredFruitCount; // 제작에 필요한 과일 개수
    private JuiceData _juicedata;


    public Coroutine _coroutine;

    private void Awake()
    {
        _camera = Camera.main;
    }

    /// <summary>
    /// 이 게이지 UI의 기본 레시피를 설정합니다. (예: 기계의 Awake에서 호출)
    /// </summary>
    /// <param name="juiceType">생산할 주스 타입 (총 개수 추적용)</param>
    /// <param name="juicedata">제작에 필요한 과일 개수 (배율)</param>
    public void SetupRecipeUI(CurrencyType juiceType, JuiceData juicedata)
    {
        
        _juiceType = juiceType;
        _juicedata = juicedata;
        _requiredFruitCount = juicedata.elementcount;

        // 과일 아이콘 세팅
        FruitImg.sprite = juicedata.requiredFruit.icon;
        FruitJuiceImg.sprite = juicedata.icon;

        // "배율" 텍스트 설정 (예: "/ 3")
        if (JuiceValuetxt != null)
        {
            JuiceValuetxt.text = _requiredFruitCount.ToString();
        }
        FruitCounttxt.text = "0";
        // "현재 과일" 텍스트 초기화
        UpdateCurrentFruitCount(0);
        _gaugeImage.fillAmount = 0f;
        //타이머 비활성화
        Timer.gameObject.SetActive(false);

        // 4. [🚀 핵심] 부모 클래스의 게이지 바(fillAmount)를 0으로 리셋
        base.ResetGauge();

        // "총 주스" 텍스트 초기화 및 이벤트 구독
        UpdateTotalJuiceCount(CurrencyManager.Instance.GetAmount(_juiceType));
    }

    //  현재 투입된 과일 개수를 갱신하는 함수
    /// <summary>
    /// 현재 투입된 과일 개수 UI를 갱신합니다. (예: 기계에 과일 넣을 때 호출)
    /// </summary>
    public void UpdateCurrentFruitCount(int currentCount)
    {
        if (FruitCounttxt != null)
        {
            FruitCounttxt.text = currentCount.ToString();
        }
    }

    // [🚀 3. 신규] 총 주스 보유량을 갱신하는 함수
    public void UpdateTotalJuiceCount(LargeNumber totalAmount)
    {
        if (JuiceCounttxt != null)
        {
            JuiceCounttxt.text = totalAmount.ToString();
        }
    }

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
    public Coroutine Initialize(string fruitName, float second, Action onComplete, Transform parent = null, float yOffset = 3f)
    {
        _finalCompletionAction = onComplete;

        // 초기 타이머 표기
        _totalTime = second;
        _elapsedTime = 0f;
        _isRunning = true;
        Timer.gameObject.SetActive(true);
        UpdateTimerText(second);

        // TaskGauge의 원래 게이지 시작
        return StartGuage(second, OnGaugeCompleteWithFruitUpdate, parent, yOffset);
    }

    public Coroutine StartGuage(float second, Action onComplete, Transform paret = null, float yOffset = 3f)
    {
        if (paret != null)
        {
            this.transform.SetParent(paret, false);
            this.transform.SetLocalPositionAndRotation(Vector3.up * yOffset, Quaternion.identity);
        }

        // 기존 코루틴이 있으면 중지
        if (_coroutine != null)
        {
            StopCoroutine(_coroutine);
            _coroutine = null;
        }
        // 게이지 업데이트 코루틴 시작
        _coroutine = StartCoroutine(Cor_UpdateCanvasRotation(second, onComplete));
        return _coroutine;
    }

    /// <summary>
    /// 게이지 완료 시 호출되는 내부 콜백
    /// </summary>
    private void OnGaugeCompleteWithFruitUpdate()
    {
        _isRunning = false;
        UpdateTimerText(0);

        Timer.gameObject.SetActive(false);
        _gaugeImage.fillAmount = 0f;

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


    /// <summary>
    /// 게이지 fillAmount를 시간에 맞춰 업데이트하고, Canvas가 카메라를 바라보도록 회전
    /// </summary>
    /// <param name="time">총 시간</param>
    private IEnumerator Cor_UpdateCanvasRotation(float time, Action OnComplete)
    {

        if (_canvas == null || _gaugeImage == null)
        {
            Debug.LogError(":::: camera or canvas or gaugeImage is null");
            yield break;
        }

        float elapsed = 0f;
        Transform canvasTransform = _canvas.transform;  // Transform 캐싱

        while (elapsed < time)
        {
            elapsed += Time.deltaTime;
            _gaugeImage.fillAmount = Mathf.Clamp01(elapsed / time);  // 0~1로 클램프

            yield return null;  // 다음 프레임까지 대기
        }

        // 마지막 보정
        _gaugeImage.fillAmount = 1f;
        OnComplete?.Invoke();  // 완료 콜백 호출
       
    }
}
