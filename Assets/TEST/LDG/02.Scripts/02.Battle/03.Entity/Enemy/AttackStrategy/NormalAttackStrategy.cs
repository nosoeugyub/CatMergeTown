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

        if (WaitTime <= Timer)
        {
            context.Attack();

            IsFinished = true;
        }
    }

    public void OnAttackEnd(Enemy context) { }
}