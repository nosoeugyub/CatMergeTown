
public abstract class BaseState<T> where T : class
{
    public T context { get; private set; }
    public BaseState(T context)
    {
        this.context = context;
    }
    public abstract void Enter();
    public abstract void Execute();
    public abstract void Exit();
    
}