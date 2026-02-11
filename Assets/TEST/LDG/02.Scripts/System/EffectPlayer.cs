
//이벤트를 구독하고 구독한 이벤트가 실행되었을 경우 작동되는 이펙트 플레이어
using UnityEngine;
using static GlobalEnum;
using static GlobalKeyword;

public class EffectPlayer
{
    public EffectPlayer()
    {
        BattleEventBus.Instance.Subscribe<EnemySlayedEvent>(PlayEffect);
    }

    public void PlayEffect(EnemySlayedEvent enemySlayedEvent)
    {
        switch (enemySlayedEvent.type)
        {
            case EnemyType.Normal:
            case EnemyType.Elite:
                GenerateEffect(Particle.DEATH_NORMAL, enemySlayedEvent.context.Position);
                break;

            case EnemyType.Boss:
                GenerateEffect(Particle.DEATH_BOSS, enemySlayedEvent.context.Position);
                break;
        }
    }

    private void GenerateEffect(string effectName, Vector3 spawnPos)
    {
        var particleObj = ObjectPool.Instance.GetObjectFromPool(effectName);
        particleObj.transform.position = spawnPos;
        particleObj.SetActive(true);

        _= ObjectPool.Instance.ReturnObjectToPool(particleObj, 1);
    }



}