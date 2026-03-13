
using UnityEngine;

public static class DependencyInjectionExtensions
{
    /// <summary>
    /// 해당 오브젝트와 자식들의 모든 IDependencyInjectable 컴포넌트에 의존성을 주입합니다.
    /// </summary>
    public static void InjectDependencies(this GameObject target, IServiceResolver resolver)
    {
        if (target == null) return;

        // 자식 오브젝트까지 포함하여 인터페이스를 구현한 모든 컴포넌트 추출 (비활성화 객체 포함)
        var injectables = target.GetComponentsInChildren<IDependencyInjectable>(true);

        foreach (var injectable in injectables)
        {
            injectable.InjectDependencies(resolver);
        }
    }
}