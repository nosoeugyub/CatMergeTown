using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 특정 컴포넌트를 가진 GameObject를 풀링하는 클래스.
/// UnityEngine.Pool.ObjectPool을 감싸며,
/// 풀링된 오브젝트는 PooledObject<T>로 관리된다.
/// </summary>
//public class GameObjectPool<T> : IObjectPool where T : Component
//{
//    private readonly GameObject _prefab;    // 풀링될 원본 프리팹
//    private readonly UnityEngine.Pool.ObjectPool<PooledObject<T>> _pool; // 내부 오브젝트 풀
//    private readonly List<PooledObject<T>> _objects;
//    private readonly Transform _poolRoot;   // 풀 오브젝트들을 담을 루트 Transform

//    /// <summary>풀 전체 개수</summary>
//    public int CountAll => _pool.CountAll;

//    /// <summary>현재 사용 중인 개수</summary>
//    public int CountActive => _pool.CountActive;

//    /// <summary>대기(비활성화) 중인 개수</summary>
//    public int CountInactive => _pool.CountInactive;

//    /// <summary>
//    /// 풀 생성자
//    /// </summary>
//    /// <param name="prefab">풀링할 프리팹</param>
//    /// <param name="defaultCapacity">초기 생성 용량</param>
//    /// <param name="maxSize">최대 유지 가능 개수</param>
//    public GameObjectPool(GameObject prefab, int defaultCapacity = 5, int maxSize = 50)
//    {
//        _prefab = prefab;

//        // 풀 루트 GameObject 생성
//        GameObject rootObj = new GameObject($"[ Pool{typeof(T).Name} ]");
//        _poolRoot = rootObj.transform;

//        // 씬 전환 시에도 파괴되지 않도록 설정
//        UnityEngine.Object.DontDestroyOnLoad(rootObj);

//        // Unity 내장 ObjectPool 생성
//        _pool = new UnityEngine.Pool.ObjectPool<PooledObject<T>>(
//            createFunc: CreateFunc,         // 오브젝트 생성 시 호출
//            actionOnGet: ActionOnGet,       // 풀에서 꺼낼 때 호출
//            actionOnRelease: ActionOnRelease, // 풀에 반환될 때 호출
//            actionOnDestroy: ActionOnDestroy, // 최대 크기를 초과해 삭제할 때 호출
//            collectionCheck: true,          // 중복 반환 체크 여부
//            defaultCapacity: defaultCapacity,
//            maxSize: maxSize
//        );

//        _objects = new();
//    }

//    /// <summary>풀에서 오브젝트 꺼내오기</summary>
//    public PooledObject<T> Get() => _pool.Get();

//    /// <summary>오브젝트를 풀에 반환하기</summary>
//    public void Release(PooledObject<T> pooledObj) => _pool.Release(pooledObj);


//    /// <summary>
//    /// GameObject를 받아서 풀로 반환
//    /// </summary>
//    /// <param name="obj">반환할 GameObject</param>
//    public void Release(GameObject obj)
//    {
//        if (obj == null) return;

//        // _objects에서 obj와 매칭되는 PooledObject<T> 찾기
//        var pooledObj = _objects.Find(p => p.GameObject == obj);
//        if (pooledObj != null && !pooledObj.IsReleased)
//        {
//            _pool.Release(pooledObj);
//        }
//        else
//        {
//            Debug.LogWarning($"[GameObjectPool<{typeof(T).Name}>] 반환하려는 GameObject가 풀에 없습니다: {obj.name}");
//        }
//    }


//    /// <summary>새로운 풀 오브젝트 생성</summary>
//    private PooledObject<T> CreateFunc()
//    {
//        GameObject obj = UnityEngine.Object.Instantiate(_prefab, _poolRoot);
//        T component = obj.GetComponent<T>();

//        // 프리팹에 T 컴포넌트가 없을 경우 에러 처리
//        if (component == null)
//        {
//            Debug.LogError($"[GameObjectPool] Prefab '{_prefab.name}'에 {typeof(T).Name} 컴포넌트가 없습니다!");
//            UnityEngine.Object.Destroy(obj);
//            return null;
//        }

//        obj.SetActive(false);                         // 초기에는 비활성화 상태
//        obj.name = $"{_prefab.name} (Pooled)";        // 이름 구분용 태그 추가

//        var pooledObj = new PooledObject<T>(obj, component, this);
//        _objects.Add(pooledObj);
//        return pooledObj;
//    }

//    /// <summary>풀에서 오브젝트를 꺼낼 때 처리</summary>
//    private void ActionOnGet(PooledObject<T> pooledObj)
//    {
//        if (pooledObj?.GameObject != null)
//        {
//            pooledObj.ResetReleaseFlag();
//            pooledObj.GameObject.SetActive(true);
//        }
//    }

//    /// <summary>오브젝트가 풀로 반환될 때 처리</summary>
//    private void ActionOnRelease(PooledObject<T> pooledObj)
//    {
//        if (pooledObj?.GameObject != null)
//        {
//            var transform = pooledObj.GameObject.transform;

//            // 부모를 풀 루트로 되돌림
//            transform.SetParent(_poolRoot);

//            // Transform 기본값으로 리셋
//            transform.localPosition = Vector3.zero;
//            transform.localRotation = Quaternion.identity;
//            transform.localScale = Vector3.one;

//            // 비활성화
//            pooledObj.GameObject.SetActive(false);
//        }
//    }

//    /// <summary>풀에서 오브젝트가 완전히 파괴될 때 처리</summary>
//    private void ActionOnDestroy(PooledObject<T> pooledObj)
//    {
//        if (pooledObj?.GameObject != null)
//        {
//            UnityEngine.Object.Destroy(pooledObj.GameObject);
//        }
//    }

//    /// <summary>풀 비우기</summary>
//    public void Clear()
//    {
//        _pool.Clear();

//        if (_poolRoot != null)
//        {
//            UnityEngine.Object.Destroy(_poolRoot.gameObject);
//        }
//        _objects.Clear();
//    }
//}