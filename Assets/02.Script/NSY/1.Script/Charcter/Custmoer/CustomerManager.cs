using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CustomerManager: MonoBehaviour
{
    [SerializeField] private float _spawnTime;
    [SerializeField] private CustomerSpawner _spawner;
    [SerializeField] private TriggerCondition _customerSpawnCondition;

    private static int _maxCustomerSpawnCount = 20;
    private static int _customerSpawnCount;

    private void Start()
    {
        StartCoroutine(Cor_Spawn());
    }

    public Transform Exit => _spawner.Exit;
    public List<CustomerController> _customers = new();

    private IEnumerator Cor_Spawn()
    {
        yield return StartCoroutine(DelayStart());
        while (true)
        {
            yield return new WaitUntil(() => _customerSpawnCondition.IsMet(null));
            yield return new WaitForSeconds(_spawnTime);

            // 만약 최대 인원보다 많이 나와있다면
            if (_customerSpawnCount >= _maxCustomerSpawnCount)
            {
                yield return null;
                continue;
            }


            var poolObject = ObjectPool.Instance.GetObjectFromPool(PoolType.Customer.ToString());
            if (poolObject.TryGetComponent(out CustomerController customer) == false)
            {
                Debug.LogError($":::: Customer is not set");
                yield break;
            }
            //var poolObject = ObjectPoolManager.Instance.GetPool<CustomerController>(PoolType.Customer).Get();
            customer.Initialize(this);
            _spawner.SpawnCustomer(poolObject);
            _customers.Add(customer);
            AddCustomer();
        }
    }

    private IEnumerator DelayStart()
    {
        float delay = Random.Range(0f, 5f);
        yield return new WaitForSeconds(delay);
    }

    public void AddCustomer()
    {
        _customerSpawnCount += 1;
    }

    public void LeaveCustomer()
    {
        _customerSpawnCount -= 1;
    }

    public void Despawn(GameObject character)
    {
        int count = _customers.Count;
        for(int i = 0; i< count; i++)
        {
            if (_customers[i].gameObject == character)
            {
                //ObjectPoolManager.Instance.GetPool<CustomerController>(PoolType.Customer).Release(_customers[i]);
                ObjectPool.Instance.ReturnObjectToPool(_customers[i].gameObject);
                _customers.Remove(_customers[i]);
                return;
            }
        }

        Debug.LogError($":::: 삭제되지 않았음. 검색안됨");
    }
}