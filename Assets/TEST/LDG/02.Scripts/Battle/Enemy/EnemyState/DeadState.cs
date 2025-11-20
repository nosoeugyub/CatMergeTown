
using UnityEngine;

public class DeadState : IState<Enemy>
{
    private Enemy _enemy;

    public DeadState(Enemy _enemy)
    {
        this._enemy = _enemy;
    }


    public void Enter(Enemy context)
    {
        _enemy.CharacterAnimator.SetBool("IsDead", true);
    }

    public void Excute(Enemy context)
    {
      //일정 시간 뒤에 pool로 다시 반환시키는 기능 작성
    }

    public void Exit(Enemy Context)
    {

    }
}
