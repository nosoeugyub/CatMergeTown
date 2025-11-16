using System.Linq;
using UnityEngine;
using static Utill_Eum;

public class CustomerSpawner : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform shelf;
    [SerializeField] private Transform counter;
    [SerializeField] private Transform exit;

    [SerializeField] private FacilityKey _facilityKey;
    [SerializeField] private JuiceType _juiceType;

    public Transform Exit => this.exit;


    public void SpawnCustomer(GameObject customer)
    {
        string key = $"{_facilityKey}_{_juiceType}";

        // 🔧 [수정] 안전한 데이터 접근
        if (!FacilityManager.Instance.FacilityData.TryGetValue(key, out FacilityData data))
        {
            Debug.LogError($"[CustomerSpawner] 시설 데이터 없음: {key}");
            return;
        }

        if (data.lineController == null)
        {
            Debug.LogError($"[CustomerSpawner] LineController가 null: {key}");
            return;
        }

        var ai = customer.GetComponent<AIInteraction>();
        var inventory = customer.GetComponent<CustomerInventory>();

        if (inventory == null)
            inventory = customer.AddComponent<CustomerInventory>();

        var obj = ai.GetComponent<CustomerController>();

        customer.SetActive(true);
        customer.transform.position = spawnPoint.transform.position;

        //Debug.Log($"[CustomerSpawner] 손님 스폰: {key}, LineController: {data.lineController.name}");
        data.lineController.Join(obj);
    }
}
