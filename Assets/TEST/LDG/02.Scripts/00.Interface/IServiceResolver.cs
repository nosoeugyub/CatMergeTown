public interface IServiceResolver
{
    T Get<T>();
    bool IsRegistered<T>();
}