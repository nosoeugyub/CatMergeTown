using UnityEngine;
using static GlobalEnum;


//엔티티는 무조건 현재 클래스를 가지고 있어야함
public class HitReceiver : MonoBehaviour, IHitReceiver
{
    [SerializeField] private HitInvincibility invincibilityModule; //무적 기능 (아직 무적시간 동기화 X 해야 함)

    private IDamageable _damageable;
    private IHitEffectReceiver _hitEffect;

    private void Awake()
    {
        _damageable = GetComponent<IDamageable>();
        _hitEffect = GetComponent<IHitEffectReceiver>();

        // 인스펙터에서 연결 안 했을 경우 자동 찾기
        if (invincibilityModule == null)
            invincibilityModule = GetComponent<HitInvincibility>();

    }
    public void OnHit(HitContext context)
    {
        if (_damageable != null && _damageable.IsDead)
            return;

        //무적 상태일 시 무시
        if (invincibilityModule != null && invincibilityModule.IsInvincible)
            return;

        //피격 처리
        _damageable?.TakeDamage(context.damage); //레이어는 제외함
        _hitEffect?.ApplyHitEffect(context);

        // 피격 당했으니 무적 시간 발동 요청
        invincibilityModule?.TriggerOnHit();
    }
}
