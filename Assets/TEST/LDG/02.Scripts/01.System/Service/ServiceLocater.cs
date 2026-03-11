using System;
using System.Collections.Generic;

public class ServiceLocator : IServiceResolver
{
    // 정적 인스턴스를 통해 어디서든 접근 가능하게 유지
    private static ServiceLocator _instance;
    public static ServiceLocator Instance => _instance ??= new ServiceLocator();

    private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

    // 시스템 등록 (인스턴스 메서드)
    public void Register<T>(T service)
    {
        var type = typeof(T);
        if (!_services.ContainsKey(type))
        {
            _services[type] = service;
        }
    }

    public void Register(Type type, object service)
    {
        if (!_services.ContainsKey(type))
        {
            _services[type] = service;
        }
    }

    // 시스템 가져오기 (IServiceResolver 구현)
    public T Get<T>()
    {
        if (_services.TryGetValue(typeof(T), out var service))
        {
            return (T)service;
        }
        throw new Exception($"{typeof(T)}가 ServiceLocator에 등록되지 않았습니다.");
    }

    public bool IsRegistered<T>()
    {
        return _services.ContainsKey(typeof(T));
    }

    // 씬 전환 시 할당 해제
    public void Clear()
    {
        _services.Clear();
    }

    // 기존 static 호출 방식을 유지하고 싶을 때를 위한 래퍼 (선택 사항)
    public static T Resolve<T>() => Instance.Get<T>();
}