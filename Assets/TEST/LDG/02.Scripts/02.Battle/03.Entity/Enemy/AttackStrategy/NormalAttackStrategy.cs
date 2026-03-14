using UnityEngine;
using static GlobalEnum;

public class NormalAttackStrategy : IAttackStrategy
{
    public bool IsFinished { get; private set; }
    public float Timer { get; private set; }
    public float WaitTime { get; private set; }

    public EnemyCondition IgnoreCondition => EnemyCondition.None;

    public NormalAttackStrategy(float waitTime = 3f)
    {
        IsFinished = false;
        Timer = 0;
        WaitTime = waitTime;
    }

    public void OnAttackStart(Enemy context)
    {
        IsFinished = false;
        Timer = 0;
    }

    public void OnAttackUpdate(Enemy context)
    {
        if (IsFinished) return;

        // 단순 시간 체크 후 종료
        Timer += Time.deltaTime;

        //공격 전 대기상태에서 실행될 행동(간단한 움직임
        if (Timer < WaitTime)
        {
            // [추가] 공격 직전까지 타겟을 부드럽게 추적 (멈춰 보이지 않게 함)
            RotateTowardsTarget(context);
        }



        //공격
        if (WaitTime <= Timer)
        {
            context.Attack();

            IsFinished = true;
        }
    }

    public void OnAttackEnd(Enemy context) { }

    public void RotateTowardsTarget(Enemy context)
    {
        if (context.Target == null) return;

        Vector3 direction = (context.Target.position - context.transform.position).normalized;
        direction.y = 0; // Y축 회전 방지

        if (direction != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            context.transform.rotation = Quaternion.Slerp(
                context.transform.rotation,
                targetRotation,
                Time.deltaTime * 2f
            );
        }
    }


}