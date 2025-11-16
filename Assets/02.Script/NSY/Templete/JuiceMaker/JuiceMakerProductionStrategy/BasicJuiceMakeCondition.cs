public class BasicJuiceMakeCondition : JuiceMakeCondition
{
    public override bool IsConditionCheck()
    {
        // 베이직은 조건이 없어 그냥 true를 반환합니다.
        return true;
    }
}
