
using UnityEngine;

public class ItemSpawner
{
   public void SpawnItem(string itemName, Vector3 InvokePos)
    {
        GameObject item = ObjectPool.Instance.GetObjectFromPool(itemName);
        item.SetActive(true);
        item.transform.position = InvokePos;
    }




}