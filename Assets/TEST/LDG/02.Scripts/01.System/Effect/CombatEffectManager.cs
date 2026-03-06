
//이벤트를 구독하고 구독한 이벤트가 실행되었을 경우 작동되는 이펙트 플레이어
using UnityEngine;
using static GlobalEnum;
using static GlobalKeyword;

// 전투 중 발생하는 시각적 연출을 총괄하는 매니저
public class CombatEffectManager
{
    private readonly ParticleDataBase _particleDB;

    public CombatEffectManager(ParticleDataBase db)
    {
        _particleDB = db;

        // 이벤트 구독 (구독 대상이 명확해짐)
        BattleEventBus.Instance.Subscribe<EnemySlayedEvent>(OnEnemySlayed);
        BattleEventBus.Instance.Subscribe<HitEffectEvent>(OnEnemyHit);
    }

    // 이름에서 '무엇을 할 때' 실행되는지 명확히 드러냄
    private void OnEnemyHit(HitEffectEvent hitEvent)
    {
       string hitEffectKey = _particleDB.GetHitEffectKey(hitEvent.particleType);
       GenerateEffect(hitEffectKey, hitEvent.position, 1f);
    }

    private void OnEnemySlayed(EnemySlayedEvent slayedEvent)
    {
        string deathKey = _particleDB.GetDeathEffectKey(slayedEvent.type);
        GenerateEffect(deathKey, slayedEvent.context.Position, 1f);
    }

    private void GenerateEffect(string key, Vector3 pos, float scale)
    {
        var obj = ObjectPool.Instance.GetObjectFromPool(key);
        obj.transform.position = pos;
        obj.transform.localScale = Vector3.one * scale;
        obj.SetActive(true);
        _ = ObjectPool.Instance.ReturnObjectToPool(obj, 1.5f);
    }
}