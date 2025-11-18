
using UnityEngine;

public class AttackState : IState<BaseCharacter>
{

    private BaseCharacter _character;
     

    public AttackState(BaseCharacter _character)
    {
        this._character = _character;
    }

    public void Enter(BaseCharacter context)
    {
        Debug.Log("공격");
    }

    public void Excute(BaseCharacter context)
    {
        //공격 이벤트 작동
        //공격 모션 or 투사체 발사
        //데미지 입히는 건 해당 무기에서 트리거로 작동됨
    }

    public void Exit(BaseCharacter Context)
    {
        throw new System.NotImplementedException();
    }
}
