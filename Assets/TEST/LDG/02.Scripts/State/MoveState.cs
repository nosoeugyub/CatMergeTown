
using UnityEngine;
using UnityEngine.TextCore.Text;

public class MoveState : IState<BaseCharacter>
{
    private BaseCharacter _character;
    private Transform target;

    public MoveState(BaseCharacter _character)
    {
        this._character = _character;
    }

    public MoveState(BaseCharacter _character, Transform target)
    {
        this._character = _character;
        this.target = target;
    }


    public void Enter(BaseCharacter context)
    {
        Debug.Log("추적 시작");
    }

    public void Excute(BaseCharacter context)
    {
        Debug.Log(Vector3.Distance(_character.transform.position, target.position));

        if(Vector3.Distance(_character.transform.position, target.position) <= _character.Status.AttackRange)
        {
            _character.StateMachine.ChangeState(new AttackState(_character));
        }
        else
        {
            _character.Move();
        }

    }

    public void Exit(BaseCharacter Context)
    {
        Debug.Log("추적 종료");
    }
}