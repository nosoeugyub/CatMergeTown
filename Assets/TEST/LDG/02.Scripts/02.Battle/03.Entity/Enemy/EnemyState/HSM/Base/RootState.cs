
using UnityEngine;

public class RootState<T> : BaseState<T> where T : class
{
    protected BaseState<T> currentSubState = null;
    public RootState(T context) : base(context){}
    public override void Enter()
    {
        currentSubState?.Enter();
    }
    public override void Execute()
    {
        currentSubState?.Execute();
    }
    public override void Exit()
    {
        if(currentSubState == null) return;

        currentSubState.Exit();
        currentSubState = null;
    }

    public virtual void ChangeSubState(BaseState<T> newSubState)
    {
        //만약 변환하는 상태가 현재 상태와 같다면 변환하지 않는다.
       
        if (currentSubState != null && currentSubState.GetType() == newSubState.GetType()) return;

        Debug.Log("상태 전환 : " + currentSubState?.GetType().Name + " -> " + newSubState.GetType().Name);

        if(currentSubState != null)
        {
            currentSubState.Exit();
        }
        currentSubState = newSubState;
        currentSubState.Enter();
    }

}