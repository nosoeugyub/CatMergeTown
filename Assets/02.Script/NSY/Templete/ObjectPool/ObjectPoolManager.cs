using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 게임 전역에서 사용하는 오브젝트 풀 매니저.
/// PoolConfig를 기반으로 요청 시 풀을 생성하고, 재사용/정리 기능을 제공한다.
/// </summary>
//public class ObjectPoolManager : MonoBehaviour
//{
//    //----------------------------------------
//    // 싱글톤 설정
//    //----------------------------------------
//    #region singleton
//    private static ObjectPoolManager _instance;

//    public static ObjectPoolManager Instance
//    {
//        get
//        {
//            if (_instance == null)
//            {
//                // 씬에 존재하는 매니저 찾기
//                _instance = FindFirstObjectByType<ObjectPoolManager>();

//                // 없다면 새 GameObject에 붙여 생성
//                if (_instance == null)
//                {
//                    GameObject go = new GameObject("ObjectPoolManager");
//                    _instance = go.AddComponent<ObjectPoolManager>();
//                }
//            }
//            return _instance;
//        }
//    }

//    private void Awake()
//    {
//        // 싱글톤 중복 방지
//        if (_instance != null && _instance != this)
//        {
//            Destroy(gameObject);
//            return;
//        }
//        _instance = this;
//        DontDestroyOnLoad(gameObject);
//    }

//    #endregion

//    //----------------------------------------
//    // 풀 정보가 들어있는 ScriptableObject
//    //----------------------------------------
//    [Header("Pool Configuration")]
//    [SerializeField] private PoolConfig _poolConfig;

//    // 여러 개의 PoolConfig를 사용할 경우 확장 가능
//    //[SerializeField] private List<PoolConfig> _additionalConfigs = new List<PoolConfig>();

//    //----------------------------------------
//    // 타입별 풀 관리 딕셔너리
//    // (Key: Component 타입, Value: 풀 객체)
//    //----------------------------------------
//    private Dictionary<PoolType, IObjectPool> _pools = new Dictionary<PoolType, IObjectPool>();


//    /// <summary>
//    /// 특정 컴포넌트 타입의 풀 가져오기.
//    /// 없으면 PoolConfig를 기반으로 자동 생성한다.
//    /// </summary>
//    public GameObjectPool<T> GetPool<T>(PoolType type) where T : Component
//    {
//        //----------------------------------------
//        // 이미 생성된 풀이 있으면 반환합니다.
//        //----------------------------------------
//        if (_pools.TryGetValue(type, out IObjectPool pool))
//        {
//            return pool as GameObjectPool<T>;
//        }

//        //----------------------------------------
//        // 생성된 풀이 없다면 풀을 생성합니다.
//        //----------------------------------------

//        // Config에서 PoolData 검색
//        var poolData = FindPoolData(type.ToString());
//        if (poolData == null)
//        {
//            Debug.LogError($"[ObjectPoolManager] PoolConfig에서 {type.ToString()}을 찾을 수 없습니다!");
//            return null;
//        }

//        // prefab null 검사
//        if (poolData.prefab == null)
//        {
//            Debug.LogError($"[ObjectPoolManager] {type.ToString()}의 Prefab이 null입니다!");
//            return null;
//        }

//        // Prefab에 해당 컴포넌트 붙어있는지 확인
//        if (poolData.prefab.TryGetComponent<T>(out T _) == false)
//        {
//            Debug.LogError($"[ObjectPoolManager] Prefab '{poolData.prefab.name}'에 {type.ToString()} 컴포넌트가 없습니다!");
//            return null;
//        }

//        // 새 풀 생성
//        var newPool = new GameObjectPool<T>(
//            poolData.prefab,
//            poolData.defaultCapacity,
//            poolData.maxSize
//        );
//        _pools.Add(type, newPool);

//        Debug.Log($"[ObjectPoolManager] {type.ToString()} 풀 생성 완료 (Capacity: {poolData.defaultCapacity}, Max: {poolData.maxSize})");
//        return newPool;
//    }

//    /// <summary>
//    /// PoolConfig 스크립터블 데이터 내부에서 PoolData 검색
//    /// </summary>
//    private PoolConfig.PoolData FindPoolData(string typeName)
//    {
//        // Enum 변환 시도
//        if (!Enum.TryParse<PoolType>(typeName, out PoolType poolType))
//        {
//            Debug.LogError($"[ObjectPoolManager] '{typeName}'은 PoolType enum에 정의되지 않았습니다!");
//            return null;
//        }

//        // 메인 Config 검색
//        if (_poolConfig != null)
//        {
//            var data = _poolConfig.Pools.Find(p => p.poolType == poolType);
//            if (data != null) return data;
//        }

//        // 추가 Config에서 검색 가능 (현재 비활성화)
//        //foreach (var config in _additionalConfigs)
//        //{
//        //    if (config == null) continue;
//        //    var data = config.Pools.Find(p => p.poolType == poolType);
//        //    if (data != null) return data;
//        //}

//        return null;
//    }

//    /// <summary>
//    /// 모든 풀 비우고 정리
//    /// </summary>
//    public void ClearAllPools()
//    {
//        foreach (var pool in _pools.Values)
//        {
//            pool.Clear();
//        }
//        _pools.Clear();
//        Debug.Log("[ObjectPoolManager] 모든 풀 정리 완료");
//    }

//    /// <summary>
//    /// 특정 타입 풀만 정리
//    /// </summary>
//    public void ClearPool<T>(PoolType type) where T : Component
//    {

//        if (_pools.TryGetValue(type, out IObjectPool pool))
//        {
//            pool.Clear();
//            Debug.Log($"[ObjectPoolManager] {type.ToString()} 풀 정리 완료");
//        }
        
//        _pools.Clear();
        
        
//        //Type type = typeof(T);
//        //if (_pools.TryGetValue(type, out IObjectPool pool))
//        //{
//        //    pool.Clear();
//        //    _pools.Remove(type);
//        //    Debug.Log($"[ObjectPoolManager] {type.Name} 풀 정리 완료");
//        //}
//    }

//    private void OnDestroy()
//    {
//        // 매니저가 파괴될 때 모든 풀 정리
//        ClearAllPools();
//    }


//    private void Update()
//    {
//        if (UnityEngine.InputSystem.Keyboard.current.aKey.wasPressedThisFrame)
//        {
//            var applePool = ObjectPoolManager.Instance.GetPool<ItemPickup>(PoolType.Apple);
//            var applePoolObject = applePool.Get();
//            var appleObject = applePoolObject.GameObject;
//            var appleComponent = applePoolObject.Component;
            
//            appleObject.SetActive(true);
//            //appleComponent.
//        }
//        else if (UnityEngine.InputSystem.Keyboard.current.bKey.wasPressedThisFrame)
//        {
//            var strawberryPool = ObjectPoolManager.Instance.GetPool<ItemPickup>(PoolType.Strawberry);
//            var strawberryPoolObject = strawberryPool.Get();
//            var strawberryObject = strawberryPoolObject.GameObject;
//            var strawberryComponent = strawberryPoolObject.Component;

//            strawberryObject.SetActive(true);
//        }
//    }
//}