
//해당 인터페이스를 보유한 클래스는 서비스 로케이터 상에서 직접 주입을 시킴(클래스 상에서의 Start, Awake X)
public interface IDependencyInjectable
{
    abstract void InjectDependencies(IServiceResolver locator);
}