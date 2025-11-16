using UnityEngine;

/// <summary>
/// 풀링된 오브젝트를 래핑하는 클래스
/// GameObject와 해당 Component를 함께 보관하며,
/// 자신을 풀로 반환하는 기능(Release)을 제공한다.
/// </summary>
//public class PooledObject<T> where T : Component
//{
//    /// <summary>
//    /// 실제 풀링된 GameObject
//    /// </summary>
//    public GameObject GameObject { get; private set; }

//    /// <summary>
//    /// GameObject에 붙어있는 T 타입의 컴포넌트
//    /// </summary>
//    public T Component { get; private set; }

//    /// <summary>
//    /// 이 오브젝트가 속한 풀
//    /// </summary>
//    private readonly GameObjectPool<T> _pool;

//    private bool _isReleased = false;
//    public bool IsReleased => _isReleased;


//    /// <summary>
//    /// PooledObject 생성자
//    /// </summary>
//    /// <param name="gameObject">풀링 대상 GameObject</param>
//    /// <param name="component">GameObject에 포함된 T 타입 컴포넌트</param>
//    /// <param name="pool">이 오브젝트가 소속될 풀</param>
//    public PooledObject(GameObject gameObject, T component, GameObjectPool<T> pool)
//    {
//        GameObject = gameObject;
//        Component = component;
//        _pool = pool;
//    }

//    /// <summary>
//    /// 자신을 풀에 반환한다.
//    /// 외부에서 직접 GameObject.Destroy 대신 호출해야 함.
//    /// </summary>
//    public void Release()
//    {
//        _isReleased = true;
//        _pool?.Release(this);
//    }

//    internal void ResetReleaseFlag() => _isReleased = false; // 풀에서 꺼낼 때 호출

//}