using RPGStatSystem;
using UnityEngine;

public class EnemySpawner : BaseSpawner
{
    private const float baseSpawnDistance = 20f;

    public EnemySpawner(Transform player) : base(player) { }

    public void SpawnEnemy(string enemyName, int spawnCount)
    {
        for (int i = 0; i < spawnCount; i++)
        {
            Vector3 targetPos = GetRandomSpawnPosition(baseSpawnDistance);
            GameObject obj = GetPooledObjectAtPosition(enemyName, targetPos);

            if (obj != null)
            {
                Enemy enemy = obj.GetComponent<Enemy>();
                enemy.SetTartget(player);

                // 스테이터스 설정
                float multiplier = BattleManager.Instance.timeScaleProvider.GetStatMultiplier();
                var modifier = new StatModifier(multiplier - 1f, StatModifierType.PercentMult, enemy);

                enemy.IncreaseCurrentStatus(StatType.MaxHealth, modifier);
                enemy.IncreaseCurrentStatus(StatType.AttackPower, modifier);

                obj.SetActive(true);
            }
        }
    }
}