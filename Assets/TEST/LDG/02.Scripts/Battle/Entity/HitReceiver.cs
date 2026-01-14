using UnityEngine;
using static GlobalEnum;


//엔티티는 무조건 현재 클래스를 가지고 있어야함
public class HitReceiver : MonoBehaviour, IHitReceiver
{
    private IDamageable _damageable;
    private IHitEffectReceiver _hitEffect;

    private void Awake()
    {
        _damageable = GetComponent<IDamageable>();
        _hitEffect = GetComponent<IHitEffectReceiver>();
    }

    public void ReceiveHit(HitContext context)
    {
        _damageable?.TakeDamage(context.damage); //레이어는 제외함
        _hitEffect?.ApplyHitEffect(context);
    }

    public void OnHit(HitContext context)
    {
        throw new System.NotImplementedException();
    }
}
