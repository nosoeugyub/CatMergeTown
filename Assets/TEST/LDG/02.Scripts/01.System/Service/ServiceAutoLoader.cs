using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

public static class ServiceAutoLoader
{
	public static void LoadAllServices()
	{
		// 1. 현재 프로젝트의 모든 클래스 중 [RegisterService]가 붙은 것들을 찾습니다.
		var serviceTypes = Assembly.GetExecutingAssembly().GetTypes()
			.Where(t => t.GetCustomAttribute<RegisterServiceAttribute>() != null)
			.OrderBy(t => t.GetCustomAttribute<RegisterServiceAttribute>().Priority);

		foreach (var type in serviceTypes)
		{
			var attr = type.GetCustomAttribute<RegisterServiceAttribute>();

			// 2. 기본 생성자로 인스턴스 생성 (MonoBehaviour가 아니므로 가능)
			object instance = Activator.CreateInstance(type);

			// 3. 등록 (인터페이스 지정 여부에 따라 다르게 등록)
			Type registerType = attr.RegisterAs ?? type;

			// ServiceLocator에 등록하는 로직 (기존 ServiceLocator 활용)
			ServiceLocator.Register(registerType, instance); 
			// ※ ServiceLocator에 Type을 인자로 받는 Register 메서드가 필요합니다.
		}
	}
}