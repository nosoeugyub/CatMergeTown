using System;
using System.Collections.Generic;

public static class ServiceLocator
{
    private static readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

    // 시스템 등록
    public static void Register<T>(T service)
    {
        if (!services.ContainsKey(typeof(T)))
        {
            services[typeof(T)] = service;
        }
    }

    public static void Register(Type type, object service)
    {
        if (!services.ContainsKey(type))
        {
            services[type] = service;
        }
    }


    // 시스템 가져오기
    public static T Get<T>()
    {
        if (services.TryGetValue(typeof(T), out var service))
        {
            return (T)service;
        }
        throw new Exception($"{typeof(T)}가 ServiceLocator에 등록되지 않았습니다.");
    }

    // 씬 전환 시 할당 해제
    public static void Clear()
    {
        var disposableServices = new List<IDisposable>();
        // IDisposable을 상속받은 시스템이 있다면 여기서 메모리 해제 처리 가능
        services.Clear();
    }

    public static bool IsRegistered<T>()
    {
        return services.ContainsKey(typeof(T));
    }

}