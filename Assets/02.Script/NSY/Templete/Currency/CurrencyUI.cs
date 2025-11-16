using ALBUSDEV;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Utill_Eum;

// 1. 싱글톤 제거 -> MonoBehaviour
public class CurrencyUI : MonoBehaviour
{
    [Header("표시할 재화 타입")]
    [SerializeField]
    private CurrencyType _currencyType;

    [SerializeField] private GameObject _uiRoot; // _uiRoot가 이 GameObject 전체라면 굳이 필요없을 수도 있습니다.
    [SerializeField] private Image _imageCurrencyIcon;
    [SerializeField] private TextMeshProUGUI _textCurrencyAmount;

    private CurrencyData _connectedCurrencyData;

    // 2. [추가] Start() 메서드에서 스스로 초기화
    private void Start()
    {
        // 싱글톤 인스턴스가 준비되었는지 확인
        if (CurrencyManager.Instance == null)
        {
            Debug.LogError("CurrencyManager가 아직 준비되지 않았습니다!", gameObject);
            gameObject.SetActive(false);
            return;
        }

        if (_currencyType == CurrencyType.Money)
        {
            // 3. 매니저에서 "내가 표시할 재화"의 데이터를 가져옴
            CurrencyData data = CurrencyManager.Instance.GetCurrencyData(_currencyType);

            // 4. 가져온 데이터로 기존의 Initialize 함수 호출
            Initialize(_currencyType, data);
            CurrencyManager.Instance.AddCurrency(CurrencyType.Money, TestPlayer.Instance.Money);
        }
    }


    // 2. Start() 대신 UIManager가 호출할 초기화 함수
    public void Initialize(CurrencyType type, CurrencyData data)
    {
        if (_connectedCurrencyData != null)
            _connectedCurrencyData.UnregisterValueChangedEvent(UpdateCurrencyText);

        _currencyType = type;
        _connectedCurrencyData = data;

        // TODO: 여기서 _currencyType에 맞는 아이콘 이미지를
        _imageCurrencyIcon.sprite = Utill_Standard.Get_SpriteNameIcon(type.ToString());

        if (_connectedCurrencyData != null)
        {
            // 이벤트 구독
            _connectedCurrencyData.RegisterValueChangedEvent(UpdateCurrencyText);
            // 초기 값 설정
            UpdateCurrencyText(_connectedCurrencyData.Amount);
        }
        else
        {
            Debug.LogError($"{_currencyType}에 해당하는 CurrencyData를 찾을 수 없습니다.", gameObject);
            gameObject.SetActive(false);
        }
    }

    // 3. UIOnOffCheck 로직 제거. 이제 텍스트만 업데이트합니다.
    private void UpdateCurrencyText(LargeNumber amount)
    {
        _textCurrencyAmount.text = $"{amount.ToString()}";
    }

    private void OnDisable()
    {
        if (_connectedCurrencyData != null)
        {
            _connectedCurrencyData.UnregisterValueChangedEvent(UpdateCurrencyText);
        }
    }

    private void OnDestroy()
    {
        if (_connectedCurrencyData != null)
        {
            _connectedCurrencyData.UnregisterValueChangedEvent(UpdateCurrencyText);
        }
    }
}