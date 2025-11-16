// InteractionAction.cs
using System.Collections;
using UnityEngine;

/// <summary>
/// 플레이어가 수행할 상호작용 '행동'을 정의하는 추상 클래스
/// </summary>
public abstract class InteractionAction
{
    // 이 행동이 완료되거나 중단되었을 때 PlayerController에 알리기 위한 이벤트
    public event System.Action OnActionCompleted;
    public event System.Action OnActionInterrupted;

    protected bool isInterrupted = false;
    protected GameObject actor; // 행동을 수행하는 주체 (플레이어)

    /// <summary>
    /// 실제 행동 로직을 담는 코루틴
    /// </summary>
    /// <param name="actor">행동을 수행하는 GameObject (플레이어)</param>
    public abstract IEnumerator Execute(GameObject actor);

    /// <summary>
    /// 플레이어가 움직이는 등 행동이 강제 중단될 때 호출됨
    /// </summary>
    public virtual void Stop()
    {
        isInterrupted = true;
        OnActionInterrupted?.Invoke();
    }

    /// <summary>
    /// 행동이 성공적으로 완료되었을 때 호출
    /// </summary>
    protected void Complete()
    {
        if (!isInterrupted)
        {
            OnActionCompleted?.Invoke();
        }
    }
}