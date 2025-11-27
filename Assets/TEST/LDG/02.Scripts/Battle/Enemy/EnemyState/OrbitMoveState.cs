
using UnityEngine;
using UnityEngine.UIElements;

public class OrbitMoveState : IState<Enemy>
{
    //궤도 이동 
    


    public void Enter(Enemy context)
    {


        Vector3 toPlayer = (context.Target.position - context.transform.position); //현재 타겟과 자신의 거리 차이값
        float distToPlayer = toPlayer.magnitude; //정규화
        Vector3 dirToPlayer = toPlayer / distToPlayer; //방향벡터
    }

    public void Excute(Enemy context)
    {
        
    }

    public void Exit(Enemy Context)
    {
        throw new System.NotImplementedException();
    }

  




}