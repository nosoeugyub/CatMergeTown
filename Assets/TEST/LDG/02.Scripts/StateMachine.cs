using UnityEngine;

public class StateMachine<T>
{
    public IState<T> CurrentState { get; private set; }
    public IState<T> PreviousState { get; private set; }

    private T _context;

    public StateMachine(T context)
    {
        _context = context;
    }

    /// <summary>
    /// 상태 전환
    /// </summary>
    public void ChangeState(IState<T> newState)
    {
        if (newState == null) return;

        // 현재 상태 Exit
        CurrentState?.Exit(_context);

        // 이전 상태 저장
        PreviousState = CurrentState;

        // 변경
        CurrentState = newState;

        // 새 상태 Enter
        CurrentState.Enter(_context);
    }

    /// <summary>
    /// 매 프레임 상태 업데이트
    /// </summary>
    public void Update()
    {
        CurrentState?.Excute(_context);
    }

    //필요시 사용
    public void FixedUpdate()
    {
        CurrentState?.Excute(_context);
    }

    /// <summary>
    /// 이전 상태로 복귀
    /// </summary>
    public void RevertToPreviousState()
    {
        if (PreviousState != null)
        {
            ChangeState(PreviousState);
        }
    }
}