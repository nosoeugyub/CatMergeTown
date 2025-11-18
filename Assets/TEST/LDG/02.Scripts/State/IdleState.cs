using UnityEngine;

public class IdleState : IState<BaseCharacter>
{
    public void Enter(BaseCharacter c)
    {
        Debug.Log("Enter Idle");
        c.PlayAnimation("Idle");
    }

    public void Excute(BaseCharacter c)
    {
        //if (c.TargetInRange())
         //   c.StateMachine.ChangeState(new AttackState());
    }

    public void Exit(BaseCharacter c)
    {
        Debug.Log("Exit Idle");
    }
}