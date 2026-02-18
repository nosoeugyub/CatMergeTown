using static GlobalEnum;

public interface IConditionListener
{
    void GetCondition(EnemyCondition condition);

    void LoseCondition(EnemyCondition condition);
}