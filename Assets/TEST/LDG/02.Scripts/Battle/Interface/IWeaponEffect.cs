/// <summary>
/// 무기의 이펙트를 연출하는 클래스가 가질 공통 인터페이스입니다.
/// 단순 파티클, 매쉬 등 형태가 여러가지라 해당 방식 사용
/// </summary>
public interface IWeaponEffect
{
    /// <summary>
    /// 이펙트의 지속 시간과 크기(또는 세기)를 설정합니다.
    /// </summary>
    /// <param name="duration">지속 시간 (Lifetime)</param>
    /// <param name="value">크기(Range) 또는 강도(Intensity)</param>
    void InitEffect(float duration, float value);

    /// <summary>
    /// 이펙트를 재생합니다.
    /// </summary>
    void PlayEffect();

    /// <summary>
    /// 이펙트를 즉시 중지합니다.
    /// </summary>
    void StopEffect();
}