using ALBUSDEV;
using ALBUSDEV.Sound;
using DG.Tweening.Core.Easing;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Utill_Eum;

public class UpgradeUIContent : MonoBehaviour
{
    [Header("UI Display References")]
    public Image Image_UpgradeIcon;
    public TextMeshProUGUI Text_UpgradeLevel;
    public TextMeshProUGUI Text_UpgradeTitle;
    public TextMeshProUGUI Text_CurrentIncome;
    public TextMeshProUGUI Text_NextIncome;
    //public TextMeshProUGUI MaxLevel;
    public Image PrograssImag;
    public Button upgradeButton;
    public Image _upgradeButtonImage;
    public TextMeshProUGUI Text_CurrencyValue;
    //public GameObject Image_NextFactor_Obj;

    [Header("Hold Upgrade Settings")]
    public float initialHoldDelay = 0.5f;
    public float repeatInterval = 0.1f;

    private UpgradeItem itemData;
    private UpgradeData parentData;
    private Coroutine holdCoroutine;

    BaseCraft basecraft;

    [SerializeField] private RectTransform _horizon;
    [SerializeField] private GameObject[] _offObject;
    public void Setup(UpgradeItem item, UpgradeData parent , BaseCraft _craft)
    {
        basecraft = _craft;
        itemData = item;
        parentData = parent;
        UpdateDisplay();

        //Image_NextFactor_Obj.SetActive(false);

        upgradeButton.onClick.RemoveAllListeners();

        EventTrigger trigger = upgradeButton.gameObject.GetComponent<EventTrigger>();
        if (trigger == null) trigger = upgradeButton.gameObject.AddComponent<EventTrigger>();

        trigger.triggers.Clear();

        EventTrigger.Entry pointerDownEntry = new EventTrigger.Entry();
        pointerDownEntry.eventID = EventTriggerType.PointerDown;
        pointerDownEntry.callback.AddListener((eventData) => { OnButtonPointerDown(); });
        trigger.triggers.Add(pointerDownEntry);

        EventTrigger.Entry pointerUpEntry = new EventTrigger.Entry();
        pointerUpEntry.eventID = EventTriggerType.PointerUp;
        pointerUpEntry.callback.AddListener((eventData) => { OnButtonPointerUp(); });
        trigger.triggers.Add(pointerUpEntry);
    }

    public void UpdateDisplay()
    {
        // 1. 현재 아이템 데이터를 가져옵니다.
        itemData = parentData.GetUpgradeItem(itemData.Key);

        //

        // 2. [수정 1] itemData의 현재 레벨을 기준으로 Cost와 Value를 계산합니다.
        itemData.init();

        // 3. UI 기본 정보 설정
        Image_UpgradeIcon.sprite = itemData.Upgradelist_img;
        Text_UpgradeLevel.text = $"LV {itemData.Level}";
        Text_UpgradeTitle.text = itemData.title;
        Text_CurrentIncome.text = new LargeNumber(itemData.CurrentValue).ToString();

        if (itemData.MaxLevel > 0)
        {
            PrograssImag.fillAmount = ((float)itemData.Level % 10) / 10;
        }
        else
        {
            PrograssImag.fillAmount = 0f;
        }

        // 4. [수정 3] 최대 레벨인지 먼저 확인합니다.
        bool isMaxLevel = !parentData.CanUpgrade(itemData.Key);
        LargeNumber currentGold = CurrencyManager.Instance.GetAmount(CurrencyType.Money);

        if (isMaxLevel)
        {
            // 최대 레벨일 경우 UI 처리
            Text_NextIncome.text = "MAX"; // 다음 수입 텍스트를 "MAX"로
            Text_CurrencyValue.text = "MAX"; // 비용 텍스트를 "MAX"로
            upgradeButton.interactable = false; // 버튼 비활성화
            PrograssImag.fillAmount = 1f;

            foreach(var gObj in _offObject)
            {
                gObj.SetActive(false);
            }
            
        }
        else
        {
            // 최대 레벨이 아닐 경우, 다음 레벨 정보를 가져옵니다.
            UpgradeItem nextItem = parentData.GetNextUpgradeItem(itemData.Key, false);

            Text_NextIncome.text = new LargeNumber(nextItem.CurrentValue).ToString();

            // [수정 2] 비용은 nextItem.Cost가 아닌 itemData.Cost를 사용해야 합니다.
            Text_CurrencyValue.text = itemData.Cost.ToString();

            // [수정 2] 구매 가능 여부도 itemData.Cost를 기준으로 확인합니다.
            bool canAfford = currentGold >= itemData.Cost;
            upgradeButton.interactable = canAfford;
            foreach (var gObj in _offObject)
            {
                gObj.SetActive(true);
            }

        }

        if (upgradeButton.interactable == true)
        {
            if (itemData.Key == UpgradeItemType.ProductPrice)
            {
                _upgradeButtonImage.sprite = ResourcesPoolingManager.Instance.GetSprite("Btn_Green_M");

            }
            else if (itemData.Key == UpgradeItemType.ProductSpeed)
            {
                _upgradeButtonImage.sprite = ResourcesPoolingManager.Instance.GetSprite("Btn_Yellow_M");
            }
        }
        else
        {
            _upgradeButtonImage.sprite = ResourcesPoolingManager.Instance.GetSprite("Btn_Gray_M");
        }

        RefreshUI();
    }


    private void TryUpgradeOnce()
    {
        if (!upgradeButton.interactable)
        {
            OnButtonPointerUp();
            return;
        }

        bool success = UpgradeService.Instance.RequestUpgrade(parentData, itemData.Key, this , basecraft);
        _ = SoundManager.Instance.PlaySFXOneShot(SFX.SE_CashRegister_v2);
        RefreshUI();
        if (!success)
        {
            OnButtonPointerUp();
        }
    }

    private void RefreshUI()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(Text_UpgradeLevel.transform as RectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Text_CurrencyValue.transform as RectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Text_NextIncome.transform as RectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Text_CurrentIncome.transform as RectTransform);
        LayoutRebuilder.ForceRebuildLayoutImmediate(_horizon);
    }

    private void OnButtonPointerDown()
    {
        TryUpgradeOnce();

        if (holdCoroutine != null) StopCoroutine(holdCoroutine);

        holdCoroutine = StartCoroutine(HoldUpgradeCoroutine());
    }

    private void OnButtonPointerUp()
    {
        if (holdCoroutine != null)
        {
            StopCoroutine(holdCoroutine);
            holdCoroutine = null;
        }
    }

    private IEnumerator HoldUpgradeCoroutine()
    {
        yield return new WaitForSeconds(initialHoldDelay);

        while (true)
        {
            yield return new WaitForSeconds(repeatInterval);
            TryUpgradeOnce();
        }
    }
}