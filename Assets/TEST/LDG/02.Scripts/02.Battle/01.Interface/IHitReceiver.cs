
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
    public Vector3 hitPoint;



    public bool isEnemyHit; // 적이 피격된 경우 true, 플레이어가 피격된 경우 false
}