
using UnityEngine;

public class EnemyDeadState : EnemyState
{
    private float currentTimer = 0f;
    public EnemyDeadState(Enemy context) : base(context)
    {
    }
    public override void Enter()
    {
        //죽는 처리 시 공격에 영향을 받지 않도록 수정해야 함 또한 플레이어 또한 감지하지 않도록



        EnemySlayedEvent enemySlayed = new EnemySlayedEvent(context.enemyType, context);

        BattleEventBus.Instance.Publish(enemySlayed);

        context.CharacterAnimator.SetTrigger("Death"); //죽는 모션 트리거

        currentTimer = 0;

    }
    protected override void OnExecute()
    {
        // 1. 시간 누적
        currentTimer += Time.deltaTime;
        // 2. 지정된 시간이 지났는지 체크
        if (currentTimer >= context.CurrentDeathDuration)
        {
            Debug.Log(context.enemyType + " , " + context.CurrentDeathDuration);

            currentTimer = 0;

            // 3. 풀로 반환
            GiveExpEvent giveExpEvent = new GiveExpEvent(context.enemyType, context);

            BattleEventBus.Instance.Publish(giveExpEvent);
            ObjectPool.Instance.ReturnObjectToPool(context.gameObject);
        }
    }
    public override void Exit()
    {
        Debug.Log("죽는 모션 해제");
        context.CharacterAnimator.SetBool("IsDead", false);

    }




}