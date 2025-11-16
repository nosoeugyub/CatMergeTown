using System.Collections.Generic;
using UnityEngine;
using static Utill_Eum; // CurrencyType이 여기 있다고 가정

public class CurrencyUIManager : MonoBehaviour
{
    public Transform ContenstsRoot;//재화 동적생성 부모

    // 현재 활성화된(생성된) UI들을 관리하는 딕셔너리
    // (타입, 해당 UI의 CurrencyUI 컴포넌트)
    private Dictionary<CurrencyType, CurrencyUI> _activeUIs
        = new Dictionary<CurrencyType, CurrencyUI>();

    private void Start()
    {
        // 재화 매니저의 글로벌 이벤트를 구독합니다.
        if (CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged += HandleCurrencyChange;

            //  게임 시작 시점에 이미 0개 이상인 재화가 있다면
            // 이 시점에서 UI를 미리 생성해줄 수 있습니다.
            InitializeExistingUIs();
        }
    }

    private void OnDestroy()
    {
        // 구독 해제
        if (CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnCurrencyChanged -= HandleCurrencyChange;
        }
    }

    //  게임 시작 시점에 이미 재화가 0개 이상인 경우 UI를 생성
    private void InitializeExistingUIs()
    {
        foreach (var pair in CurrencyManager.Instance.CurrencyDatas)
        {
            HandleCurrencyChange(pair.Key, pair.Value.Amount);
        }
    }

    /// <summary>
    /// 재화 수량이 변경될 때 호출되는 메인 로직
    /// </summary>
    private void HandleCurrencyChange(CurrencyType type, LargeNumber newAmount)
    {
        // 1. 돈(Money)은 이 스크롤 뷰에서 관리하지 않음 (따로 표시)
        if (type == CurrencyType.Money)
        {
            return;
        }

        // 2. 이 재화의 UI가 이미 활성화되어 있는지 확인
        _activeUIs.TryGetValue(type, out CurrencyUI existingUI);

        // 3. 재화가 0개보다 많아진 경우 (UI 생성)
        if (newAmount > new LargeNumber(0))
        {
            // 3-1. UI가 아직 생성되지 않았다면 새로 생성
            if (existingUI == null)
            {
                // this.transform은 Content 오브젝트여야 합니다.
                GameObject ui = ObjectPool.Instance.GetObjectFromPool(Utill_String.CurrenyUi);
                ui.transform.SetParent(ContenstsRoot);
                ui.SetActive(true);
                ui.transform.localScale = Utill_Standard.vector3one;

                CurrencyUI newUI = ui.GetComponent<CurrencyUI>();

                // 새 UI 초기화
                newUI.Initialize(type, CurrencyManager.Instance.GetCurrencyData(type));

                // 관리 딕셔너리에 추가
                _activeUIs[type] = newUI;
            }
            // 3-2. UI가 이미 있다면? -> 아무것도 안 함 (CurrencyUI가 스스로 텍스트 업데이트)
        }
        // 4. 재화가 0개 이하가 된 경우 (UI 파괴)
        else // newAmount <= 0
        {
            // 4-1. UI가 존재했다면 파괴
            if (existingUI != null)
            {
                existingUI.gameObject.SetActive(false);
                ObjectPool.Instance.ReturnObjectToPool(existingUI.gameObject);
                _activeUIs.Remove(type); // 관리 딕셔너리에서 제거
            }
            // 4-2. UI가 원래 없었다면? -> 아무것도 안 함
        }
    }
}