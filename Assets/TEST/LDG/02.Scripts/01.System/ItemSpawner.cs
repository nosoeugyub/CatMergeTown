
using UnityEngine;

public class ItemSpawner
{
   public GameObject SpawnItem(string itemName, Vector3 InvokePos)
    {
        GameObject item = ObjectPool.Instance.GetObjectFromPool(itemName);
        item.SetActive(true);
        item.transform.position = InvokePos;

        return item;
    }




}