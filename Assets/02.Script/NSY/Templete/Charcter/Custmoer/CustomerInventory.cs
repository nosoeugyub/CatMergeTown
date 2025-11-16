using UnityEngine;

public class CustomerInventory : MonoBehaviour
{
    public int itemCount { get; private set; } = 0;

    public void AddItems(int count)
    {
        itemCount += count;
        Debug.Log($"아이템 스태킹: {itemCount}");
    }

    public void ClearItems()
    {
        itemCount = 0;
        Debug.Log("아이템 구매 완료, 인벤토리 초기화");
    }
}
