
using UnityEngine;
using static GlobalEnum;

public interface IHitReceiver
{
    void OnHit(HitContext context);
}

public struct HitContext
{
    public int damage;
    public HitEffectData effectData;
}