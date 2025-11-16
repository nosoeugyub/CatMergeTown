using UnityEngine;

/// <summary>
/// 주스 제작 시 조건에 대해 구현하는 클래스입니다.
/// </summary>
public abstract class JuiceMakeCondition: MonoBehaviour
{
    /// <summary>
    /// 주스 제작 조건의 활성화를 반환하는 메서드입니다.
    /// </summary>
    /// <returns>주스 제작 조건 활성화 여부</returns>
    public abstract bool IsConditionCheck();
}
