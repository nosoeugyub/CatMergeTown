
using UnityEngine;
using static GlobalEnum;

public interface IHitReceiver
{
    void OnHit(HitContext context);
}

public struct HitContext
{
    public float damage;
    public HitEffectData effectData;
}