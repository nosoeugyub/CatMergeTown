
//using Cysharp.Threading.Tasks;
//using UnityEngine;
//using static GlobalData;

//public class DeadState : IState<Enemy>
//{
//    private Enemy _enemy;
   
//    private float currentTimer = 0f;

//    public DeadState(Enemy _enemy)
//    {
//        this._enemy = _enemy;
//    }


//    public void Enter(Enemy context)
//    {
//        _enemy.CharacterAnimator.SetBool("IsDead", true);
//    }

//    public void Excute(Enemy context)
//    {
//        // 1. 시간 누적
//        currentTimer += Time.deltaTime;

//        // 2. 지정된 시간이 지났는지 체크
//        if (currentTimer >= ReturnTime)
//        {
//            // 3. 풀로 반환
//            BattleManager.Instance.ItemSpawner.SpawnItem("EXP_ITEM", context.Position);

//            ObjectPool.Instance.ReturnObjectToPool(context.gameObject);
//        }


//    }

//    public void Exit(Enemy Context)
//    {
        
//    }
//}
