using UnityEngine;

public abstract class PlayerState 
{
    protected PlayerController player;

    public PlayerState(PlayerController player)
    {
        this.player = player;
    }

    public virtual void OnEnter() { }  // 이 상태에 진입했을 때
    public virtual void OnUpdate() { } // 이 상태에서 매 프레임
    public virtual void OnExit() { }   // 이 상태에서 벗어날 때

}
