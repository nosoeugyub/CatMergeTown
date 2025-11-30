using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class InventorySlotData
{
    public ItemData itemData; // 어떤 아이템인가?
    public int amount;        // 몇 개 있는가?

    public InventorySlotData(ItemData _item, int _amount)
    {
        itemData = _item;
        amount = _amount;
    }

    public void AddAmount(int value) => amount += value;
    public bool IsEmpty => itemData == null;
}


public class InventorySlotUI : MonoBehaviour
{
    public Image iconImage;
    public TextMeshProUGUI amountText;

    private InventorySlotData currentData;

    // 슬롯 업데이트
    public void UpdateSlot(InventorySlotData data)
    {
        currentData = data;

        if (data != null && !data.IsEmpty)
        {
            iconImage.sprite = data.itemData.icon;
            iconImage.color = Color.white;
            amountText.text = data.amount > 1 ? data.amount.ToString() : ""; // 1개일 땐 숫자 숨김
        }
        else
        {
           // ClearSlot();
        }
    }

    public void ClearSlot()
    {
        currentData = null;
        iconImage.sprite = null;
        iconImage.color = new Color(1, 1, 1, 0); // 투명하게
        amountText.text = "";
    }

    // 여기에 버튼 클릭 이벤트 등을 연결하여 아이템 사용/정보 보기 구현
}