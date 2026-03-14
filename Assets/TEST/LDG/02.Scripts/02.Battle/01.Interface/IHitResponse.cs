
public interface IHitResponse
{
    // 피격 데이터를 받아 각자의 방식대로 처리함
    void RespondToHit(HitContext context);
}