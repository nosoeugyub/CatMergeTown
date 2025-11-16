/// <summary>
/// 오브젝트 풀의 기본 인터페이스
/// 모든 풀은 최소한 Clear() 기능을 제공해야 한다.
/// </summary>
public interface IObjectPool
{
    /// <summary>
    /// 풀 내부의 모든 오브젝트를 비우거나 초기화한다.
    /// 보통은 사용 중인 오브젝트를 모두 반환/해제하고,
    /// 풀 자체를 정리하는 용도로 사용된다.
    /// </summary>
    void Clear();
}