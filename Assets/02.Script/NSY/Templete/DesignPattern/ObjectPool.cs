using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using ALBUSDEV;
using Cysharp.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 컴포넌트 풀 클래스 - 컴포넌트를 재사용하기 위한 풀링 시스템
/// </summary>
public class ComponentPool<T> where T : UnityEngine.Component
{
    private Dictionary<GameObject, T> poolComponentDic = new Dictionary<GameObject, T>();

    /// <summary>
    /// 풀에 있는 모든 컴포넌트들을 반환
    /// </summary>
    public Dictionary<GameObject, T> GetAllComponents()
    {
        var result = new Dictionary<GameObject, T>();
        foreach (var kvp in poolComponentDic)
        {
            result.Add(kvp.Key, kvp.Value);
        }
        return result;
    }

    /// <summary>
    /// 새로운 컴포넌트를 풀에 추가
    /// </summary>
    public void Add(GameObject key, T component)
    {
        if (key == null || !key || component == null) return;
        if (!poolComponentDic.ContainsKey(key))
        {
            poolComponentDic.Add(key, component);
        }
    }

    /// <summary>
    /// 특정 게임오브젝트에 연결된 비활성화된 컴포넌트를 가져옴
    /// </summary>
    public T Get(GameObject key)
    {
        if (key == null || !key) return null;
        return poolComponentDic
              .Where(kvp => kvp.Key == key && kvp.Value != null && !key.activeSelf)
              .Select(kvp => kvp.Value)
              .FirstOrDefault();
    }
}

/// <summary>
/// 오브젝트 풀 매니저 클래스 - 게임 오브젝트의 재사용을 관리
/// </summary>
public class ObjectPool : Singleton<ObjectPool>
{
    private Dictionary<Type, object> componentPools = new Dictionary<Type, object>();
    private Dictionary<string, GameObject> poolDic = new Dictionary<string, GameObject>();
    private Dictionary<string, Transform> categoryDic = new Dictionary<string, Transform>();
    private List<GameObject> poolObjs = new List<GameObject>();
    private List<GameObject> prefabs = new List<GameObject>();
    //private GameObject loadingObj;

    private const int POOL_SIZE = 1;
    private const string RESOURCE_PATH = "Pools/";
    private readonly string[] SUB_PATHS = { "Icon/", "Obj/", "UIobj/" };
    //private const string LOADING_PATH = "Loading/Loading";

    /// <summary>
    /// 싱글톤 초기화 및 어셈블리 설정
    /// </summary>
    protected override void Awake()
    {
        base.Awake();
        SetAssembly();
    }

    /// <summary>
    /// 씬 전환시에도 파괴되지 않도록 설정
    /// </summary>
    private void Start()
    {
        DontDestroyOnLoad(gameObject);
    }

    #region 컴포넌트 풀 관리
    /// <summary>
    /// 모든 컴포넌트 타입에 대한 풀 생성
    /// </summary>
    private void SetAssembly()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        foreach (var assembly in assemblies)
        {
            try
            {
                var componentTypes = assembly.GetTypes()
                    .Where(t => t.IsSubclassOf(typeof(UnityEngine.Component)) && !t.IsAbstract);

                foreach (var type in componentTypes)
                {
                    try
                    {
                        var poolType = typeof(ComponentPool<>).MakeGenericType(type);
                        var poolInstance = Activator.CreateInstance(poolType);
                        componentPools[type] = poolInstance;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"컴포넌트 풀 생성 오류 {type.FullName}: {ex.Message}");
                    }
                }
            }
            catch (ReflectionTypeLoadException ex)
            {
                foreach (var loaderException in ex.LoaderExceptions)
                {
                    Debug.LogWarning($"리플렉션 로드 오류: {loaderException.Message}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"어셈블리 로드 오류 {assembly.FullName}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// 특정 타입의 컴포넌트 풀을 가져옴
    /// </summary>
    private ComponentPool<T> GetPool<T>() where T : UnityEngine.Component
    {
        var type = typeof(T);
        return componentPools.TryGetValue(type, out var pool) ? pool as ComponentPool<T> : null;
    }

    /// <summary>
    /// 컴포넌트를 풀에 추가
    /// </summary>
    public void ComponentAddToPool<T>(GameObject key, T component) where T : UnityEngine.Component
    {
        if (key == null || !key || component == null) return;
        GetPool<T>()?.Add(key, component);
    }

    /// <summary>
    /// 특정 타입의 모든 컴포넌트 풀 딕셔너리를 반환
    /// </summary>
    public Dictionary<GameObject, T> GetComponentPoolDictionary<T>() where T : UnityEngine.Component
    {
        return GetPool<T>()?.GetAllComponents();
    }

    /// <summary>
    /// 게임오브젝트에서 특정 타입의 컴포넌트를 찾거나 생성하여 반환
    /// </summary>
    public T FindComponent<T>(GameObject target) where T : UnityEngine.Component
    {
        if (target == null || !target) return null;

        T component = ComponentGetToPool<T>(target);
        if (component != null) return component;

        component = target.GetComponent<T>();
        if (component == null) return null;

        ComponentAddToPool(target, component);
        return component;
    }

    /// <summary>
    /// 풀에서 특정 게임오브젝트의 컴포넌트를 가져옴
    /// </summary>
    private T ComponentGetToPool<T>(GameObject key) where T : UnityEngine.Component
    {
        if (key == null || !key) return null;
        return GetPool<T>()?.Get(key);
    }
    #endregion

    #region 오브젝트 풀 관리
    /// <summary>
    /// 오브젝트 풀 초기화 및 로딩
    /// </summary>
    public async UniTask LoadPool()
    {
        try
        {
            if (prefabs.Count != 0)
            {
                await AllReturnObjectPool();
                return;
            }

            //CreateLoadingObj();

            foreach (string path in SUB_PATHS)
            {
                prefabs.AddRange(Resources.LoadAll<GameObject>(RESOURCE_PATH + path));
            }

            InitializeObjectPool();
        }
        catch (Exception e)
        {
            Debug.LogError($":::: {e}");
        }
    }

    /// <summary>
    /// 프리팹들을 이용해 오브젝트 풀 초기화
    /// </summary>
    private void InitializeObjectPool()
    {
        foreach (var prefab in prefabs)
        {
            GameObject category = new GameObject($"[{prefab.name}]");
            category.transform.SetParent(transform);
            categoryDic.Add(category.name, category.transform);
            poolDic.Add(prefab.name, prefab);

            for (int i = 0; i < POOL_SIZE; i++)
            {
                CreatePoolObj(prefab.name);
            }
        }
    }

    /// <summary>
    /// 로딩 화면 오브젝트 생성
    /// </summary>
    private void CreateLoadingObj()
    {
        //GameObject loading = Resources.Load<GameObject>(RESOURCE_PATH + LOADING_PATH);
        //loadingObj = Instantiate(loading, Vector3.zero, Quaternion.identity);
        //loadingObj.transform.SetParent(transform);
        //loadingObj.name = loadingObj.name.Replace("(Clone)", "");
        //loadingObj.SetActive(false);
        //loadingObj.AddComponent<Poolable>();
    }
    /// <summary>
    /// 풀에 새로운 오브젝트 생성하여 추가
    /// </summary>
    private GameObject CreatePoolObj(string key)
    {
        if (!poolDic.TryGetValue(key, out GameObject prefab)) return null;

        GameObject poolObj = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        poolObj.AddComponent<Poolable>();
        if (categoryDic.TryGetValue($"[{key}]", out Transform parent))
        {
            poolObj.transform.SetParent(parent);
        }
        else Debug.LogError(key + " 부모가 없음");

        poolObj.transform.localScale = Vector3.one;
        poolObj.transform.rotation = Quaternion.identity;
        poolObj.name = poolObj.name.Replace("(Clone)", "");

        poolObj.SetActive(false);
        poolObjs.Add(poolObj);


        return poolObj;
    }

    /// <summary>
    /// 풀에서 비활성화된 오브젝트를 가져오거나 새로 생성
    /// </summary>
    /// 

    public GameObject GetObjectFromPool(string poolName)
    {
        if (!poolDic.ContainsKey(poolName))
        {
            Debug.LogError($"풀에 {poolName}이(가) 존재하지 않습니다.");
            return null;
        }

        if (categoryDic.TryGetValue($"[{poolName}]", out Transform parent))
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i).gameObject;
                var poolable = FindComponent<Poolable>(child);


                if (!child.activeSelf && poolable != null && !poolable.isInUse)
                {
                    poolable.isInUse = true;
                    return child;
                }
            }
        }

        return CreatePoolObj(poolName);
    }

    /// <summary>
    /// 생성하지 않고 풀에 저장되어 있는 오브젝트 반환
    /// 이펙트 재사용을 위한 함수
    /// </summary>
    /// <param name="poolName">풀 이름</param>
    /// <returns>이름에 해당하는 오브젝트</returns>
    public GameObject GetObjectFromPoolNoCreate(string poolName)
    {
        if (!poolDic.ContainsKey(poolName))
        {
            Debug.LogError($"풀에 {poolName}이(가) 존재하지 않습니다.");
            return null;
        }

        if (categoryDic.TryGetValue($"[{poolName}]", out Transform parent))
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i).gameObject;
                var poolable = FindComponent<Poolable>(child);


                if (poolable != null)
                {
                    poolable.isInUse = true;
                    return child;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// 로딩 오브젝트 반환
    /// </summary>
    //public GameObject GetLoadingObject() => loadingObj;

    /// <summary>
    /// 로딩 오브젝트를 풀로 반환
    /// </summary>
    public void ReturnLoadingObjectToPool()
    {
        //loadingObj.SetActive(false);
        //Poolable _pool = FindComponent<Poolable>(loadingObj);
        //_pool.isInUse = false;
    }

    /// <summary>
    /// 오브젝트를 풀로 반환
    /// </summary>
    public void ReturnObjectToPool(GameObject obj)
    {
        if (categoryDic.TryGetValue($"[{obj.name}]", out Transform parent))
        {
            var poolable = FindComponent<Poolable>(obj);

            //if (poolable == null) poolable = obj.AddComponent<Poolable>();
            poolable.isInUse = false;
            obj.transform.SetParent(parent);
            obj.SetActive(false);
        }
        else
        {
            Debug.LogError($"카테고리에 [{obj.name}]이(가) 존재하지 않습니다.");
        }
    }

    /// <summary>
    /// 지정된 시간 후에 오브젝트를 풀로 반환
    /// </summary>
    public async UniTaskVoid ReturnObjectToPool(GameObject obj, float delay)
    {
        await UniTask.Delay((int)(delay * 1000f));
        ReturnObjectToPool(obj);
    }

    /// <summary>
    /// 모든 오브젝트를 풀로 반환
    /// </summary>
    public async UniTask AllReturnObjectPool()
    {
        Debug.Log($"반환할 오브젝트 수: {poolObjs.Count}개");
        bool hasMissingObjects = false;

        for (int i = 0; i < poolObjs.Count; i++)
        {
            if (poolObjs[i] == null)
            {
                hasMissingObjects = true;
                Debug.LogWarning($"{i}번째 오브젝트가 없습니다. 제거합니다.");
                poolObjs.RemoveAt(i--);
                continue;
            }
            ReturnObjectToPool(poolObjs[i]);
        }

        if (hasMissingObjects) await FindAllPoolObj();
        await UniTask.Yield();
    }

    /// <summary>
    /// 씬에서 ObjectPool 태그를 가진 모든 오브젝트를 찾아서 풀로 반환
    /// </summary>
    private async UniTask FindAllPoolObj()
    {
        GameObject[] sceneObjects = GameObject.FindGameObjectsWithTag("ObjectPool");
        Debug.Log($"ObjectPool 태그 오브젝트 {sceneObjects.Length}개 발견");

        foreach (GameObject obj in sceneObjects)
        {
            ReturnObjectToPool(obj);
            poolObjs.Add(obj);
        }

        Debug.Log($"풀 리스트에 {poolObjs.Count}개 오브젝트 추가 완료");
        await UniTask.Yield();
    }
    public IEnumerator PrewarmCoroutine(string poolName, int totalCount, int perFrame = 10)
    {
        Debug.Log($"visitor {totalCount}명 생성");
        for (int i = 0; i < totalCount; i++)
        {
            GameObject obj = CreatePoolObj(poolName); // 내부에서 Instantiate 발생
            var poolable = FindComponent<Poolable>(obj);
            if (poolable != null)
                poolable.isInUse = false;

            obj.SetActive(false);

            if (i % perFrame == 0)
                yield return null; // 일정 수마다 프레임 분산
        }
    }
    #endregion
}
